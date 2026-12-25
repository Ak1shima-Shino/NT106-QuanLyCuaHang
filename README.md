# NT106-QuanLyCuaHang

Đồ án NT106 - Ứng dụng quản lý cửa hàng

Xem [ảnh giao diện WinForms theo vai trò](docs/ui/README.md) và [hướng dẫn mô phỏng kết nối TCP](load-balancer/README.md).

Để hiện đơn vị tiền và biểu đồ theo ngày, cập nhật hai file `includes/catalog.php` và `includes/orders.php` trong bản plugin Retail Core đang chạy từ `backend/retail-core/`. API trả thêm `currency` cho sản phẩm và `daily_revenue` cho màn hình tổng quan. Biểu đồ dùng ngày hoàn thành đơn theo giờ Việt Nam, còn số lượng và trạng thái đơn dùng ngày tạo. Các đồng tiền được thống kê riêng. Không cần thay đổi schema.

## Cấu trúc thư mục

```text
NT106-QuanLyCuaHang/
├── client/                          # Ứng dụng C# WinForms
│   ├── GUI/                         # Giao diện
│   │   ├── Auth/                    # Đăng nhập, đăng ký
│   │   ├── Customer/                # Cửa hàng, giỏ hàng và hồ sơ khách hàng
│   │   ├── Staff/                   # Giao diện Nhân viên/Quản lý
│   │   └── Shared/                  # Thành phần dùng chung
│   ├── DTO/                         # Class nhận/gửi JSON
│   ├── Services/                    # Gọi REST API và TCP Server
│   └── Helpers/                     # Hàm tiện ích
│
├── backend/                         # Backend PHP / WordPress
│   └── retail-core/
│       ├── retail-core.php          # File chính của plugin
│       ├── README.md                # Tài liệu plugin
│       └── includes/
│           ├── routes/             # Khai báo REST API
│           ├── controllers/        # Xử lý request, trả JSON
│           ├── models/             # Truy vấn dữ liệu
│           ├── database/           # Tạo/migrate bảng
│           ├── middlewares/        # Auth, phân quyền
│           └── helpers/            # Hàm PHP dùng chung
│
├── load-balancer/                   # Proxy TCP, dashboard và kiểm thử nhiều server
├── socket-server/                   # C# TCP Server
│   └── Server/
│       ├── Clients/                # Quản lý client kết nối
│       ├── Handlers/               # Xử lý message/event
│       ├── Models/                 # Object message/event
│       └── Services/               # Logic realtime
│
├── database/                        # Thiết kế cơ sở dữ liệu
│   ├── ERD/                         # Sơ đồ ERD
│   ├── schema.sql                   # Cấu trúc bảng
│   ├── sample-data.sql              # Dữ liệu mẫu
│   └── README.md
│
├── docs/                            # Tài liệu đồ án
│   ├── architecture/                # Kiến trúc hệ thống
│   ├── use-case/                    # Use Case
│   ├── api/                         # API docs + JSON mẫu
│   ├── ui/                          # Mockup / ảnh giao diện
│   └── diagrams/                    # File draw.io
│
├── .gitignore
└── README.md
```

## Tìm file giao diện

Tên form dùng quy ước `Frm` + chức năng bằng tiếng Anh, ví dụ `FrmLogin` là
màn đăng nhập, `FrmSessionInfo` là thông tin phiên đăng nhập. File `.Designer.cs`
và `.resx` đi kèm giữ cùng tên với form để Visual Studio nhận đúng bộ file.

Màn chính tên là `FrmMain`. Các file `FrmMain.<ChucNang>.cs` là các phần
`partial` của cùng màn chính, được chia theo chức năng. Chúng cùng dùng namespace
`RetailClient.GUI.Shared` để chia sẻ trạng thái và xử lý sự kiện. Giao diện trong
các file này được tạo bằng code, nên không có `.Designer.cs` riêng.

Các đường dẫn dưới đây tính từ `client/GUI/`:

