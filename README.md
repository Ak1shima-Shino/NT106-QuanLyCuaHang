# NT106-QuanLyCuaHang

Đồ án NT106 - Ứng dụng quản lý cửa hàng

Xem [danh sách REST API](#rest-api), [ảnh giao diện WinForms theo vai trò](docs/ui/README.md) và [hướng dẫn mô phỏng kết nối TCP](load-balancer/README.md).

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
│       ├── retail-core.php          # Tài khoản, phiên và tuyến công khai
│       └── includes/
│           ├── store.php            # Tuyến nghiệp vụ, phân quyền và sự kiện
│           ├── catalog.php          # Sản phẩm, danh mục và tồn kho
│           ├── orders.php           # Đơn COD, trạng thái đơn và dashboard
│           ├── people.php           # Hồ sơ, khách hàng và nhân viên
│           └── mail.php             # Gửi thư khôi phục mật khẩu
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
