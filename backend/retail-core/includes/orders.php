<?php

defined('ABSPATH') || exit;

const RETAIL_ORDER_SOURCE = 'retail-winforms';
const RETAIL_ORDER_STATUSES = ['pending', 'on-hold', 'processing', 'completed', 'cancelled'];

function retail_checkout_items($request)
{
    $items = $request->get_param('items');
    if (!is_array($items) || !$items || count($items) > 100) {
        return [];
    }

    $quantities = [];
    foreach ($items as $item) {
        $id = retail_int($item['product_id'] ?? null, 1);
        $qty = retail_int($item['quantity'] ?? null, 1, 1000);
        if ($id === null || $qty === null) {
            return [];
        }
        $quantities[$id] = ($quantities[$id] ?? 0) + $qty;
        if ($quantities[$id] > 1000) {
            return [];
        }
    }
    ksort($quantities);
    return $quantities;
}

function retail_place_order($request)
{
    $id = get_current_user_id();
    $items = retail_checkout_items($request);
    $recipient = $request->get_param('recipient');
    $name = retail_text($recipient['name'] ?? '');
    $phone = retail_text($recipient['phone'] ?? '', 25);
    $address = retail_text($recipient['address'] ?? '');
    $expected = $request->get_param('expected_subtotal');
    $key = strtolower((string) $request->get_header('Idempotency-Key'));

    if (!$items || $name === '' || $address === '' || !preg_match('/^\+?[0-9]{8,15}$/D', $phone) ||
        !is_scalar($expected) || !preg_match('/^\d{1,15}(?:\.\d{1,2})?$/D', (string) $expected) ||
        !wp_is_uuid($key, 4)) {
        return retail_error('invalid_checkout', 'Kiểm tra giỏ hàng, người nhận, số điện thoại và địa chỉ.');
    }

    $expected = (int) wc_add_number_precision($expected);
    $hash = hash('sha256', wp_json_encode([$items, $name, $phone, $address, $expected]));
    return retail_write(function () use ($id, $items, $name, $phone, $address, $expected, $key, $hash) {
        global $wpdb;
        $table = $wpdb->prefix . 'retail_checkout_keys';
        $existing = $wpdb->get_row($wpdb->prepare(
            "SELECT order_id, request_hash FROM $table WHERE customer_id = %d AND request_key = %s",
            $id, $key
        ));

        if ($existing) {
            if (!hash_equals($existing->request_hash, $hash)) {
                return retail_error('duplicate_key', 'Mã đặt hàng đã được dùng với nội dung khác.', 409);
            }
            $order = wc_get_order($existing->order_id);
            if (!$order) {
                return retail_error('order_not_found', 'Đơn hàng trước đó không còn tồn tại.', 409);
            }
            return retail_data(['order' => retail_order_row($order, true)]);
        }

        $subtotal = 0;
        $products = [];
        foreach ($items as $product_id => $qty) {
            $product = wc_get_product($product_id);
            if (!$product || !$product->is_type('simple') || $product->get_status() !== 'publish' ||
                !in_array($product->get_catalog_visibility(), ['visible', 'catalog'], true) ||
                get_post_field('post_password', $product_id) !== '' || $product->get_price() === '') {
                return retail_error('product_unavailable', 'Một sản phẩm trong giỏ đã ngừng bán.', 409);
            }
            $available = (int) $product->get_stock_quantity() - (int) wc_get_held_stock_quantity($product);
            if (!$product->managing_stock() || !$product->is_in_stock() || $available < $qty) {
                return retail_error('out_of_stock', 'Không đủ tồn kho cho ' . $product->get_name() . '.', 409);
            }

            $line_total = (int) wc_add_number_precision($product->get_price()) * $qty;
            $subtotal += $line_total;
            $products[$product_id] = [$product, $line_total];
        }

        if ($subtotal !== $expected) {
            return retail_error('price_changed', 'Giá sản phẩm đã thay đổi. Vui lòng cập nhật giỏ và xác nhận lại.', 409);
        }

        $order = new WC_Order();
        $order->set_created_via(RETAIL_ORDER_SOURCE);
        $order->set_customer_id($id);
        $order->set_status('pending');
        $order->set_currency(get_woocommerce_currency());
        $order->set_payment_method('cod');
        $order->set_payment_method_title('Thanh toán khi nhận hàng');
        $order->set_address([
            'first_name' => $name,
            'phone' => $phone,
            'address_1' => $address,
            'email' => wp_get_current_user()->user_email,
        ], 'billing');
        $order->set_address([
            'first_name' => $name,
            'address_1' => $address,
        ], 'shipping');
        $order->set_total(wc_remove_number_precision($subtotal));

        foreach ($items as $product_id => $qty) {
            [$product, $line_total] = $products[$product_id];
            $line = new WC_Order_Item_Product();
            $line->set_product($product);
            $line->set_quantity($qty);
            $line->set_subtotal(wc_remove_number_precision($line_total));
            $line->set_total(wc_remove_number_precision($line_total));
            $line->add_meta_data('_reduced_stock', $qty, true);
            $order->add_item($line);
        }
        $order->save();
        if (!$order->get_id()) {
            throw new RuntimeException('WooCommerce không tạo được đơn.');
        }

        foreach ($items as $product_id => $qty) {
            $product = $products[$product_id][0];
            retail_set_stock($product, (int) $product->get_stock_quantity() - $qty, 'Đặt COD', $order->get_id());
        }
        $order->get_data_store()->set_stock_reduced($order->get_id(), true);
        retail_check_write($wpdb->insert($table, [
            'customer_id' => $id,
            'request_key' => $key,
            'request_hash' => $hash,
            'order_id' => $order->get_id(),
        ]));
        retail_record_event('order_created', $order->get_id(), $id);
        return retail_data(['order' => retail_order_row($order, true)], 201);
    });
}