| File | Chức năng |
|---|---|
| `Auth/FrmLogin.cs` | Đăng nhập |
| `Auth/FrmRegister.cs` | Đăng ký |
| `Auth/FrmForgotPassword.cs` | Quên mật khẩu |
| `Auth/FrmResetPassword.cs` | Đặt lại mật khẩu |
| `Shared/FrmMain.cs` | Khởi tạo màn chính, phân quyền, kết nối Socket và phiên đăng nhập |
| `Customer/FrmMain.CustomerNavigation.cs` | Tạo các tab và thanh điều hướng khách hàng |
| `Customer/FrmMain.ProductList.cs` | Danh sách, tìm kiếm và phân trang sản phẩm |
| `Customer/FrmMain.ProductDetail.cs` | Cửa sổ chi tiết sản phẩm (`ShowProduct`) |
| `Customer/FrmMain.Cart.cs` | Giỏ hàng và đặt hàng COD |
| `Customer/FrmMain.Profile.cs` | Tab Tài khoản của khách hàng |
| `Customer/FrmMain.StoreAppearance.cs` | Màu sắc, font, nút và ảnh cho giao diện cửa hàng của khách hàng |
| `Staff/FrmMain.StaffNavigation.cs` | Tạo các tab nhân viên và quản lý |
| `Staff/FrmMain.ProductManagement.cs` | Thêm, sửa sản phẩm và tải ảnh |
| `Staff/FrmMain.CategoryManagement.cs` | Quản lý danh mục |
| `Staff/FrmMain.Inventory.cs` | Nhập kho, điều chỉnh tồn và lịch sử kho |
| `Staff/FrmMain.Customers.cs` | Xem đơn của khách hàng |
| `Staff/FrmMain.Employees.cs` | Tạo, khóa và mở khóa nhân viên |
| `Staff/FrmMain.PeopleList.cs` | Tải danh sách khách hàng và nhân viên |
| `Staff/FrmMain.Dashboard.cs` | Thống kê đơn hàng, doanh thu và hàng sắp hết |
| `Shared/FrmMain.Orders.cs` | Tab Đơn của tôi cho khách hàng, tab Quản lý đơn cho nhân viên và quản lý |
| `Shared/RetailControls.cs` | Các hàm tạo control và hộp thoại dùng chung |
| `Shared/RetailList.cs` | Bảng danh sách có tìm kiếm và phân trang |
| `Shared/FrmSessionInfo.cs` | Form thông tin phiên đăng nhập |
| `Shared/FrmEmpty.cs` | Form mẫu trống, trước đây là `Form1`, chưa được sử dụng |

Ảnh banner cửa hàng nằm ở `Customer/Assets/store-hero.png`.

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

Backend cung cấp REST API thông qua plugin **Retail Core** trên WordPress.
Ứng dụng C# WinForms sử dụng API để xác thực người dùng và thực hiện
các chức năng của hệ thống.

### API Overview

| Property | Value |
|---|---|
| Base URL | `http://retail-management.test/wp-json/retail/v1` |
| API Version | `v1` |
| Data Format | JSON |
| Authentication | Bearer JWT |
| Signing Algorithm | HS256 |
| Access Token Lifetime | 3.600 giây (1 giờ) |

Base URL trên sử dụng địa chỉ WordPress trong môi trường local.
Thay địa chỉ này bằng URL tương ứng khi chạy trên môi trường khác.

Các endpoint bên dưới được viết tương đối so với Base URL.

**Request Headers — JSON body**

```http
Content-Type: application/json
```

**Request Headers — Bearer authentication**

```http
Authorization: Bearer <access_token>
```

Các giá trị tài khoản, ID và token trong ví dụ chỉ mang tính minh họa.

### Response Format

**Success Response**

Sử dụng HTTP status tương ứng và trường `success: true`.
Các trường dữ liệu còn lại được mô tả tại từng endpoint.

**Error Response**

Sử dụng cấu trúc lỗi của WordPress REST API:

```json
{
  "code": "invalid_credentials",
  "message": "Ten dang nhap hoac mat khau khong dung",
  "data": {
    "status": 401
  }
}
```

| Field | Type | Description |
|---|---|---|
| `code` | string | Error code để client xác định cách xử lý |
| `message` | string | Error message mô tả lỗi |
| `data.status` | integer | HTTP status code tương ứng |

Client xử lý lỗi dựa trên HTTP status code và `code`, không phụ thuộc
vào nội dung chính xác của `message`.

### Authentication

Nhóm API quản lý đăng ký, đăng nhập, thông tin tài khoản, đăng xuất
và khôi phục mật khẩu.

#### Endpoint Summary

