<?php

defined('ABSPATH') || exit;

function retail_product_row($product)
{
    $image_id = $product->get_image_id();
    return [
        'id' => $product->get_id(),
        'name' => $product->get_name(),
        'price' => $product->get_price(),
        'currency' => get_woocommerce_currency(),
        'stock_status' => $product->get_stock_status(),
        'stock' => $product->managing_stock() ? max(0, (int) $product->get_stock_quantity()) : null,
        'can_order' => $product->is_type('simple') && $product->managing_stock()
            && $product->is_in_stock() && $product->get_stock_quantity() > 0 && $product->get_price() !== '',
        'status' => $product->get_status(),
        'image_url' => $image_id ? (wp_get_attachment_image_url($image_id, 'medium_large') ?: '') : '',
    ];
}

function retail_admin_products($request)
{
    $search = retail_text($request->get_param('search'));
    $products = wc_get_products([
        'status' => ['publish', 'draft', 'private', 'pending'],
        'type' => 'simple',
        's' => $search,
        'limit' => 25,
        'page' => retail_page($request),
        'paginate' => true,
    ]);

    $rows = [];
    foreach ($products->products as $product) {
        $rows[] = retail_product_row($product) + [
            'description' => wp_strip_all_tags($product->get_description()),
            'category_ids' => $product->get_category_ids(),
            'regular_price' => $product->get_regular_price(),
        ];
    }
    return retail_data([
        'products' => $rows,
        'pagination' => ['total_pages' => (int) $products->max_num_pages],
    ]);
}

function retail_save_product($request)
{
    $id = retail_int($request->get_param('id'), 1);
    $name = retail_text($request->get_param('name'));
    $description = $request->get_param('description');
    $price = $request->get_param('price');
    $status = $request->get_param('status');
    $category_input = $request->get_param('category_id');
    $category = retail_int($category_input, 0);
    if ($name === '' || !is_string($description) || !is_numeric($price) ||
        !preg_match('/^\d{1,12}(?:\.\d{1,2})?$/D', (string) $price) ||
        !in_array($status, ['publish', 'draft'], true) ||
        ($category_input !== null && $category === null) || ($category && !term_exists($category, 'product_cat'))) {
        return retail_error('invalid_product', 'Kiểm tra tên, giá, danh mục và trạng thái sản phẩm.');
    }
    if ($request->get_param('id') !== null && $id === null) {
        return retail_error('invalid_product', 'Mã sản phẩm không hợp lệ.');
    }

    return retail_write(function () use ($id, $name, $price, $description, $status, $category) {
        $product = $id ? wc_get_product($id) : new WC_Product_Simple();
        if (!$product || !$product->is_type('simple')) {
            return retail_error('product_not_found', 'Không tìm thấy sản phẩm đơn giản.', 404);
        }
        $product->set_name($name);
        $product->set_regular_price((string) $price);
        if ($product->get_sale_price() !== '' && (float) $product->get_sale_price() >= (float) $price) {
            $product->set_sale_price('');
        }
        $product->set_price($product->is_on_sale() ? $product->get_sale_price() : (string) $price);
        $product->set_status($status);
        $product->set_description(sanitize_textarea_field($description));
        if ($category !== null) {
            $product->set_category_ids($category ? [$category] : []);
        }
        if (!$id) {
            $product->set_manage_stock(true);
            $product->set_stock_quantity(0);
            $product->set_stock_status('outofstock');
            $product->set_backorders('no');
        }
        $product->save();
        retail_record_event('catalog_changed', $product->get_id());
        return retail_data(['product' => retail_product_row($product)], $id ? 200 : 201);
    });
}

function retail_save_category($request)
{
    $id = retail_int($request->get_param('id'), 1);
    $name = retail_text($request->get_param('name'), 100);
    $parent = retail_int($request->get_param('parent_id') ?? 0, 0);
    if ($name === '' || $parent === null || ($id && $id === $parent) ||
        ($parent && !term_exists($parent, 'product_cat')) ||
        ($request->get_param('id') !== null && $id === null)) {
        return retail_error('invalid_category', 'Tên hoặc danh mục cha không hợp lệ.');
    }

    return retail_write(function () use ($id, $name, $parent) {
        $result = $id
            ? wp_update_term($id, 'product_cat', ['name' => $name, 'parent' => $parent])
            : wp_insert_term($name, 'product_cat', ['parent' => $parent]);
        if (is_wp_error($result)) {
            return retail_error('invalid_category', $result->get_error_message());
        }
        retail_record_event('catalog_changed', 0);
        return retail_data(['id' => (int) $result['term_id']], $id ? 200 : 201);
    });
}

function retail_delete_category($request)
{
    $id = (int) $request['id'];
    return retail_write(function () use ($id) {
        $category = get_term($id, 'product_cat');
        if (!$category || is_wp_error($category)) {
            return retail_error('category_not_found', 'Không tìm thấy danh mục.', 404);
        }
        $products = get_objects_in_term($id, 'product_cat');
        $children = get_term_children($id, 'product_cat');
        if (is_wp_error($products) || is_wp_error($children) || $products || $children ||
            $id === (int) get_option('default_product_cat')) {
            return retail_error('category_in_use', 'Chỉ xóa được danh mục trống, không có danh mục con.', 409);
        }
        if (wp_delete_term($id, 'product_cat') !== true) {
            return retail_error('category_in_use', 'Không xóa được danh mục này.', 409);
        }
        retail_record_event('catalog_changed', 0);
        return retail_data();
    });
}

