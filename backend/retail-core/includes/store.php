<?php

defined('ABSPATH') || exit;

require_once __DIR__ . '/catalog.php';
require_once __DIR__ . '/orders.php';
require_once __DIR__ . '/people.php';

const RETAIL_STORE_SCHEMA = '1';

function retail_store_install()
{
    if (get_option('retail_store_schema') === RETAIL_STORE_SCHEMA) {
        return;
    }

    global $wpdb;
    require_once ABSPATH . 'wp-admin/includes/upgrade.php';
    $collation = $wpdb->get_charset_collate();

    dbDelta("CREATE TABLE {$wpdb->prefix}retail_checkout_keys (
        customer_id bigint unsigned NOT NULL,
        request_key char(36) NOT NULL,
        request_hash char(64) NOT NULL,
        order_id bigint unsigned NOT NULL,
        PRIMARY KEY  (customer_id,request_key)
    ) ENGINE=InnoDB $collation;");

    dbDelta("CREATE TABLE {$wpdb->prefix}retail_stock_moves (
        id bigint unsigned NOT NULL AUTO_INCREMENT,
        product_id bigint unsigned NOT NULL,
        order_id bigint unsigned NOT NULL DEFAULT 0,
        actor_id bigint unsigned NOT NULL,
        change_qty int NOT NULL,
        stock_after int NOT NULL,
        reason varchar(255) NOT NULL,
        created_at datetime NOT NULL,
        PRIMARY KEY  (id),
        KEY product_id (product_id,id)
    ) ENGINE=InnoDB $collation;");

    dbDelta("CREATE TABLE {$wpdb->prefix}retail_events (
        id bigint unsigned NOT NULL AUTO_INCREMENT,
        type varchar(32) NOT NULL,
        customer_id bigint unsigned NOT NULL DEFAULT 0,
        object_id bigint unsigned NOT NULL DEFAULT 0,
        PRIMARY KEY  (id)
    ) ENGINE=InnoDB $collation;");

    update_option('retail_store_schema', RETAIL_STORE_SCHEMA);
}

add_action('init', 'retail_store_install', 20);

function retail_error($code, $message, $status = 400)
{
    return new WP_Error($code, $message, ['status' => $status]);
}

function retail_data($fields = [], $status = 200)
{
    return new WP_REST_Response(['success' => true] + $fields, $status);
}

function retail_role($roles)
{
    return (bool) array_intersect($roles, wp_get_current_user()->roles);
}

function retail_permission($request, $roles = [], $needs_woo = true)
{
    $auth = retail_core_require_jwt($request);
    if (is_wp_error($auth)) {
        return $auth;
    }
    if ($roles && !retail_role($roles)) {
        return retail_error('forbidden', 'Tài khoản không có quyền thao tác.', 403);
    }
    if ($needs_woo && !function_exists('wc_get_product')) {
        return retail_error('woocommerce_unavailable', 'WooCommerce chưa sẵn sàng.', 503);
    }
    return true;
}

add_action('rest_api_init', function () {
    $customer = ['retail_customer'];
    $staff = ['retail_staff', 'retail_manager'];
    $manager = ['retail_manager'];

    $routes = [
        ['/profile', 'GET', 'retail_profile', $customer],
        ['/profile', 'POST', 'retail_save_profile', $customer],
        ['/orders', 'POST', 'retail_place_order', $customer],
        ['/orders', 'GET', 'retail_my_orders', $customer],
        ['/orders/(?P<id>\d+)', 'GET', 'retail_my_order', $customer],
        ['/orders/(?P<id>\d+)/cancel', 'POST', 'retail_cancel_my_order', $customer],
        ['/admin/categories', 'POST', 'retail_save_category', $staff],
        ['/admin/categories/(?P<id>\d+)', 'DELETE', 'retail_delete_category', $staff],
        ['/admin/products', 'GET', 'retail_admin_products', $staff],
        ['/admin/products', 'POST', 'retail_save_product', $staff],
        ['/admin/products/(?P<id>\d+)/image', 'POST', 'retail_upload_product_image', $staff],
        ['/admin/stock/(?P<id>\d+)', 'GET', 'retail_stock_history', $staff],
        ['/admin/stock/(?P<id>\d+)', 'POST', 'retail_change_stock', $staff],
        ['/admin/customers', 'GET', 'retail_customers', $staff],
        ['/admin/employees', 'GET', 'retail_employees', $manager],
        ['/admin/employees', 'POST', 'retail_create_employee', $manager],
        ['/admin/employees/(?P<id>\d+)/lock', 'POST', 'retail_lock_employee', $manager],
        ['/admin/orders', 'GET', 'retail_admin_orders', $staff],
        ['/admin/orders/(?P<id>\d+)', 'GET', 'retail_admin_order', $staff],
        ['/admin/orders/(?P<id>\d+)/status', 'POST', 'retail_update_order', $staff],
        ['/admin/dashboard', 'GET', 'retail_dashboard', $manager],
        ['/socket-events', 'GET', 'retail_socket_events', array_merge($customer, $staff)],
    ];

    foreach ($routes as [$route, $method, $callback, $roles]) {
        register_rest_route('retail/v1', $route, [
            'methods' => $method,
            'callback' => $callback,
            'permission_callback' => function ($request) use ($roles) {
                return retail_permission($request, $roles);
            },
        ]);
    }
});

