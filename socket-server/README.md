# Socket Server

TCP server C# (.NET 10), xác thực JWT và quyền người dùng qua WordPress.
Không cần cài thêm NuGet package. Client WinForms .NET Framework 4.8 vẫn kết nối
được vì hai chương trình trao đổi qua TCP, không tham chiếu assembly của nhau.

## Luồng kết nối

1. Client đăng nhập qua `POST /wp-json/retail/v1/login` để lấy `access_token`.
2. Client mở TCP đến socket server và gửi message `auth` chứa token.
3. Socket server gọi `GET /wp-json/retail/v1/permission-check` với header
   `Authorization: Bearer <token>`.
4. WordPress xác thực token (chữ ký, hạn sử dụng, tài khoản, token đã thu hồi)
   và kiểm tra capability `retail_view_orders` bằng code backend hiện có.
5. Chỉ HTTP `200` với JSON có `success: true` mới được chấp nhận. Server gửi
   `auth_result` thành công và giữ TCP. Các trường hợp khác bị từ chối rồi đóng TCP.

Chính sách quyền nằm ở WordPress: role `retail_staff`, `retail_manager` được cấp
`retail_view_orders` khi kích hoạt plugin; `retail_customer` không có quyền này.
Role khác chỉ được vào nếu WordPress thực sự cấp capability tương ứng. Socket
server không tin role/user ID do client gửi và không giữ JWT secret.

## Chạy

Yêu cầu .NET 10 SDK và WordPress đang chạy với plugin Retail Core có route
`permission-check` (nếu bản plugin đang chạy khác repository, cần cập nhật plugin).

Từ thư mục gốc repository:

```powershell
dotnet run --project socket-server/Server/Server.csproj
```

Mặc định lắng nghe `127.0.0.1:9001`. Dừng bằng `Ctrl+C`, các kết nối được đóng.
Chỉnh `Server/appsettings.json` trước khi chạy. Có thể truyền file cấu hình riêng:

```powershell
dotnet run --project socket-server/Server/Server.csproj -- C:\path\appsettings.json
```

| Cấu hình | Mặc định | Ý nghĩa / giá trị hợp lệ |
|---|---|---|
| `ListenAddress` | `127.0.0.1` | Địa chỉ IPv4/IPv6; dùng `0.0.0.0` nếu cần nhận client LAN |
| `Port` | `9001` | Cổng TCP, 1–65535 |
| `WordPressPermissionUrl` | `http://retail-management.test/wp-json/retail/v1/permission-check` | URL HTTP/HTTPS của API kiểm tra token và quyền; không tự theo redirect |
| `AuthenticationTimeoutSeconds` | `10` | Tổng thời gian nhận auth, chờ WordPress và trả kết quả, 1–300 giây |
| `BackendTimeoutSeconds` | `5` | Timeout một lần gọi WordPress, 1–300 giây |
| `IdleTimeoutSeconds` | `300` | Thời gian chờ một message tiếp theo sau xác thực, 1–86400 giây |
| `MaxMessageBytes` | `8192` | Giới hạn byte mỗi message, không tính LF; 256–65536 |
| `MaxConnections` | `100` | Tổng kết nối đang xác thực và đã xác thực, 1–10000; vượt giới hạn sẽ đóng ngay |

Địa chỉ WordPress được phân giải trên **máy chạy socket server**. Client chỉ cần
biết IP và cổng TCP của socket server. Cấu hình mặc định dùng TCP/HTTP thuần cho
môi trường local; khi truyền token qua mạng thực tế, cần TLS cho đường truyền
client–socket server và HTTPS đến WordPress.

### Lỗi không thể mở cổng trên Windows

Nếu gặp `AccessDenied` / mã `10013` / `An attempt was made to access a socket in
a way forbidden by its access permissions`, kiểm tra cổng Windows dành riêng:

```powershell
netsh interface ipv4 show excludedportrange protocol=tcp
Get-NetTCPConnection -LocalPort 9001 -ErrorAction SilentlyContinue
```

Máy hiện tại có cổng `9000` nằm trong danh sách dành riêng và PID 4 (System)
đang lắng nghe; do đó cấu hình mặc định dùng `9001`, đã kiểm tra mở được. Nếu
cổng cấu hình bị dành riêng hoặc đang được sử dụng (`AddressAlreadyInUse`), chọn
cổng khác trong `Server/appsettings.json` và đổi cổng kết nối ở client cho khớp.

### Theo dõi cập nhật trong WinForms

WinForms mở một kết nối TCP và gửi `{"type":"watch","token":"<access_token>"}` làm message đầu. C# Server gọi `/socket-events` cạnh route `/permission-check` mỗi 2 giây với JWT của kết nối. WordPress kiểm tra phiên và lọc sự kiện theo vai trò và chủ đơn. Socket gửi `changed` khi có cập nhật và `pong` khi chưa có thay đổi. WinForms tải lại màn hình liên quan, tự kết nối lại sau lỗi và tải dữ liệu hiện tại khi kết nối lại. Luồng `auth`, `ping` và `disconnect` bên dưới vẫn dùng để kiểm tra kết nối cho tài khoản nội bộ.