function retail_upload_product_image($request)
{
    $id = (int) $request['id'];
    $product = wc_get_product($id);
    $files = $request->get_file_params();
    $file = $files['image'] ?? [];
    if (!$product || !$product->is_type('simple')) {
        return retail_error('product_not_found', 'Không tìm thấy sản phẩm.', 404);
    }
    if (empty($file['tmp_name']) || (int) $file['size'] > 5 * MB_IN_BYTES ||
        !in_array(wp_get_image_mime($file['tmp_name']), ['image/jpeg', 'image/png', 'image/webp'], true)) {
        return retail_error('invalid_image', 'Chọn ảnh JPG, PNG hoặc WebP tối đa 5 MB.');
    }
    require_once ABSPATH . 'wp-admin/includes/file.php';
    require_once ABSPATH . 'wp-admin/includes/media.php';
    require_once ABSPATH . 'wp-admin/includes/image.php';
    $image_id = media_handle_upload('image', $id);
    if (is_wp_error($image_id)) {
        return retail_error('upload_failed', $image_id->get_error_message());
    }
    $result = retail_write(function () use ($id, $image_id) {
        $product = wc_get_product($id);
        if (!$product || !$product->is_type('simple')) {
            return retail_error('product_not_found', 'Không tìm thấy sản phẩm.', 404);
        }
        $product->set_image_id($image_id);
        $product->save();
        retail_record_event('catalog_changed', $id);
        return retail_data(['product' => retail_product_row($product)]);
    });
    if (is_wp_error($result)) {
        wp_delete_attachment($image_id, true);
    }
    return $result;
}

function retail_stock_history($request)
{
    global $wpdb;
    $id = (int) $request['id'];
    if (!wc_get_product($id)) {
        return retail_error('product_not_found', 'Không tìm thấy sản phẩm.', 404);
    }
    $table = $wpdb->prefix . 'retail_stock_moves';
    $offset = (retail_page($request) - 1) * 50;
    $moves = $wpdb->get_results($wpdb->prepare(
        "SELECT id, order_id, actor_id, change_qty, stock_after, reason, created_at
         FROM $table WHERE product_id = %d ORDER BY id DESC LIMIT 51 OFFSET %d",
        $id, $offset
    ), ARRAY_A);
    return retail_data(['moves' => array_slice($moves, 0, 50), 'has_more' => count($moves) > 50]);
}

function retail_change_stock($request)
{
    $id = (int) $request['id'];
    $mode = $request->get_param('mode');
    $quantity = retail_int($request->get_param('quantity'), 0, 1000000000);
    $reason = retail_text($request->get_param('reason'));
    if (!in_array($mode, ['import', 'adjust'], true) || $quantity === null ||
        ($mode === 'import' && !$quantity) || $reason === '') {
        return retail_error('invalid_stock', 'Nhập số lượng hợp lệ và lý do.');
    }

    return retail_write(function () use ($id, $mode, $quantity, $reason) {
        $product = wc_get_product($id);
        if (!$product || !$product->is_type('simple')) {
            return retail_error('product_not_found', 'Không tìm thấy sản phẩm đơn giản.', 404);
        }
        if (get_option('woocommerce_manage_stock') !== 'yes') {
            return retail_error('stock_disabled', 'Hãy bật quản lý tồn kho trong WooCommerce.', 409);
        }
        $old = (int) $product->get_stock_quantity();
        $new = $mode === 'import' ? $old + $quantity : $quantity;
        if ($new < 0 || $new > 2147483647) {
            return retail_error('invalid_stock', 'Số lượng tồn mới không hợp lệ.');
        }
        if (!$product->get_manage_stock() || $product->get_backorders() !== 'no') {
            $product->set_manage_stock(true);
            $product->set_backorders('no');
            $product->save();
        }
        retail_set_stock($product, $new, $mode === 'import' ? 'Nhập: ' . $reason : 'Điều chỉnh: ' . $reason);
        return retail_data(['product' => retail_product_row($product)]);
    });
}

function retail_set_stock($product, $new, $reason, $order_id = 0)
{
    global $wpdb;
    $old = (int) $product->get_stock_quantity();
    $stored = wc_update_product_stock($product, $new, 'set');
    if ($stored === null || is_wp_error($stored) || (int) $stored !== $new) {
        throw new RuntimeException('WooCommerce không lưu được tồn kho.');
    }
    retail_check_write($wpdb->insert($wpdb->prefix . 'retail_stock_moves', [
        'product_id' => $product->get_id(),
        'order_id' => $order_id,
        'actor_id' => get_current_user_id(),
        'change_qty' => $new - $old,
        'stock_after' => $new,
        'reason' => wp_html_excerpt($reason, 255, ''),
        'created_at' => gmdate('Y-m-d H:i:s'),
    ]));
    retail_record_event('stock_changed', $product->get_id());
}