function retail_text($value, $limit = 255)
{
    if (!is_string($value)) {
        return '';
    }
    return wp_html_excerpt(sanitize_text_field($value), $limit, '');
}

function retail_int($value, $minimum, $maximum = 2147483647)
{
    if (!is_string($value) && !is_int($value)) {
        return null;
    }
    $validated = filter_var($value, FILTER_VALIDATE_INT, [
        'options' => ['min_range' => $minimum, 'max_range' => $maximum],
    ]);
    return $validated === false ? null : $validated;
}

function retail_page($request)
{
    return retail_int($request->get_param('page'), 1) ?? 1;
}

// All inventory and order writes from Retail Core share the same database lock.
function retail_write($operation)
{
    global $wpdb;
    $lock = 'retail_' . md5(DB_NAME . ':' . $wpdb->prefix);
    if ((int) $wpdb->get_var($wpdb->prepare('SELECT GET_LOCK(%s, 5)', $lock)) !== 1) {
        return retail_error('store_busy', 'Cửa hàng đang bận. Vui lòng thử lại.', 503);
    }

    $committed = false;
    try {
        retail_check_write($wpdb->query('START TRANSACTION'));
        $result = $operation();
        if (!is_wp_error($result)) {
            retail_check_write($wpdb->query('COMMIT'));
            $committed = true;
        }
        return $result;
    } catch (Throwable $error) {
        error_log('Retail Core write: ' . $error->getMessage());
        return retail_error('write_failed', 'Không lưu được thay đổi. Vui lòng thử lại.', 500);
    } finally {
        if (!$committed) {
            $wpdb->query('ROLLBACK');
        }
        $wpdb->get_var($wpdb->prepare('SELECT RELEASE_LOCK(%s)', $lock));
    }
}

function retail_check_write($result)
{
    if ($result === false) {
        throw new RuntimeException('Không ghi được dữ liệu.');
    }
}

function retail_record_event($type, $object_id, $customer_id = 0)
{
    global $wpdb;
    retail_check_write($wpdb->insert($wpdb->prefix . 'retail_events', [
        'type' => $type,
        'customer_id' => $customer_id,
        'object_id' => $object_id,
    ]));
}

function retail_socket_events($request)
{
    global $wpdb;
    $table = $wpdb->prefix . 'retail_events';
    $after = retail_int($request->get_param('after'), 0);
    if ($after === null) {
        return retail_data(['cursor' => (int) $wpdb->get_var("SELECT MAX(id) FROM $table"), 'events' => []]);
    }

    $staff = retail_role(['retail_staff', 'retail_manager']);
    $rows = $wpdb->get_results($wpdb->prepare(
        "SELECT id, type, customer_id, object_id FROM $table WHERE id > %d ORDER BY id LIMIT 100",
        $after
    ), ARRAY_A);
    $visible = [];
    foreach ($rows as $row) {
        $after = (int) $row['id'];
        if ($staff || (int) $row['customer_id'] === get_current_user_id() ||
            in_array($row['type'], ['stock_changed', 'catalog_changed'], true)) {
            $visible[] = ['type' => $row['type'], 'id' => (int) $row['object_id']];
        }
    }
    return retail_data(['cursor' => $after, 'events' => $visible]);
}