function retail_order_row($order, $detail = false)
{
    $created = $order->get_date_created();
    $completed = $order->get_date_completed();
    $row = [
        'id' => $order->get_id(),
        'customer_id' => $order->get_customer_id(),
        'recipient' => trim($order->get_billing_first_name() . ' ' . $order->get_billing_last_name()),
        'status' => $order->get_status(),
        'total' => $order->get_total(),
        'currency' => $order->get_currency(),
        'created_at' => $created ? gmdate(DATE_ATOM, $created->getTimestamp()) : null,
        'completed_at' => $completed ? gmdate(DATE_ATOM, $completed->getTimestamp()) : null,
    ];
    if (!$detail) {
        return $row;
    }

    $items = [];
    foreach ($order->get_items() as $item) {
        $items[] = [
            'product_id' => $item->get_product_id(),
            'name' => $item->get_name(),
            'quantity' => $item->get_quantity(),
            'total' => $item->get_total(),
        ];
    }
    return $row + [
        'phone' => $order->get_billing_phone(),
        'address' => $order->get_shipping_address_1(),
        'cancel_reason' => (string) $order->get_meta('_retail_cancel_reason'),
        'items' => $items,
    ];
}

function retail_load_order($id, $customer_only = false)
{
    $order = wc_get_order($id);
    if (!$order instanceof WC_Order || $order->get_created_via() !== RETAIL_ORDER_SOURCE ||
        ($customer_only && $order->get_customer_id() !== get_current_user_id())) {
        return retail_error('order_not_found', 'Không tìm thấy đơn hàng.', 404);
    }
    return $order;
}

function retail_list_orders($request, $customer_id = 0)
{
    $status = $request->get_param('status');
    if ($status && !in_array($status, RETAIL_ORDER_STATUSES, true)) {
        return retail_error('invalid_status', 'Trạng thái đơn không hợp lệ.');
    }
    $args = [
        'created_via' => RETAIL_ORDER_SOURCE,
        'status' => $status ?: RETAIL_ORDER_STATUSES,
        'limit' => 25,
        'paged' => retail_page($request),
        'paginate' => true,
        'orderby' => 'date',
        'order' => 'DESC',
    ];
    if ($customer_id) {
        $args['customer_id'] = $customer_id;
    }
    $result = wc_get_orders($args);
    return retail_data([
        'orders' => array_map('retail_order_row', $result->orders),
        'pagination' => ['total_pages' => (int) $result->max_num_pages],
    ]);
}

function retail_my_orders($request)
{
    return retail_list_orders($request, get_current_user_id());
}

function retail_admin_orders($request)
{
    $customer = $request->get_param('customer_id');
    if ($customer !== null && $customer !== '' && retail_int($customer, 1) === null) {
        return retail_error('invalid_customer', 'Mã khách hàng không hợp lệ.');
    }
    return retail_list_orders($request, retail_int($customer, 1) ?? 0);
}

function retail_my_order($request)
{
    $order = retail_load_order((int) $request['id'], true);
    return is_wp_error($order) ? $order : retail_data(['order' => retail_order_row($order, true)]);
}

function retail_admin_order($request)
{
    $order = retail_load_order((int) $request['id']);
    return is_wp_error($order) ? $order : retail_data(['order' => retail_order_row($order, true)]);
}

function retail_cancel_my_order($request)
{
    return retail_transition_order((int) $request['id'], 'cancelled', retail_text($request->get_param('reason')), true);
}

function retail_update_order($request)
{
    return retail_transition_order((int) $request['id'], $request->get_param('status'),
        retail_text($request->get_param('reason')), false);
}

