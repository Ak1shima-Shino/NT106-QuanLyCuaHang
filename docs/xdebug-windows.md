# Debug WinForms và Retail Core trên máy Windows này

## Môi trường đã xác minh (29/10/2026)

- API: `http://retail-management.test/wp-json/retail/v1/login`.
- WordPress: `C:\laragon\www\retail-management` (Laragon / Apache).
- PHP phục vụ HTTP: **8.3.33, apache2handler, x64, Thread Safe, VS16**.
- Zend Extension Build: `API420230831,TS,VS16`.
- PHP Extension Build: `API20230831,TS,VS16`.
- File cấu hình web: `C:\laragon\bin\php\php-8.3.33-Win32-vs16-x64\php.ini`.
- PHP trên PATH thuộc `C:\xampp\php`; không dùng PHP đó để kiểm tra cấu hình Apache Laragon.
- Xdebug **3.5.3**, DLL `php_xdebug-3.5.3-8.3-ts-vs16-x86_64.dll` trong thư mục `ext` của PHP Laragon.
- PHP Debug của VS Code: `xdebug.php-debug@1.40.2`, đã có sẵn.
- Trước cấu hình, Apache/MySQL chưa chạy. Đã khởi động bằng binary và cấu hình có sẵn của Laragon; chưa đăng ký thêm Windows service.

Nguồn DLL: [Xdebug Downloads](https://xdebug.org/download), bản PHP 8.3 TS VS16 (64 bit), theo [hướng dẫn cài chính thức](https://xdebug.org/docs/install).

SHA256 DLL tải về: `C178F05068A6F0CEF4A37EACA6003A56120004BF4AC20DB6FF20F6F1CE0B439E` (ghi nhận cục bộ).

## Cấu hình và bản sao lưu

File `php.ini` gốc được sao lưu tại:

`C:\laragon\backup\nt106-xdebug-20261029-104028\php.ini`

Block `BEGIN NT106 local Xdebug` ở cuối `php.ini` nạp DLL qua `zend_extension`, đặt `xdebug.mode=debug`, `xdebug.start_with_request=yes`, kết nối tới `127.0.0.1:9003`, tắt tự dò host. Cổng 9003 trống trước khi kiểm tra. Không cần sửa request của WinForms. Chỉ listener debugger dùng loopback; cấu hình mạng hiện có của Apache được giữ nguyên.

Log lỗi Xdebug: `C:\laragon\tmp\xdebug-nt106.log`, mức 0; không bật log giao thức chứa nội dung biến.

WordPress thực thi file:

`C:\laragon\www\retail-management\wp-content\plugins\retail-core\retail-core.php`

Đường dẫn được xác minh bằng ReflectionFunction trong chính request web. File đang chạy và `backend/retail-core/retail-core.php` trong repository có SHA256 trùng nhau lúc thiết lập. `.vscode/launch.json` ánh xạ thư mục plugin đang chạy về `${workspaceFolder}/backend/retail-core`. Trước đó chưa có launch.json.

Ánh xạ chỉ giúp debugger mở đúng file; nó **không đồng bộ mã nguồn**. Nếu sửa plugin sau này, cần bảo đảm bản trong WordPress cũng được cập nhật trước khi debug. Phiên thiết lập này không sửa code C# hoặc logic PHP, không sửa dữ liệu nghiệp vụ, không commit/push.

## Chạy demo

1. Bảo đảm Apache và MySQL của Laragon đang chạy. Không bật Apache XAMPP đồng thời trên cổng 80/443. Nếu vừa đổi php.ini, restart Apache của Laragon.
2. Mở **thư mục gốc repository** `C:\Users\nghia\NT106-QuanLyCuaHang` trong VS Code.
3. Mở `backend/retail-core/retail-core.php`, đặt breakpoint dòng **151** (`$password = $data['password'] ?? null;`). Khi dừng tại đây, `$data` và `$username` đã có giá trị. Có thể đặt dòng **148** nếu muốn dừng ngay lệnh đầu tiên của hàm.
4. Trong Run and Debug chọn **Listen for Xdebug - Retail Core (Laragon)** rồi F5. Chỉ chạy một listener trên cổng 9003.
5. Trong Visual Studio mở `client/RetailClient.slnx`, đặt `RetailClient` làm startup project, chạy F5 rồi đăng nhập bằng tài khoản demo đang có. Có thể đặt breakpoint C# trước/sau `Http.PostAsync("login", content)` trong `AuthService.cs`.
6. Khi VS Code dừng: xem Variables/Watch (`$data`, `$username`, `$request`), F10 để Step Over, F11 để Step Into, F5 để Continue. Sau khi PHP chạy tiếp, C# nhận response và tiếp tục xử lý JSON.

Không đưa mật khẩu hoặc access token lên ảnh chụp/báo cáo demo.

`HttpClient` hiện không gán Timeout riêng nên dùng mặc định **100 giây**. Tổng thời gian request bao gồm lúc PHP dừng ở breakpoint. Continue sớm hơn giới hạn này; nếu để quá lâu, WinForms có thể báo timeout dù PHP chạy tiếp sau đó. Phiên thiết lập giữ nguyên code C#.

## Kết quả kiểm chứng

- Request HTTP xác nhận PHP Apache nạp Xdebug 3.5.3 và đúng php.ini nêu trên.
- Dùng chính debug adapter đã cài của PHP Debug, đọc cấu hình launch.json, gửi POST tới API với username thử `nt106_debug_probe` và **không gửi mật khẩu**.
- Breakpoint thực sự dừng tại `retail_core_login`, dòng 151; stack frame ánh xạ về đúng file trong repository.
- Đọc được biến local `$data` và username thử; Step Over chuyển sang dòng 154.
- Continue trả **HTTP 400**, JSON hợp lệ với `code=invalid_input`, đúng validation khi thiếu mật khẩu.
- Đã đóng listener kiểm thử và xóa file PHP kiểm tra cùng script kiểm thử tạm.
- Chưa thao tác GUI Visual Studio/VS Code hay thử đăng nhập thành công bằng tài khoản thật/demo. Người dùng thực hiện bước demo phía trên để kiểm chứng phần cấp token và giao diện WinForms.

## Tắt sau demo / hoàn tác

Dừng listener bằng Shift+F5 trong VS Code. Để tắt chức năng debug, mở php.ini của **Laragon** và đổi `xdebug.mode=debug` trong block NT106 thành `xdebug.mode=off`, rồi restart Apache. Chỉ dừng listener không tắt extension.

Để gỡ hẳn việc nạp Xdebug, comment dòng `zend_extension=...php_xdebug...` trong block NT106 và restart Apache. Nếu cần hoàn tác nguyên trạng và php.ini chưa có thay đổi khác kể từ lúc thiết lập, phục hồi từ bản sao lưu nêu trên. Không ghi đè bản sao lưu lên những thay đổi cấu hình mới cần giữ.

Tham khảo: [Xdebug Step Debugging](https://xdebug.org/docs/step_debug), [PHP Debug adapter](https://github.com/xdebug/vscode-php-debug).
