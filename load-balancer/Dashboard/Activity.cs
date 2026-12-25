namespace Dashboard;

public sealed partial class MainForm
{
    private sealed record Entry(string Time, int Kind, string Title, string Detail)
    {
        public static Entry Parse(string line)
        {
            string time = line[1..9], text = line[11..];
            string[] words = text.Split(' ');
            if (text.StartsWith('#'))
            {
                return words[1] switch
                {
                    "->" => new(time, 1, "Kết nối", $"Client {words[0]}    →    {words[2]}"),
                    "closed" => new(time, 1, "Đã đóng", $"Client {words[0]} đã ngắt kết nối"),
                    _ => new(time, 3, "Từ chối", $"Không còn máy chủ nhận kết nối cho client {words[0]}")
                };
            }
            return words[^1] switch
            {
                "ONLINE" => new(time, 2, "Trực tuyến", $"Máy chủ {words[0]} đã sẵn sàng"),
                "OFFLINE" => new(time, 3, "Ngoại tuyến", $"Máy chủ {words[0]} không phản hồi"),
                "DRAINING" => new(time, 2, "Tạm dừng", $"{words[0]} ngừng nhận kết nối mới"),
                "ENABLED" => new(time, 2, "Đã bật", $"{words[0]} được phép nhận kết nối mới"),
                _ when words[0] == "Listening" => new(time, 2, "Khởi động", $"Lắng nghe tại {words[1]}    ·    {words[2]}"),
                _ when words[0] == "Algorithm" => new(time, 2, "Thuật toán", "Đã chuyển sang " + words[1]),
                _ => new(time, 2, "Hệ thống", text)
            };
        }
    }

    private void DrawEntry(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || _log.Items[e.Index] is not Entry row) return;
        var g = e.Graphics;
        var state = g.Save();
        g.TranslateTransform(e.Bounds.X, e.Bounds.Y);
        g.ScaleTransform(_scale, _scale);
        var color = row.Kind == 3 ? Red : row.Kind == 2 ? Series(1) : row.Title == "Đã đóng" ? Muted : Accent;
        using var brush = new SolidBrush(e.State.HasFlag(DrawItemState.Selected) ? ButtonColor : Card);
        g.FillRectangle(brush, 0, 0, _width, 31);
        Label(g, row.Time, 1, 15, 86, 13, Muted, false, StringAlignment.Near, "Consolas");
        Dot(g, 99, 15, 3, color);
        Label(g, row.Title, 109, 15, 114, 13, color, true);
        Label(g, row.Detail, 232, 15, _width - 340, 14, Ink);
        g.Restore(state);
    }
}
