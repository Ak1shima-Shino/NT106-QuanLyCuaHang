# TCP Load Balancer cho NT106

WinForms kết nối tới `127.0.0.1:9001`. Proxy C# chuyển tiếp dữ liệu hai chiều tới một trong ba tiến trình Socket Server tại `9101`, `9102`, `9103`. Mỗi phiên TCP dùng một server cho đến khi đóng. Client vẫn gọi REST API trực tiếp.

## Chạy trên Windows

Dùng .NET 10 SDK và PowerShell tại thư mục gốc repository. Nếu đang chạy một Socket Server độc lập ở cổng 9001, hãy dừng tiến trình đó trước. Để đăng nhập và theo dõi cập nhật thật, khởi động WordPress và kiểm tra `WordPressPermissionUrl` trong `socket-server/Server/appsettings.json`.

```powershell
.\load-balancer\start.ps1
```

Script build solution, tạo cấu hình tạm cho từng server, khởi động chúng rồi mở dashboard. Dashboard chạy luôn proxy. Chờ chỉ số **3 / 3** và mở RetailClient như bình thường. Đóng dashboard để dừng cụm và xóa cấu hình tạm. Không đóng cưỡng bức PowerShell vì có thể bỏ lại tiến trình con.

Hai chế độ khác có thể chạy riêng.

```powershell
# Chỉ kiểm tra khởi động, gửi health qua proxy rồi tự dừng
.\load-balancer\start.ps1 -Check

# Xem nhật ký trong terminal, dừng bằng Ctrl+C
.\load-balancer\start.ps1 -Console
```

## Demo trên dashboard

![Dashboard TCP với 190 kết nối trong chế độ mô phỏng](dashboard.png)

Chọn **Mô phỏng** để thử trên một proxy và ba máy chủ thử nghiệm ở các cổng tạm trên máy này. Bấm **+ 10**, **+ 50** hoặc **+ 100** để mở kết nối TCP thật. Dùng **− 10** hoặc **Ngắt hết** để đóng kết nối thử. Máy chủ mô phỏng chỉ phản hồi gói kiểm tra và giữ kết nối thử, không gọi WordPress hay dùng JWT. Đóng cửa sổ mô phỏng để quay lại cụm chính.

Biểu đồ lấy mẫu khoảng mỗi giây. Chọn khoảng 30 giây, 1 phút hoặc 5 phút và rê chuột trên đường biểu diễn để xem số liệu. Độ trễ trên mỗi thẻ là thời gian kết nối và nhận phản hồi health gần nhất. Chọn **Nền sáng** hoặc **Nền tối** để đổi màu. Nút **Tất cả** chuyển qua các bộ lọc nhật ký, **Tạm giữ** dừng cập nhật phần hiển thị nhật ký. Dashboard giữ 300 sự kiện gần nhất.

1. Mở ba client, đăng nhập và quan sát số kết nối trên mỗi server. **Tổng lượt** tính số lần proxy mở kết nối TCP đến server, gồm cả phiên chưa xác thực.
2. Bấm **Tạm dừng** trên một dòng. Các kết nối cũ vẫn chạy. Kết nối mới chỉ vào các server còn được phép nhận.
3. Bấm **Cho phép**, thử đóng một client rồi mở client khác. **LeastConnections** chọn server còn chỗ có ít kết nối nhất, luân phiên khi bằng nhau. **RoundRobin** luân phiên giữa các server còn chỗ. Đổi thuật toán chỉ ảnh hưởng kết nối mới và không ghi đè cấu hình.
4. Khi tất cả server đầy, offline hoặc tạm dừng, proxy đóng kết nối mới và tăng bộ đếm **Đã từ chối**. Dùng bài kiểm thử tự động bên dưới để mô phỏng server bị tắt đột ngột.

## Cấu hình và giới hạn

- Sửa `Proxy/appsettings.json` để đổi cổng, giới hạn kết nối hoặc thuật toán mặc định. Script local chỉ dùng `127.0.0.1`. Mỗi server nhận tối đa 100 phiên qua proxy theo mặc định. Script cấp thêm một chỗ cho gói kiểm tra trên mỗi server.
- `HealthIntervalMs` mặc định 3000 ms. `ConnectTimeoutMs` mặc định 1000 ms cho mỗi lần kết nối hoặc kiểm tra. Proxy gửi một dòng JSON `{"type":"health"}` và kiểm tra phản hồi. **Online** chỉ xác nhận Socket Server phản hồi, không phản ánh tình trạng WordPress.
- Khi kết nối đến server thất bại trước lúc chuyển tiếp dữ liệu, proxy thử server khác. Nếu phiên đang chạy bị ngắt, WinForms chờ 3 giây sau khi phát hiện lỗi rồi kết nối lại và tải lại tab liên quan. Sự kiện trong khoảng gián đoạn có thể không được phát lại. Server phục hồi sẽ nhận phiên mới sau khi kiểm tra thành công.
- Khi chạy các máy độc lập, truyền đường dẫn cấu hình riêng cho từng tiến trình bằng `dotnet run --project socket-server/Server -- <file-server.json>` rồi chạy `dotnet run --project load-balancer/Proxy -- <file-proxy.json>`. Dùng Socket Server có hỗ trợ gói health. Đặt giới hạn của mỗi server cao hơn giới hạn phía proxy ít nhất một kết nối.
- Cụm local dùng TCP thuần. Chưa có TLS hay proxy dự phòng. Mỗi phiên watch vẫn lấy cập nhật riêng từ WordPress khoảng 2 giây một lần.

## Kiểm thử tự động

Cần Python 3 và .NET 10. Bài kiểm thử dùng cổng tạm, ba tiến trình Socket Server thật, một proxy và WordPress giả lập. Không cần tài khoản hay database thật.

```powershell
python -B load-balancer/tests/cluster.py --clients 300
python -B socket-server/tests/integration.py
```

Tham số `--clients` nhận bội số của 3 từ 6 đến 300, mặc định 90. Bài kiểm thử giữ các phiên auth đồng thời, kiểm tra hai thuật toán khi tải lệch, giới hạn kết nối, tắt một tiến trình, thử kết nối lại khi có chỗ, khởi động lại server và kiểm tra luồng watch, changed, invalid_token. Số kết nối auth trong bài kiểm thử không đại diện cho sức tải của WordPress khi nhiều người cùng theo dõi realtime.