| Method | Endpoint | Description | Authentication |
|---|---|---|---|
| POST | `/register` | Đăng ký tài khoản khách hàng | None |
| POST | `/login` | Đăng nhập và cấp access token | None |
| GET | `/me` | Lấy thông tin tài khoản hiện tại | Bearer JWT |
| POST | `/logout` | Đăng xuất và thu hồi token | Bearer JWT |
| POST | `/forgot-password` | Yêu cầu khôi phục mật khẩu qua email | None |
| POST | `/reset-password` | Đặt lại mật khẩu bằng mã khôi phục | Reset key trong request body |

#### Register

`POST /register`

Tạo tài khoản mới với role `retail_customer`.
Role được gán bởi server; client không được lựa chọn role
thông qua endpoint này.

**Authentication:** None.

**Request Body**

| Field | Type | Required | Description |
|---|---|---|---|
| `username` | string | Yes | Tên đăng nhập hợp lệ theo quy tắc WordPress |
| `email` | string | Yes | Địa chỉ email hợp lệ |
| `password` | string | Yes | Mật khẩu dài tối thiểu 8 byte |

Khoảng trắng đầu/cuối của `username` và `email` được loại bỏ.
Tên đăng nhập và email được WordPress kiểm tra khi tạo tài khoản,
bao gồm kiểm tra trùng lặp.

**Request Example**

```json
{
  "username": "customer_demo",
  "email": "customer@example.com",
  "password": "DemoPass123!"
}
```

**Success Response — `201 Created`**

```json
{
  "success": true,
  "user_id": 12
}
```

| Field | Type | Description |
|---|---|---|
| `success` | boolean | Kết quả xử lý |
| `user_id` | integer | ID tài khoản vừa được tạo |

**Error Responses**

| HTTP Status | Error Code | Description |
|---|---|---|
| 400 | `invalid_input` | Thiếu field, sai kiểu dữ liệu hoặc thông tin đăng ký không hợp lệ |
| 400 | `registration_failed` | Không thể tạo tài khoản, ví dụ tên đăng nhập hoặc email đã tồn tại |

**Notes**

Đăng ký thành công không tự đăng nhập. Client cần gọi `/login`
để nhận access token.

#### Login

`POST /login`

Xác thực thông tin tài khoản thông qua WordPress và cấp JWT
để sử dụng với các endpoint yêu cầu authentication.

**Authentication:** None.

**Request Body**

| Field | Type | Required | Description |
|---|---|---|---|
| `username` | string | Yes | Định danh đăng nhập được WordPress hỗ trợ; không được rỗng sau khi loại bỏ khoảng trắng đầu/cuối |
| `password` | string | Yes | Mật khẩu tài khoản; không được rỗng |

**Request Example**

```json
{
  "username": "customer_demo",
  "password": "DemoPass123!"
}
```

**Success Response — `200 OK`**

```json
{
  "success": true,
  "user_id": 12,
  "access_token": "<access_token>",
  "token_type": "Bearer",
  "expires_in": 3600
}
```

| Field | Type | Description |
|---|---|---|
| `success` | boolean | Kết quả xử lý |
| `user_id` | integer | ID tài khoản đã xác thực |
| `access_token` | string | JWT dùng để gọi API |
| `token_type` | string | Loại token, có giá trị `Bearer` |
| `expires_in` | integer | Thời gian hiệu lực, tính bằng giây |

**Error Responses**

| HTTP Status | Error Code | Description |
|---|---|---|
| 400 | `invalid_input` | Dữ liệu đăng nhập thiếu, rỗng hoặc sai kiểu |
| 401 | `invalid_credentials` | Thông tin đăng nhập không chính xác |
| 500 | `jwt_config_error` | Server chưa cấu hình signing key hợp lệ |

**Notes**

Access token hết hạn sau 1 giờ. Hiện chưa cung cấp refresh token endpoint;
người dùng cần đăng nhập lại để nhận token mới.

#### Get Current User

`GET /me`

Trả về thông tin của tài khoản được xác định từ JWT.
Client không cần gửi user ID.

**Authentication:** Bearer JWT.

**Request Headers**

```http
Authorization: Bearer <access_token>
```

**Request Body:** None.

**Success Response — `200 OK`**

```json
{
  "success": true,
  "user": {
    "id": 12,
    "username": "customer_demo",
    "email": "customer@example.com",
    "roles": [
      "retail_customer"
    ]
  }
}
```

| Field | Type | Description |
|---|---|---|
| `user.id` | integer | ID tài khoản |
| `user.username` | string | Tên đăng nhập |
| `user.email` | string | Email tài khoản |
| `user.roles` | array of strings | Danh sách role hiện tại |

**Error Responses**