function retail_transition_order($id, $next, $reason, $customer_only)
{
    if (!is_string($next) || !in_array($next, RETAIL_ORDER_STATUSES, true) ||
        ($next === 'cancelled' && $reason === '')) {
        return retail_error('invalid_status', 'Chọn trạng thái hợp lệ và nhập lý do khi hủy đơn.');
    }

    return retail_write(function () use ($id, $next, $reason, $customer_only) {
        $order = retail_load_order($id, $customer_only);
        if (is_wp_error($order)) {
            return $order;
        }
        $current = $order->get_status();
        if ($current === $next) {
            return retail_data(['order' => retail_order_row($order, true)]);
        }

        $transitions = [
            'pending' => $customer_only ? ['cancelled'] : ['on-hold', 'cancelled'],
            'on-hold' => $customer_only ? [] : ['processing', 'cancelled'],
            'processing' => $customer_only ? [] : ['completed'],
        ];
        if (!in_array($next, $transitions[$current] ?? [], true)) {
            return retail_error('invalid_transition', 'Đơn không thể chuyển sang trạng thái này.', 409);
        }

        if ($next === 'cancelled') {
            foreach ($order->get_items() as $item) {
                $qty = (int) $item->get_meta('_reduced_stock', true);
                if (!$qty) {
                    continue;
                }
                $product = $item->get_product();
                if (!$product || !$product->managing_stock()) {
                    return retail_error('cannot_restore', 'Không thể hoàn kho. Kiểm tra lại sản phẩm của đơn.', 409);
                }
                retail_set_stock($product, (int) $product->get_stock_quantity() + $qty, 'Hủy đơn: ' . $reason, $id);
                $item->delete_meta_data('_reduced_stock');
                $item->save();
            }
            // WooCommerce must not restore stock again when it sees the cancelled status.
            $order->get_data_store()->set_stock_reduced($id, false);
            $order->update_meta_data('_retail_cancel_reason', $reason);
        }

        $order->set_status($next, $reason);
        if ($next === 'completed') {
            $order->set_date_paid(time());
        }
        $order->save();
        retail_record_event('order_updated', $id, $order->get_customer_id());
        return retail_data(['order' => retail_order_row($order, true)]);
    });
}

function retail_dashboard($request)
{
    $zone = new DateTimeZone('Asia/Ho_Chi_Minh');
    $today = new DateTimeImmutable('today', $zone);
    $from = $request->get_param('from') ?? $today->modify('first day of this month')->format('Y-m-d');
    $to = $request->get_param('to') ?? $today->format('Y-m-d');
    $start = is_string($from) ? DateTimeImmutable::createFromFormat('!Y-m-d', $from, $zone) : false;
    $end = is_string($to) ? DateTimeImmutable::createFromFormat('!Y-m-d', $to, $zone) : false;
    if (!$start || !$end || $start->format('Y-m-d') !== $from || $end->format('Y-m-d') !== $to ||
        $start > $end || $start->diff($end)->days > 366) {
        return retail_error('invalid_dates', 'Chọn khoảng ngày hợp lệ, tối đa một năm.');
    }

    $range = $start->getTimestamp() . '...' . ($end->modify('+1 day')->getTimestamp() - 1);
    $base = ['created_via' => RETAIL_ORDER_SOURCE, 'limit' => 1, 'paginate' => true];
    $counts = [];
    foreach (RETAIL_ORDER_STATUSES as $status) {
        $result = wc_get_orders($base + ['status' => $status, 'date_created' => $range, 'return' => 'ids']);
        $counts[$status] = (int) $result->total;
    }

    $page = 1;
    $revenue = [];
    $daily = [];
    do {
        $result = wc_get_orders([
            'created_via' => RETAIL_ORDER_SOURCE,
            'status' => 'completed',
            'date_completed' => $range,
            'limit' => 100,
            'paged' => $page,
            'paginate' => true,
        ]);
        foreach ($result->orders as $order) {
            $currency = $order->get_currency();
            $amount = (int) wc_add_number_precision($order->get_total());
            $revenue[$currency] = ($revenue[$currency] ?? 0) + $amount;
            $completed = $order->get_date_completed();
            if ($completed) {
                $day = (clone $completed)->setTimezone($zone)->format('Y-m-d');
                $daily[$day][$currency] = ($daily[$day][$currency] ?? 0) + $amount;
            }
        }
        $page++;
    } while ($page <= $result->max_num_pages);

    $money = [];
    foreach ($revenue as $currency => $total) {
        $money[] = ['currency' => $currency, 'total' => wc_remove_number_precision($total)];
    }

    $series = [];
    ksort($daily);
    foreach ($daily as $day => $amounts) {
        foreach ($amounts as $currency => $amount) {
            $series[] = ['date' => $day, 'currency' => $currency, 'total' => wc_remove_number_precision($amount)];
        }
    }

    $low = [];
    $page = 1;
    do {
        $result = wc_get_products([
            'status' => 'publish', 'type' => 'simple', 'limit' => 100, 'page' => $page, 'paginate' => true,
        ]);
        foreach ($result->products as $product) {
            if ($product->managing_stock() && $product->get_stock_quantity() <= 5) {
                $low[] = retail_product_row($product);
            }
        }
        $page++;
    } while ($page <= $result->max_num_pages);

    return retail_data([
        'order_count' => array_sum($counts),
        'counts' => $counts,
        'revenue' => $money,
        'daily_revenue' => $series,
        'low_stock' => $low,
    ]);
}
