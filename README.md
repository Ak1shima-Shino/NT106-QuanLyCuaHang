# NT106-QuanLyCuaHang

Đồ án NT106 - Ứng dụng quản lý cửa hàng

Xem [bản đồ thư mục và file](#cấu-trúc-thư-mục), [danh sách REST API](#rest-api), [ảnh giao diện WinForms theo vai trò](docs/ui/README.md) và [hướng dẫn mô phỏng kết nối TCP](load-balancer/README.md).

Để hiện đơn vị tiền và biểu đồ theo ngày, cập nhật hai file `includes/catalog.php` và `includes/orders.php` trong bản plugin Retail Core đang chạy từ `backend/retail-core/`. API trả thêm `currency` cho sản phẩm và `daily_revenue` cho màn hình tổng quan. Biểu đồ dùng ngày hoàn thành đơn theo giờ Việt Nam, còn số lượng và trạng thái đơn dùng ngày tạo. Các đồng tiền được thống kê riêng. Không cần thay đổi schema.

## Cấu trúc thư mục

| Thư mục | Mở khi cần tìm |
| --- | --- |
| [`client/`](client/) | Màn hình WinForms, thao tác người dùng, request HTTP và kết nối TCP từ client. |
| [`backend/retail-core/`](backend/retail-core/) | Tuyến REST, phân quyền và nghiệp vụ chạy trong WordPress. |
| [`socket-server/`](socket-server/) | Xác thực kết nối TCP, đọc sự kiện từ WordPress và báo cho WinForms tải lại dữ liệu. |
| [`load-balancer/`](load-balancer/) | Phân phối kết nối TCP đến nhiều Socket Server và quan sát trạng thái từng server. |
| [`database/`](database/) | Thư mục dành cho tài liệu dữ liệu. Các file SQL trên nhánh này đang rỗng. Schema Retail Core nằm trong [`store.php`](backend/retail-core/includes/store.php). |
| [`docs/`](docs/) | [Ảnh giao diện theo vai trò](docs/ui/README.md), [sơ đồ kiến trúc](docs/architecture/) và [hướng dẫn Xdebug](docs/xdebug-windows.md). |
| [`.vscode/`](.vscode/) | [Cấu hình debug](.vscode/launch.json) cho VS Code. |

**Cách lần nhanh từ màn hình.** Mở file trong `client/GUI/` theo tên chức năng, tìm lời gọi `RetailApi.Get` hoặc `RetailApi.Post`, dò đường dẫn trong [bảng REST API](#rest-api), rồi mở hàm PHP tương ứng ở `backend/retail-core/`.

### WinForms

| File hoặc nhóm file | Chức năng |
| --- | --- |
| [`Program.cs`](client/Program.cs) | Điểm chạy của ứng dụng, mở `FrmLogin`. |
| [`App.config`](client/App.config) | URL WordPress REST API, máy chủ TCP và cổng mặc định. |
| [`RetailClient.csproj`](client/RetailClient.csproj), [`RetailClient.slnx`](client/RetailClient.slnx) | Cấu hình build WinForms .NET Framework 4.8 và solution dùng để mở dự án. |
| [`Services/AuthService.cs`](client/Services/AuthService.cs) | Gọi API đăng ký, đăng nhập, lấy người dùng hiện tại, đăng xuất và khôi phục mật khẩu. |
| [`Services/RetailApi.cs`](client/Services/RetailApi.cs) | Tạo HTTP client, ghép base URL, gắn Bearer token và gửi request JSON hoặc ảnh. |
| [`Services/StoreSocket.cs`](client/Services/StoreSocket.cs) | Duy trì kết nối TCP theo dõi cập nhật và báo sự kiện cho màn chính. |
| [`Helpers/SessionManager.cs`](client/Helpers/SessionManager.cs) | Lưu token, thông tin người dùng và thời hạn phiên trong ứng dụng. |
| [`DTO/`](client/DTO/) | Kiểu dữ liệu gửi và nhận JSON. Các cặp `LoginRequest/LoginResponse` và `RegisterRequest/RegisterResponse` phục vụ đăng nhập, đăng ký. `MeResponse` và `UserDto` mô tả tài khoản. `ApiErrorResponse` và `MessageResponse` mô tả lỗi, thông báo. |
| [`Properties/`](client/Properties/), [`app.manifest`](client/app.manifest) | Thông tin assembly, tài nguyên, thiết lập ứng dụng và khai báo chạy trên Windows. |

### Tìm file giao diện

Thư mục [`GUI/`](client/GUI/) chia theo vai trò. Các file `FrmMain.<ChucNang>.cs` là các phần `partial` của cùng một cửa sổ chính. Với form dùng Visual Studio Designer, file `.cs` xử lý sự kiện, `.Designer.cs` khai báo bố cục và `.resx` chứa tài nguyên.

| Nhóm | File | Chức năng |
| --- | --- | --- |
| `Auth/` | [`FrmLogin.cs`](client/GUI/Auth/FrmLogin.cs), [`FrmRegister.cs`](client/GUI/Auth/FrmRegister.cs) | Đăng nhập, lấy thông tin phiên và đăng ký khách hàng. |
| `Auth/` | [`FrmForgotPassword.cs`](client/GUI/Auth/FrmForgotPassword.cs), [`FrmResetPassword.cs`](client/GUI/Auth/FrmResetPassword.cs), [`AuthLayout.cs`](client/GUI/Auth/AuthLayout.cs) | Yêu cầu mã qua email, đặt mật khẩu mới và bố cục chung cho form xác thực. |
| `Customer/` | [`FrmMain.CustomerNavigation.cs`](client/GUI/Customer/FrmMain.CustomerNavigation.cs), [`FrmMain.ProductList.cs`](client/GUI/Customer/FrmMain.ProductList.cs), [`FrmMain.ProductDetail.cs`](client/GUI/Customer/FrmMain.ProductDetail.cs) | Điều hướng cửa hàng, tìm và lọc sản phẩm, mở chi tiết. |
| `Customer/` | [`FrmMain.Cart.cs`](client/GUI/Customer/FrmMain.Cart.cs), [`FrmMain.Profile.cs`](client/GUI/Customer/FrmMain.Profile.cs) | Giỏ hàng, đặt COD và hồ sơ nhận hàng. |
| `Customer/` | [`FrmMain.StoreAppearance.cs`](client/GUI/Customer/FrmMain.StoreAppearance.cs), [`Assets/`](client/GUI/Customer/Assets/) | Giao diện cửa hàng và ảnh banner. |
| `Staff/` | [`FrmMain.StaffNavigation.cs`](client/GUI/Staff/FrmMain.StaffNavigation.cs) | Tạo tab cho nhân viên và quản lý, gắn nút với hàm xử lý. |
| `Staff/` | [`FrmMain.CategoryManagement.cs`](client/GUI/Staff/FrmMain.CategoryManagement.cs), [`FrmMain.ProductManagement.cs`](client/GUI/Staff/FrmMain.ProductManagement.cs), [`FrmMain.Thumbnails.cs`](client/GUI/Staff/FrmMain.Thumbnails.cs) | Quản lý cây danh mục, danh sách sản phẩm, cập nhật thông tin và hiển thị ảnh thu nhỏ. |
| `Staff/` | [`FrmMain.Inventory.cs`](client/GUI/Staff/FrmMain.Inventory.cs) | Form nhập kho, điều chỉnh tồn và xem lịch sử kho. Bảng tồn hiện tại dùng `LoadProducts()` trong `FrmMain.ProductManagement.cs`. |
| `Staff/` | [`FrmMain.PeopleList.cs`](client/GUI/Staff/FrmMain.PeopleList.cs), [`FrmMain.Customers.cs`](client/GUI/Staff/FrmMain.Customers.cs), [`FrmMain.Employees.cs`](client/GUI/Staff/FrmMain.Employees.cs) | Tải danh sách người dùng, mở đơn của một khách, tạo và khóa hoặc mở khóa nhân viên. |
| `Staff/` | [`FrmMain.Dashboard.cs`](client/GUI/Staff/FrmMain.Dashboard.cs) | Tab tổng quan của quản lý, xem số đơn, doanh thu và hàng sắp hết. |
| `Shared/` | [`FrmMain.cs`](client/GUI/Shared/FrmMain.cs), [`FrmMain.Navigation.cs`](client/GUI/Shared/FrmMain.Navigation.cs), [`FrmMain.Orders.cs`](client/GUI/Shared/FrmMain.Orders.cs) | Khởi tạo màn chính, chọn tab theo vai trò, tải lại khi có sự kiện và hiển thị danh sách, chi tiết đơn. |
| `Shared/` | [`RetailControls.cs`](client/GUI/Shared/RetailControls.cs), [`RetailList.cs`](client/GUI/Shared/RetailList.cs), [`FrmSessionInfo.cs`](client/GUI/Shared/FrmSessionInfo.cs), [`FrmEmpty.cs`](client/GUI/Shared/FrmEmpty.cs) | Control và hộp thoại dùng chung, bảng có tìm kiếm và phân trang, thông tin phiên và form mẫu. |
| `Components/` | [`Ui.cs`](client/GUI/Components/Ui.cs) | Thành phần giao diện dùng chung như màu, font, logo và nền. |

### Backend WordPress và dữ liệu

Khi tìm một API, mở `retail-core.php` hoặc `includes/store.php` để xem tuyến đó trỏ tới hàm nào. Ba file nghiệp vụ chính là `catalog.php` cho hàng hóa, `orders.php` cho đơn hàng và `people.php` cho người dùng.

| File | Trách nhiệm |
| --- | --- |
| [`retail-core.php`](backend/retail-core/retail-core.php) | Điểm nạp plugin. Đăng ký vai trò, tuyến tài khoản, JWT, tuyến đọc danh mục và sản phẩm công khai. |
| [`includes/store.php`](backend/retail-core/includes/store.php) | Đăng ký các tuyến nghiệp vụ, kiểm tra quyền theo vai trò, tạo bảng riêng, quản lý thao tác ghi và đọc sự kiện cho Socket. |
| [`includes/catalog.php`](backend/retail-core/includes/catalog.php) | Định dạng dữ liệu sản phẩm, lưu danh mục, sửa sản phẩm, tải ảnh và ghi lịch sử khi tồn kho thay đổi. |
| [`includes/orders.php`](backend/retail-core/includes/orders.php) | Đặt COD, kiểm tra giá và tồn, đổi trạng thái, hoàn kho khi hủy và tổng hợp dashboard. |
| [`includes/people.php`](backend/retail-core/includes/people.php) | Hồ sơ nhận hàng, tìm khách hàng hoặc nhân viên, tạo và khóa tài khoản nhân viên. |
| [`includes/mail.php`](backend/retail-core/includes/mail.php) | Gửi email chứa mã khôi phục mật khẩu. |
| [`composer.json`](backend/retail-core/composer.json), [`composer.lock`](backend/retail-core/composer.lock) | Khai báo và cố định phiên bản thư viện PHP dùng bởi plugin. |

Dữ liệu có sẵn của WordPress và WooCommerce được truy cập qua các hàm của hai hệ thống này. Ví dụ tên danh mục nằm ở `wp_terms.name`, mã danh mục cha ở `wp_term_taxonomy.parent` và tồn hiện tại ở khóa `_stock` trong `wp_postmeta` với tiền tố mặc định `wp_`. [Mã nguồn lưu danh mục của WordPress](https://developer.wordpress.org/reference/functions/wp_insert_term/) · [Lưu và đọc tồn kho của WooCommerce](https://woocommerce.github.io/code-reference/files/woocommerce-includes-data-stores-class-wc-product-data-store-cpt.html)

Retail Core tạo ba bảng nghiệp vụ trong `retail_store_install()`. Khi tra cứu trên máy, thay `wp_` bằng tiền tố của website nếu có cấu hình khác. [Hàm tạo bảng](backend/retail-core/includes/store.php#L11)

| Bảng | Lưu dữ liệu gì |
| --- | --- |
| `wp_retail_checkout_keys` | Khóa chống đặt trùng, mã băm của yêu cầu và ID đơn đã tạo. |
| `wp_retail_stock_moves` | Mỗi lần nhập, điều chỉnh, trừ hoặc hoàn kho, kèm số tồn sau thay đổi, lý do, người thao tác và liên kết đơn nếu có. |
| `wp_retail_events` | Sự kiện đơn hàng, danh mục và tồn kho để Socket Server đọc theo con trỏ. |

### Socket Server và cân bằng tải

Socket Server phục vụ kết nối từ WinForms. Load Balancer có thể đứng giữa hai bên để chọn một Socket Server cho mỗi kết nối TCP. WinForms gọi HTTP REST trực tiếp tới WordPress. [Chạy Socket Server](socket-server/README.md) · [Chạy cụm cân bằng tải](load-balancer/README.md)

| File hoặc nhóm file | Chức năng |
| --- | --- |
| [`socket-server/Server/Program.cs`](socket-server/Server/Program.cs), [`ServerOptions.cs`](socket-server/Server/ServerOptions.cs), [`appsettings.json`](socket-server/Server/appsettings.json) | Khởi động server, đọc và kiểm tra cổng, URL WordPress, thời hạn chờ và giới hạn kết nối. |
| [`Services/TcpSocketServer.cs`](socket-server/Server/Services/TcpSocketServer.cs), [`Clients/ClientConnection.cs`](socket-server/Server/Clients/ClientConnection.cs) | Lắng nghe TCP, nhận kết nối và đọc hoặc gửi từng dòng JSON. |
| [`Handlers/ClientHandler.cs`](socket-server/Server/Handlers/ClientHandler.cs), [`Models/Messages.cs`](socket-server/Server/Models/Messages.cs) | Định nghĩa gói tin và xử lý `health`, `auth`, `watch`, `ping`, `disconnect`. |
| [`Services/WordPressAuthService.cs`](socket-server/Server/Services/WordPressAuthService.cs) | Gọi `/permission-check` và `/socket-events` của WordPress. |
| [`socket-server/tests/integration.py`](socket-server/tests/integration.py) | Kiểm thử giao thức TCP và phản hồi từ WordPress giả lập. |
| [`load-balancer/start.ps1`](load-balancer/start.ps1), [`Proxy/appsettings.json`](load-balancer/Proxy/appsettings.json), [`Proxy/Options.cs`](load-balancer/Proxy/Options.cs) | Khởi động cụm local và cấu hình cổng, các server đích và thuật toán. |
| [`Proxy/Program.cs`](load-balancer/Proxy/Program.cs), [`Dashboard/Program.cs`](load-balancer/Dashboard/Program.cs) | Điểm chạy của proxy trên terminal và giao diện theo dõi cụm. |
| [`Proxy/TcpBalancer.cs`](load-balancer/Proxy/TcpBalancer.cs), [`Proxy/ServerPool.cs`](load-balancer/Proxy/ServerPool.cs) | Kiểm tra sức khỏe, chọn server bằng Least Connections hoặc Round Robin và chuyển tiếp TCP hai chiều. |
| [`Dashboard/MainForm.cs`](load-balancer/Dashboard/MainForm.cs), [`Rendering.cs`](load-balancer/Dashboard/Rendering.cs), [`Activity.cs`](load-balancer/Dashboard/Activity.cs), [`Simulation.cs`](load-balancer/Dashboard/Simulation.cs) | Hiển thị số kết nối và nhật ký, đổi thuật toán, bật hoặc tạm dừng server, tạo tải thử. Đây là dashboard mạng. Tab doanh thu của cửa hàng nằm trong WinForms. |
| [`load-balancer/tests/cluster.py`](load-balancer/tests/cluster.py) | Kiểm thử phân tải, giới hạn kết nối, lỗi server và kết nối lại. |

### Lần theo thao tác thực tế

| Thao tác | Đọc theo thứ tự |
| --- | --- |
| Đăng nhập | [`FrmLogin.cs`](client/GUI/Auth/FrmLogin.cs) → [`AuthService.cs`](client/Services/AuthService.cs) gọi `POST /login` và `GET /me` → [`retail-core.php`](backend/retail-core/retail-core.php) xác thực và trả vai trò. |
| Thêm danh mục con | [`FrmMain.CategoryManagement.cs`](client/GUI/Staff/FrmMain.CategoryManagement.cs) gửi `name` và `parent_id` qua `POST /admin/categories` → [`retail_save_category()`](backend/retail-core/includes/catalog.php#L95) lưu vào WordPress. `parent_id = 0` tạo danh mục cấp ngoài cùng. |
| Xem tồn hoặc lịch sử | [`FrmMain.StaffNavigation.cs`](client/GUI/Staff/FrmMain.StaffNavigation.cs) gắn nút cho tab **Kho hàng** → [`FrmMain.ProductManagement.cs`](client/GUI/Staff/FrmMain.ProductManagement.cs) gọi `GET /admin/products` để hiển thị `stock` → [`FrmMain.Inventory.cs`](client/GUI/Staff/FrmMain.Inventory.cs) gọi `GET /admin/stock/{id}` khi mở **Lịch sử**. |
| Đặt đơn COD | [`FrmMain.Cart.cs`](client/GUI/Customer/FrmMain.Cart.cs) gọi `POST /orders` → [`retail_place_order()`](backend/retail-core/includes/orders.php#L31) kiểm tra giỏ, tạo đơn WooCommerce và trừ tồn → [`FrmMain.Orders.cs`](client/GUI/Shared/FrmMain.Orders.cs) hiển thị đơn và thao tác theo vai trò. |

## Chạy module 1–7 trên máy local

1. Trong thư mục `backend/retail-core`, chạy `composer install`. Đưa thư mục `retail-core` kèm `vendor` vào `wp-content/plugins` của WordPress. Bật WooCommerce và Retail Core. Giữ cấu hình `RETAIL_JWT_SECRET` hiện có hoặc khai báo một khóa riêng tối thiểu 32 ký tự trong `wp-config.php`.
2. Trong WooCommerce, bật quản lý tồn kho và chọn đồng tiền cửa hàng. Luồng COD dùng sản phẩm loại **Simple product** có theo dõi số lượng. Sản phẩm mới tạo từ WinForms có tồn bằng 0. Nhập kho trước khi đặt thử.
3. Tạo tài khoản **Manager** đầu tiên trong phần Users của WordPress. Quản lý có thể tạo **Staff** trong WinForms. Khách hàng tự đăng ký từ màn hình đăng nhập. Đặt lại mật khẩu dùng dịch vụ gửi mail đã cấu hình trên WordPress.
4. Từ thư mục dự án, chạy Socket Server và build WinForms bằng .NET SDK 10 trên Windows có .NET Framework 4.8.

```powershell
dotnet run --project socket-server/Server/Server.csproj
```

Để chạy **ba Socket Server có cân bằng tải** trên Windows, dùng lệnh sau thay cho lệnh chạy một server ở trên. Hai chế độ dùng chung cổng `9001`. Đóng dashboard để dừng cụm. Xem [hướng dẫn TCP Load Balancer](load-balancer/README.md).

```powershell
.\load-balancer\start.ps1
```

Mở PowerShell thứ hai và chạy các lệnh sau.

```powershell
dotnet build client/RetailClient.csproj -c Release
.\client\bin\Release\RetailClient.exe
```

WinForms lấy URL REST và địa chỉ Socket từ `client/App.config`. Có thể ghi đè bằng các biến môi trường `RETAIL_API_URL`, `RETAIL_SOCKET_HOST` và `RETAIL_SOCKET_PORT`. Socket Server lấy URL WordPress và cổng TCP từ `socket-server/Server/appsettings.json`. Khi dùng URL khác, cập nhật `WordPressPermissionUrl` trong file đó.

### Luồng kiểm tra

- Nhân viên tạo một sản phẩm đơn giản, nhập số lượng và thử sửa danh mục hoặc ảnh.
- Khách tìm sản phẩm, thêm vào giỏ, đặt COD và mở **Đơn của tôi**.
- Nhân viên mở **Quản lý đơn**, xác nhận đơn, chuyển sang đang giao rồi đánh dấu hoàn thành sau khi thu tiền. Quản lý xem số đơn và doanh thu theo ngày Việt Nam trong **Dashboard**.
- Tạo thêm một đơn đang chờ và hủy với lý do. Đối chiếu tồn kho và lịch sử nhập, trừ, hoàn kho. Đơn hoàn thành và đơn đã hủy là trạng thái cuối.
- Thử khóa một nhân viên đang đăng nhập. API và Socket sẽ từ chối phiên cũ; sau khi mở khóa, nhân viên đăng nhập lại.

Giá và tồn kho lấy từ WooCommerce. Đơn COD có phí giao hàng bằng 0 và được ghi vào WooCommerce. Retail Core tự tạo ba bảng nhỏ để lưu mã chống trùng đơn, lịch sử kho và sự kiện. Dashboard tổng hợp các đơn tạo trong WinForms. Socket kiểm tra thay đổi khoảng 2 giây một lần và WinForms tải dữ liệu mới khi kết nối lại. Khi Socket gián đoạn, các thao tác REST và nút làm mới vẫn dùng được.


### Gửi mã khôi phục qua Gmail

Bật xác minh hai bước cho Gmail dùng để gửi thư và tạo **Mật khẩu ứng dụng**. [Hướng dẫn của Google](https://support.google.com/accounts/answer/185833)

Trong `wp-config.php` của website WordPress, điền hai giá trị bên dưới trước dòng nạp `wp-settings.php`. Trên Laragon của dự án, file này nằm ở `D:/laragon/www/retail-management/wp-config.php`.

```php
define('RETAIL_GMAIL_ADDRESS', '');
define('RETAIL_GMAIL_APP_PASSWORD', '');
```

`RETAIL_GMAIL_ADDRESS` là địa chỉ Gmail gửi thư. `RETAIL_GMAIL_APP_PASSWORD` là Mật khẩu ứng dụng 16 ký tự. Điền hai giá trị ngay trên máy chạy WordPress.

Đăng ký một tài khoản thử bằng email bạn có thể mở. Trong WinForms, chọn **Quên mật khẩu**, nhập email đó rồi kiểm tra hộp thư đến hoặc thư rác. Lấy tên đăng nhập và mã khôi phục từ thư để dùng trong màn **Đặt lại mật khẩu**.

Phần khôi phục kết nối tới `smtp.gmail.com:587` bằng STARTTLS. Khi cả hai giá trị để trống, thư tiếp tục đi qua cấu hình gửi mail của WordPress, ví dụ Mailpit trên Laragon. [Thông số SMTP của Google](https://developers.google.com/workspace/gmail/imap/imap-smtp)


## REST API

API của plugin **Retail Core** dùng base URL `http://retail-management.test/wp-json/retail/v1` trên máy local. Các đường dẫn trong bảng nối tiếp sau base URL này. WinForms đọc địa chỉ từ [`client/App.config`](client/App.config), có thể ghi đè bằng `RETAIL_API_URL`.

### Luồng xử lý

```mermaid
flowchart LR
    UI["WinForms"] -->|HTTP REST| WP["WordPress · Retail Core"]
    WP --> WC["WooCommerce · sản phẩm, tồn kho, đơn hàng"]
    WP --> DB["MySQL · lịch sử kho, mã chống trùng, sự kiện"]
    UI -->|TCP| Socket["Socket Server"]
    Socket -->|REST · kiểm tra quyền và đọc sự kiện| WP
    Socket -->|Thông báo cập nhật| UI
```

WinForms gọi REST để đọc và ghi dữ liệu. Khi có thông báo TCP, WinForms gọi lại REST để lấy dữ liệu mới. Có thể đặt [TCP Load Balancer](load-balancer/README.md) giữa WinForms và các Socket Server.

| Nhóm | Dùng khi |
| --- | --- |
| [Tài khoản và phiên](#tài-khoản-và-phiên) | Đăng ký, đăng nhập, lấy vai trò, đăng xuất và khôi phục mật khẩu |
| [Danh mục và sản phẩm](#danh-mục-và-sản-phẩm) | Duyệt cửa hàng, tìm sản phẩm, chỉnh thông tin và tải ảnh |
| [Kho hàng](#kho-hàng) | Xem tồn, nhập kho, điều chỉnh và xem lịch sử |
| [Hồ sơ và đơn hàng của khách](#hồ-sơ-và-đơn-hàng-của-khách) | Cập nhật người nhận, đặt COD, xem hoặc hủy đơn |
| [Quản lý đơn hàng](#quản-lý-đơn-hàng) | Lọc đơn, xác nhận, giao, hoàn thành hoặc hủy |
| [Khách hàng, nhân viên và báo cáo](#khách-hàng-nhân-viên-và-báo-cáo) | Tra cứu người dùng, quản lý tài khoản nhân viên và xem doanh thu |
| [Socket và cập nhật thời gian thực](#socket-và-cập-nhật-thời-gian-thực) | Kiểm tra quyền kết nối và nhận thông báo khi dữ liệu thay đổi |

### Gửi yêu cầu và đọc phản hồi

- Gửi `Content-Type: application/json` khi có body JSON. Tuyến tải ảnh dùng `multipart/form-data`.
- Tuyến yêu cầu đăng nhập nhận `Authorization: Bearer <access_token>`. Lấy token từ `POST /login`. Token có hiệu lực 3.600 giây.
- Các vai trò trong bảng là **Khách** (`retail_customer`), **Nhân viên** (`retail_staff`) và **Quản lý** (`retail_manager`). **Công khai** có thể gọi trước đăng nhập.
- `{id}` là ID số của đối tượng ghi trong cột chức năng. `page` bắt đầu từ 1 và mặc định là 1. Kích thước trang tùy tuyến.
- Phản hồi thành công có `success: true` cùng các trường liệt kê trong bảng. Thao tác đọc và cập nhật thường trả `200`, các thao tác tạo mới có thể trả `201`.
- Lỗi WordPress thường có `code`, `message` và `data.status`. Ví dụ `401` khi token thiếu, sai, hết hạn hoặc đã bị thu hồi, `403` khi thiếu quyền và `409` khi dữ liệu xung đột với trạng thái hiện tại. Chi tiết sản phẩm công khai trả `404` với `success: false` và `message` nếu không tìm thấy.

### Tài khoản và phiên

| Tuyến | Quyền | Body JSON | Kết quả |
| --- | --- | --- | --- |
| `POST /register` | Công khai | `username`, `email`, `password` | Tạo Khách và trả `user_id` (`201`). Mật khẩu tối thiểu 8 byte. |
| `POST /login` | Công khai | `username`, `password` | `user_id`, `access_token`, `token_type` và `expires_in`. |
| `GET /me` | JWT hợp lệ | — | `user` gồm `id`, `username`, `email` và `roles` để WinForms chọn giao diện theo vai trò. |
| `POST /logout` | JWT hợp lệ | — | Thu hồi các token hiện có của tài khoản, trả `message`. |
| `POST /forgot-password` | Công khai | `email` | Yêu cầu gửi mã khôi phục. Phản hồi `message` giống nhau cho email có hoặc không có tài khoản. |
| `POST /reset-password` | Công khai, cần mã khôi phục | `username`, `key`, `new_password` | Đặt mật khẩu mới và trả `message`. `key` là mã trong email. |

Luồng vào ứng dụng đi từ `POST /login` → `GET /me` → tải màn hình theo vai trò. Ví dụ body đăng nhập là `{"username":"nhanvien_demo","password":"<mat_khau>"}`. Phản hồi đăng nhập cấp `access_token` để gửi trong header của các yêu cầu tiếp theo.

Luồng quên mật khẩu đi từ `POST /forgot-password` → lấy mã trong email → `POST /reset-password` → đăng nhập lại. API giới hạn gửi lại trong 60 giây cho cùng một email. Sau khi đổi mật khẩu, mã khôi phục đã dùng và các JWT cũ hết hiệu lực. [Khai báo tuyến và xử lý tài khoản](backend/retail-core/retail-core.php#L58)

### Danh mục và sản phẩm

| Tuyến | Quyền | Đầu vào | Kết quả |
| --- | --- | --- | --- |
| `GET /categories` | Công khai | — | `categories` gồm `id`, `name`, `slug`, `parent_id`. Có cả danh mục trống. |
| `GET /products` | Công khai | Query `search`, `category` (slug), `page`, `per_page` | `products` và `pagination` gồm `page`, `per_page`, `total`, `total_pages`. Mặc định 10 sản phẩm/trang, tối đa 50. |
| `GET /products/{id}` | Công khai | ID sản phẩm | `product` kèm `description` và `short_description`. |
| `POST /admin/categories` | Nhân viên, Quản lý | JSON `name`, `parent_id` (mặc định `0`), `id` khi sửa | ID danh mục. Bỏ `id` để tạo. |
| `DELETE /admin/categories/{id}` | Nhân viên, Quản lý | ID danh mục | Xóa danh mục trống, không có danh mục con. Danh mục mặc định được bảo vệ. |
| `GET /admin/products` | Nhân viên, Quản lý | Query `page`, `search` | `products` và `pagination.total_pages`, 25 sản phẩm đơn giản/trang. Dùng chung cho **Sản phẩm** và **Kho hàng**. |
| `POST /admin/products` | Nhân viên, Quản lý | JSON `name`, `price`, `description`, `status` (`publish` hoặc `draft`), `category_id` tùy chọn, `id` khi sửa | `product`. Bỏ `id` để tạo sản phẩm đơn giản với tồn ban đầu bằng 0. `category_id: 0` xóa gán danh mục. |
| `POST /admin/products/{id}/image` | Nhân viên, Quản lý | Tệp `image` trong `multipart/form-data` | `product` có `image_url`. Nhận JPG, PNG hoặc WebP tối đa 5 MB. |

Thông tin sản phẩm dùng chung có `id`, `name`, `price`, `currency`, `status`, `stock`, `stock_status`, `can_order` và `image_url`. [Tuyến công khai](backend/retail-core/retail-core.php#L480) · [Xử lý danh mục và sản phẩm](backend/retail-core/includes/catalog.php)

### Kho hàng

Mở **Kho hàng** hoặc **Tìm / làm mới** gọi `GET /admin/products?page=1&search=`. Backend lấy tồn hiện tại bằng `get_stock_quantity()` của WooCommerce và trả trường `products[].stock`. WinForms dùng trường đó cho cột **Tồn kho** và hiển thị `–` khi giá trị là `null`. [Backend](backend/retail-core/includes/catalog.php#L5) · [WinForms](client/GUI/Staff/FrmMain.ProductManagement.cs#L17)

| Tuyến | Quyền | Đầu vào | Kết quả |
| --- | --- | --- | --- |
| `GET /admin/stock/{id}` | Nhân viên, Quản lý | ID sản phẩm, query `page` | `moves` và `has_more`, tối đa 50 giao dịch/trang, mới nhất trước. |
| `POST /admin/stock/{id}` | Nhân viên, Quản lý | ID sản phẩm, JSON `mode`, `quantity`, `reason` | Cập nhật tồn và trả `product`. WinForms tải lại danh sách sau khi lưu. |

Cùng một tuyến `POST` phục vụ hai thao tác. Với **Nhập kho**, `mode: "import"` cộng thêm `quantity` dương vào tồn hiện tại. Với **Điều chỉnh tồn**, `mode: "adjust"` đặt tồn bằng `quantity` đã kiểm kê, có thể bằng 0. Cả hai cần lý do. Yêu cầu dưới đây đặt tồn sản phẩm `20` về `10`.

```http
POST /wp-json/retail/v1/admin/stock/20
Authorization: Bearer <access_token>
Content-Type: application/json

{"mode":"adjust","quantity":10,"reason":"Kiểm kê cuối ngày"}
```

Với tiền tố mặc định `wp_`, sản phẩm là bản ghi `post_type = 'product'` trong `wp_posts`. WooCommerce lưu tồn hiện tại ở `wp_postmeta` với `post_id` bằng ID sản phẩm, `meta_key = '_stock'` và số lượng trong `meta_value`. [Mã nguồn WooCommerce đọc tồn kho](https://woocommerce.github.io/code-reference/files/woocommerce-includes-data-stores-class-wc-product-data-store-cpt.html)

Retail Core ghi lịch sử riêng vào bảng `wp_retail_stock_moves`. Một giao dịch có `change_qty`, `stock_after`, `order_id`, `actor_id`, `reason` và `created_at` theo UTC. Luồng nhập, điều chỉnh, đặt đơn và hủy đơn đều dùng hàm `retail_set_stock()` để cập nhật tồn và ghi lịch sử. [Backend kho](backend/retail-core/includes/catalog.php#L176) · [WinForms kho](client/GUI/Staff/FrmMain.Inventory.cs)

### Hồ sơ và đơn hàng của khách

| Tuyến | Quyền | Đầu vào | Kết quả |
| --- | --- | --- | --- |
| `GET /profile` | Khách | — | `profile` gồm `id`, `username`, `email`, `name`, `phone`, `address` và `locked`. |
| `POST /profile` | Khách | JSON `name`, `phone`, `address` | Cập nhật thông tin nhận hàng mặc định, trả `profile`. |
| `POST /orders` | Khách | Header `Idempotency-Key` (UUID v4). JSON `items`, `recipient`, `expected_subtotal` | Tạo đơn COD trạng thái `pending`, trừ tồn và trả `order` (`201`). |
| `GET /orders` | Khách | Query `page`, `status` tùy chọn | `orders` của mình và `pagination.total_pages`, 25 đơn/trang. |
| `GET /orders/{id}` | Khách | ID đơn của mình | `order` kèm `items`, `phone`, `address` và `cancel_reason`. |
| `POST /orders/{id}/cancel` | Khách | ID đơn của mình, JSON `reason` | Hủy đơn đang `pending`, hoàn tồn và trả `order`. |

Ví dụ body đặt COD với số lượng 2 cho sản phẩm mã `20`, giá mỗi sản phẩm `35000` theo đơn vị tiền của cửa hàng.

```json
{
  "items": [{"product_id": 20, "quantity": 2}],
  "recipient": {"name": "Nguyễn Văn A", "phone": "0900000000", "address": "Thủ Đức, TP.HCM"},
  "expected_subtotal": "70000"
}
```

Backend kiểm tra sản phẩm, giá và lượng hàng còn bán được trước khi tạo đơn. Giá hoặc tồn thay đổi có thể trả `409`, ví dụ `price_changed` hoặc `out_of_stock`. Nếu cần gửi lại cùng yêu cầu do mất phản hồi, dùng lại `Idempotency-Key` và cùng nội dung để nhận đơn đã tạo (`200`). Cùng khóa với nội dung khác trả `409 duplicate_key`. [Xử lý hồ sơ](backend/retail-core/includes/people.php#L30) · [Xử lý đặt COD](backend/retail-core/includes/orders.php#L31)

### Quản lý đơn hàng

| Tuyến | Quyền | Đầu vào | Kết quả |
| --- | --- | --- | --- |
| `GET /admin/orders` | Nhân viên, Quản lý | Query `page`, `status`, `customer_id` tùy chọn | `orders` từ WinForms và `pagination.total_pages`, 25 đơn/trang. |
| `GET /admin/orders/{id}` | Nhân viên, Quản lý | ID đơn từ WinForms | Chi tiết `order`. |
| `POST /admin/orders/{id}/status` | Nhân viên, Quản lý | ID đơn, JSON `status` và `reason` khi hủy | Chuyển trạng thái và trả `order`. |

Trạng thái khi xử lý thành công đi từ `pending` (chờ xác nhận) → `on-hold` (đã xác nhận) → `processing` (đang giao) → `completed` (hoàn thành). Nhân viên và quản lý có thể chuyển `pending` hoặc `on-hold` sang `cancelled`, đồng thời hoàn tồn. `completed` và `cancelled` là trạng thái cuối. [Xử lý trạng thái đơn](backend/retail-core/includes/orders.php#L249)

### Khách hàng, nhân viên và báo cáo

| Tuyến | Quyền | Đầu vào | Kết quả |
| --- | --- | --- | --- |
| `GET /admin/customers` | Nhân viên, Quản lý | Query `page`, `search` | `people` và `pagination.total_pages`, 25 khách/trang. Dùng `customer_id` để lọc đơn của khách. |
| `GET /admin/employees` | Quản lý | Query `page`, `search` | `people` và `pagination.total_pages`, 25 nhân viên/trang. |
| `POST /admin/employees` | Quản lý | JSON `username`, `email`, `password`, `name` | Tạo tài khoản Nhân viên, trả `person` (`201`). |
| `POST /admin/employees/{id}/lock` | Quản lý | ID nhân viên, JSON `locked` kiểu boolean | Khóa hoặc mở khóa và trả `person`. Khi đổi trạng thái, phiên cũ bị thu hồi. |
| `GET /admin/dashboard` | Quản lý | Query `from` và `to` dạng `YYYY-MM-DD` | `order_count`, `counts`, `revenue`, `daily_revenue` và `low_stock`. |

Dashboard mặc định lấy từ đầu tháng đến hôm nay theo giờ Việt Nam. `counts` đếm theo ngày tạo, còn `revenue` và `daily_revenue` lấy đơn hoàn thành theo ngày hoàn thành và tách theo đồng tiền. `low_stock` là danh sách sản phẩm đang bán có theo dõi tồn và còn tối đa 5. [Xử lý người dùng](backend/retail-core/includes/people.php) · [Xử lý dashboard](backend/retail-core/includes/orders.php#L304)

### Socket và cập nhật thời gian thực

| Tuyến REST do Socket Server gọi | Quyền | Đầu vào và kết quả |
| --- | --- | --- |
| `GET /permission-check` | JWT và capability `retail_view_orders`, mặc định cấp cho Nhân viên và Quản lý | Kiểm tra quyền khi Socket nhận `auth`. Thành công trả `success: true` và `message`. |
| `GET /socket-events` | Khách, Nhân viên, Quản lý | Bỏ `after` để lấy con trỏ mới nhất. Gửi `after=<cursor>` để nhận `cursor` mới và `events` gồm `type`, `id`. Khách nhận sự kiện đơn của mình và sự kiện kho, danh mục. |

WinForms kết nối TCP mặc định tại `127.0.0.1:9001`. Mỗi thông điệp là một dòng JSON UTF-8. `auth` và `watch` mang trường `token` với giá trị access token.

| Thông điệp TCP gửi lên | Phản hồi |
| --- | --- |
| `watch` | `auth_result`, sau đó `changed` hoặc `pong`. Socket đọc `/socket-events` khoảng mỗi 2 giây. |
| `auth` | `auth_result` để kiểm tra quyền xem đơn. |
| `ping` | `pong` sau khi xác thực bằng `auth`. |
| `disconnect` | `disconnected`, sau đó đóng kết nối. |
| `health` | `health` cho TCP Load Balancer kiểm tra Socket Server, sau đó đóng kết nối. |

Sự kiện `catalog_changed`, `stock_changed`, `order_created` và `order_updated` báo cho WinForms tải lại dữ liệu liên quan. [Giao thức Socket](socket-server/README.md) · [Khai báo tuyến nghiệp vụ REST](backend/retail-core/includes/store.php#L85)