Áp dụng bảng **Common Authentication Errors** bên dưới.

#### Logout

`POST /logout`

Thu hồi toàn bộ JWT đã cấp trước đó cho tài khoản đang đăng nhập.
Các token cũ trên thiết bị khác cũng mất hiệu lực.

**Authentication:** Bearer JWT.

**Request Headers**

```http
Authorization: Bearer <access_token>
```

**Request Body:** None.

**Success Response — `200 OK`**

```json
{
  "success": true,
  "message": "Da dang xuat"
}
```

**Error Responses**

Áp dụng bảng **Common Authentication Errors** bên dưới.

**Notes**

Sau khi thành công, client xóa token đang lưu và chuyển người dùng
về màn hình đăng nhập. Token cũ tiếp tục gọi protected endpoint
sẽ bị từ chối.

#### Forgot Password

`POST /forgot-password`

Yêu cầu gửi hướng dẫn khôi phục tới email của tài khoản.
Email chứa tên đăng nhập và reset key để sử dụng tại
endpoint `/reset-password`.

**Authentication:** None.

**Request Body**

| Field | Type | Required | Description |
|---|---|---|---|
| `email` | string | Yes | Email của tài khoản cần khôi phục |

**Request Example**

```json
{
  "email": "customer@example.com"
}
```

**Success Response — `200 OK`**

```json
{
  "success": true,
  "message": "Neu email ton tai, huong dan khoi phuc se duoc gui"
}
```

**Error Responses**

| HTTP Status | Error Code | Description |
|---|---|---|
| 400 | `invalid_input` | Email bị thiếu, sai kiểu hoặc không đúng định dạng |

**Notes**

- Với email đúng định dạng, response không tiết lộ tài khoản
  có tồn tại trong hệ thống hay không.
- Hệ thống giới hạn gửi lại trong khoảng 60 giây cho cùng một email.
  Request trong khoảng này vẫn nhận response chung như trên.
- `200 OK` không xác nhận email đã được gửi hoặc đã đến hộp thư.
- Chức năng yêu cầu WordPress được cấu hình gửi email.

#### Reset Password

`POST /reset-password`

Xác minh reset key với tài khoản tương ứng và cập nhật mật khẩu mới.
Endpoint không yêu cầu JWT; việc xác minh dựa trên `username` và `key`.

**Authentication:** Reset key trong request body; không yêu cầu Bearer JWT.

**Request Body**

| Field | Type | Required | Description |
|---|---|---|---|
| `username` | string | Yes | Tên đăng nhập được cung cấp trong email khôi phục |
| `key` | string | Yes | Reset key nhận qua email |
| `new_password` | string | Yes | Mật khẩu mới dài tối thiểu 8 byte |

**Request Example**

```json
{
  "username": "customer_demo",
  "key": "<reset_key>",
  "new_password": "NewDemoPass456!"
}
```

**Success Response — `200 OK`**

```json
{
  "success": true,
  "message": "Da dat lai mat khau"
}
```

**Error Responses**

| HTTP Status | Error Code | Description |
|---|---|---|
| 400 | `invalid_input` | Thiếu field, sai kiểu hoặc dữ liệu không đạt yêu cầu |
| 400 | `invalid_reset_key` | Reset key không hợp lệ hoặc đã hết hạn |

**Notes**

Sau khi đặt lại mật khẩu thành công:

- Reset key đã sử dụng không còn hợp lệ.
- Các JWT cũ của tài khoản bị thu hồi.
- Người dùng cần đăng nhập lại bằng mật khẩu mới.

Thời hạn reset key được quản lý bởi WordPress.

#### Common Authentication Errors

Bảng sau áp dụng cho các endpoint yêu cầu Bearer JWT
trong nhóm Authentication: `/me` và `/logout`.

| HTTP Status | Error Code | Description |
|---|---|---|
| 401 | `missing_token` | Thiếu Authorization header hoặc sai định dạng Bearer |
| 401 | `invalid_token` | Token không hợp lệ, hết hạn, không đạt kiểm tra claims hoặc tài khoản không tồn tại |
| 401 | `revoked_token` | Token đã bị thu hồi |
| 500 | `jwt_config_error` | Server chưa cấu hình signing key hợp lệ |

#### Password Validation

Mã nguồn hiện kiểm tra độ dài bằng `strlen()` của PHP, tức số byte.
Với mật khẩu ASCII, 8 byte tương ứng 8 ký tự.
