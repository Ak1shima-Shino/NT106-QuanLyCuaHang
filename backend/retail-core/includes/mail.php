<?php

use PHPMailer\PHPMailer\Exception;
use PHPMailer\PHPMailer\PHPMailer;

defined('ABSPATH') || exit;

function retail_send_reset_mail($recipient, $message)
{
    $sender = defined('RETAIL_GMAIL_ADDRESS') ? trim(RETAIL_GMAIL_ADDRESS) : '';
    $password = defined('RETAIL_GMAIL_APP_PASSWORD')
        ? str_replace(' ', '', trim(RETAIL_GMAIL_APP_PASSWORD))
        : '';
    $subject = 'Khoi phuc mat khau';

    if ($sender === '' && $password === '') {
        return wp_mail($recipient, $subject, $message);
    }

    if (!is_email($sender) || strlen($password) !== 16) {
        error_log('Retail Core: kiem tra dia chi Gmail gui thu va mat khau ung dung.');
        return false;
    }

    require_once ABSPATH . WPINC . '/PHPMailer/Exception.php';
    require_once ABSPATH . WPINC . '/PHPMailer/PHPMailer.php';
    require_once ABSPATH . WPINC . '/PHPMailer/SMTP.php';

    try {
        $mailer = new PHPMailer(true);
        $mailer->isSMTP();
        $mailer->Host = 'smtp.gmail.com';
        $mailer->Port = 587;
        $mailer->SMTPSecure = PHPMailer::ENCRYPTION_STARTTLS;
        $mailer->SMTPAuth = true;
        $mailer->Username = $sender;
        $mailer->Password = $password;
        $mailer->Timeout = 8;

        $mailer->CharSet = 'UTF-8';
        $mailer->setFrom($sender, 'Quản lý cửa hàng');
        $mailer->addAddress($recipient);
        $mailer->Subject = $subject;
        $mailer->Body = $message;
        return $mailer->send();
    } catch (Exception $error) {
        return false;
    }
}
