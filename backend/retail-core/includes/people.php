<?php

defined('ABSPATH') || exit;

function retail_user_locked($user_id)
{
    return (bool) get_user_meta($user_id, 'retail_locked', true);
}

add_filter('wp_authenticate_user', function ($user) {
    if ($user instanceof WP_User && retail_user_locked($user->ID)) {
        return retail_error('account_locked', 'Tài khoản đã bị khóa.', 403);
    }
    return $user;
});

function retail_person_row($user)
{
    return [
        'id' => $user->ID,
        'username' => $user->user_login,
        'email' => $user->user_email,
        'name' => $user->display_name,
        'phone' => (string) get_user_meta($user->ID, 'billing_phone', true),
        'address' => (string) get_user_meta($user->ID, 'billing_address_1', true),
        'locked' => retail_user_locked($user->ID),
    ];
}

function retail_profile()
{
    return retail_data(['profile' => retail_person_row(wp_get_current_user())]);
}

function retail_save_profile($request)
{
    $name = retail_text($request->get_param('name'));
    $phone = retail_text($request->get_param('phone'), 25);
    $address = retail_text($request->get_param('address'));
    if ($name === '' || ($phone !== '' && !preg_match('/^\+?[0-9]{8,15}$/D', $phone))) {
        return retail_error('invalid_profile', 'Nhập họ tên và số điện thoại hợp lệ.');
    }

    $id = get_current_user_id();
    return retail_write(function () use ($id, $name, $phone, $address) {
        $result = wp_update_user(['ID' => $id, 'display_name' => $name]);
        if (is_wp_error($result)) {
            return retail_error('invalid_profile', $result->get_error_message());
        }
        update_user_meta($id, 'billing_first_name', $name);
        update_user_meta($id, 'billing_phone', $phone);
        update_user_meta($id, 'billing_address_1', $address);
        return retail_data(['profile' => retail_person_row(get_user_by('id', $id))]);
    });
}

function retail_people($request, $role)
{
    $search = retail_text($request->get_param('search'), 100);
    $args = [
        'role' => $role,
        'orderby' => 'login',
        'order' => 'ASC',
        'number' => 25,
        'paged' => retail_page($request),
    ];
    if ($search !== '') {
        $args['search'] = '*' . str_replace('*', '', $search) . '*';
        $args['search_columns'] = ['user_login', 'user_email', 'display_name'];
    }
    $users = new WP_User_Query($args);
    return retail_data([
        'people' => array_map('retail_person_row', $users->get_results()),
        'pagination' => ['total_pages' => (int) ceil($users->get_total() / 25)],
    ]);
}

function retail_customers($request)
{
    return retail_people($request, 'retail_customer');
}

function retail_employees($request)
{
    return retail_people($request, 'retail_staff');
}

function retail_create_employee($request)
{
    $username = retail_text($request->get_param('username'), 60);
    $email = $request->get_param('email');
    $password = $request->get_param('password');
    $name = retail_text($request->get_param('name'));
    if ($username === '' || !validate_username($username) || !is_string($email) ||
        !is_email(trim($email)) || $name === '' || !is_string($password) || strlen($password) < 8) {
        return retail_error('invalid_employee', 'Kiểm tra tên đăng nhập, họ tên, email và mật khẩu tối thiểu 8 ký tự.');
    }

    $id = wp_insert_user([
        'user_login' => $username,
        'user_email' => trim($email),
        'user_pass' => $password,
        'display_name' => $name,
        'role' => 'retail_staff',
    ]);
    if (is_wp_error($id)) {
        return retail_error('invalid_employee', $id->get_error_message());
    }
    return retail_data(['person' => retail_person_row(get_user_by('id', $id))], 201);
}

function retail_lock_employee($request)
{
    $id = (int) $request['id'];
    $lock = $request->get_param('locked');
    if (!is_bool($lock)) {
        return retail_error('invalid_lock', 'Trạng thái khóa không hợp lệ.');
    }

    return retail_write(function () use ($id, $lock) {
        $user = get_user_by('id', $id);
        if (!$user || array_values($user->roles) !== ['retail_staff']) {
            return retail_error('employee_not_found', 'Không tìm thấy tài khoản nhân viên.', 404);
        }
        if ($lock !== retail_user_locked($id)) {
            if ($lock) {
                retail_check_write(update_user_meta($id, 'retail_locked', 1));
            }
            retail_invalidate_token($id);
            WP_Session_Tokens::get_instance($id)->destroy_all();
            if (!$lock) {
                retail_check_write(delete_user_meta($id, 'retail_locked'));
            }
        }
        return retail_data(['person' => retail_person_row(get_user_by('id', $id))]);
    });
}