## Giao thức TCP

Dùng UTF-8 không BOM, mỗi message là một JSON object trên một dòng, kết thúc bằng
LF (`\n`); nhận cả CRLF (`\r\n`). Tên trường và `type` phân biệt hoa/thường. TCP có
thể chia/gộp dữ liệu giữa các lần đọc, server đã xử lý việc này. Không gửi JSON có
định dạng nhiều dòng. Token không kèm tiền tố `Bearer`.

Khi chạy [TCP Load Balancer](../load-balancer/README.md), gói kiểm tra riêng `{"type":"health"}` nhận phản hồi `type: health`, `success: true` rồi server đóng kết nối. Gói này không tạo phiên, không trả dữ liệu cửa hàng và không gọi WordPress.

Message đầu tiên cho luồng kiểm tra quyền nhân viên:

```json
{"type":"auth","token":"<access_token>"}
```

Thành công, giữ kết nối:

```json
{"type":"auth_result","success":true,"code":"authenticated","message":"Xac thuc thanh cong."}
```

Không có quyền, trả kết quả rồi đóng kết nối:

```json
{"type":"auth_result","success":false,"code":"forbidden","message":"Tai khoan khong co quyen ket noi socket."}
```

| `code` | Khi xảy ra |
|---|---|
| `auth_required` | Message đầu tiên khác `auth` |
| `missing_token` | Thiếu/rỗng token hoặc token chứa khoảng trắng/ký tự không hợp lệ |
| `invalid_token` | WordPress trả 401: token sai, hết hạn hoặc đã thu hồi |
| `forbidden` | WordPress trả 403: không có quyền |
| `backend_unavailable` | WordPress lỗi, timeout, redirect, phản hồi sai/thiếu `success: true` hoặc quá 16 KiB |
| `auth_timeout` | Quá tổng thời gian xác thực |
| `invalid_message` | JSON/UTF-8 không hợp lệ, sai kiểu trường, message quá dài hoặc EOF giữa message |
| `idle_timeout` | Quá thời gian chờ một message sau xác thực |
| `unsupported_message` | `type` chưa được hỗ trợ sau xác thực; vẫn giữ kết nối |

Trước xác thực, lỗi có `type: auth_result`; sau xác thực dùng `type: error`.
Các lỗi đều đóng kết nối, ngoại trừ `unsupported_message`. Khi client đã ngắt
kết nối, server có thể không gửi được thông báo lỗi.

Sau xác thực có hai message để kiểm tra kết nối:

```json
{"type":"ping"}
```

Trả `{"type":"pong","success":true,"code":"ok","message":"Pong."}`.
Gửi ping định kỳ ngắn hơn `IdleTimeoutSeconds` để giữ kết nối.

```json
{"type":"disconnect"}
```

Trả `{"type":"disconnected","success":true,"code":"ok","message":"Da dong ket noi."}` rồi đóng TCP.

Luồng kiểm tra kết nối dùng message auth xác thực khi kết nối. Luồng watch xác thực lại khi đọc sự kiện.

## Ví dụ client C# WinForms (.NET Framework 4.8)

Dùng Newtonsoft.Json đã có trong project client. Đặt trong hàm `async`; lấy
`accessToken` từ `SessionManager.AccessToken` sau khi đăng nhập. Mẫu sau mở kết
nối, xác thực và thử ping; giữ các đối tượng TCP/reader/writer ở service nếu cần
duy trì kết nối trong ứng dụng.

```csharp
using (var tcp = new System.Net.Sockets.TcpClient())
{
    await tcp.ConnectAsync("127.0.0.1", 9001);
    using (var stream = tcp.GetStream())
    using (var reader = new System.IO.StreamReader(
        stream, new System.Text.UTF8Encoding(false)))
    using (var writer = new System.IO.StreamWriter(
        stream, new System.Text.UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" })
    {
        await writer.WriteLineAsync(Newtonsoft.Json.JsonConvert.SerializeObject(
            new { type = "auth", token = accessToken }));

        var line = await reader.ReadLineAsync();
        if (line == null)
            throw new System.Exception("Socket server đã đóng kết nối.");

        var result = Newtonsoft.Json.Linq.JObject.Parse(line);
        if (result.Value<bool?>("success") != true)
            throw new System.Exception((string)result["message"]);

        await writer.WriteLineAsync("{\"type\":\"ping\"}");
        var pong = await reader.ReadLineAsync();
    }
}
```

## Kiểm tra

```powershell
dotnet build socket-server/Server/Server.csproj -c Release
python socket-server/tests/integration.py --no-build
```

Hoặc chạy riêng `python socket-server/tests/integration.py` để tự build trước.
Bộ kiểm tra dùng WordPress giả lập và cổng local tạm, không cần tài khoản thật,
không thay đổi dữ liệu WordPress. Bao gồm thành công, 401/403, lỗi backend,
timeout, redirect, giới hạn message, UTF-8/JSON sai, TCP chia/gộp message, nhiều
client đồng thời, và kiểm tra log không chứa token.
