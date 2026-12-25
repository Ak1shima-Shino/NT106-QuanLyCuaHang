using RetailBalancer;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Dashboard;

public sealed partial class MainForm
{
    private Color Background => _light ? Color.FromArgb(239, 244, 248) : Color.FromArgb(10, 17, 30);
    private Color Card => _light ? Color.White : Color.FromArgb(21, 32, 51);
    private Color ButtonColor => _light ? Color.FromArgb(225, 235, 241) : Color.FromArgb(36, 51, 73);
    private Color Ink => _light ? Color.FromArgb(19, 40, 58) : Color.FromArgb(238, 246, 255);
    private Color Muted => _light ? Color.FromArgb(75, 97, 116) : Color.FromArgb(160, 181, 204);
    private Color Accent => _light ? Color.FromArgb(0, 114, 96) : Color.FromArgb(70, 227, 194);
    private Color Red => _light ? Color.Firebrick : Color.FromArgb(255, 133, 130);
    private Color Amber => _light ? Color.SaddleBrown : Color.FromArgb(255, 196, 99);
    private Color Series(int i) => (i % 3) switch
    {
        0 => Accent,
        1 => _light ? Color.RoyalBlue : Color.FromArgb(104, 173, 255),
        _ => _light ? Color.SlateBlue : Color.FromArgb(184, 151, 255)
    };

    private int Split => _width * 62 / 100;
    private Rectangle NodeBox(int i)
    {
        int cols = Math.Min(_nodes.Length, 3);
        int width = (_width - 52 + 14) / cols;
        return new Rectangle(26 + i % 3 * width, 427 + i / 3 * 145, width - 14, 135);
    }

    private static GraphicsPath Rounded(Rectangle r, int radius)
    {
        int d = Math.Max(1, Math.Min(Math.Min(r.Width, r.Height), 2 * radius));
        var path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void Box(Graphics g, Rectangle r, Color color, int radius = 15)
    {
        using var path = Rounded(r, radius);
        using var fill = new SolidBrush(color);
        g.FillPath(fill, path);
    }

    private static void Label(Graphics g, string text, int x, int y, int width, int size, Color color,
        bool bold = false, StringAlignment alignment = StringAlignment.Near, string? family = null)
    {
        using var font = new Font(family ?? (bold ? "Segoe UI Semibold" : "Segoe UI"), size, GraphicsUnit.Pixel);
        using var fill = new SolidBrush(color);
        using var format = new StringFormat { Alignment = alignment, LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter };
        g.DrawString(text, font, fill, new RectangleF(x, y - 18, width, 36), format);
    }

    private static void Dot(Graphics g, float x, float y, int radius, Color color)
    {
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, x - radius, y - radius, 2 * radius, 2 * radius);
    }

    private static string Bytes(long bytes)
    {
        string[] units = ["B", "KiB", "MiB", "GiB", "TiB"];
        double n = bytes;
        int i = 0;
        while (n >= 1024 && i < units.Length - 1) { n /= 1024; i++; }
        return $"{n:0.#} {units[i]}";
    }

    private void Draw(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.ScaleTransform(_scale, _scale);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        int active = _nodes.Sum(s => s.Active);
        int online = _nodes.Count(s => s.Healthy);
        Box(g, new Rectangle(26, 16, 42, 42), Accent, 12);
        Label(g, "\uE968", 26, 37, 42, 22, Background, false, StringAlignment.Center, "Segoe MDL2 Assets");
        Label(g, _demo == null ? "TCP Load Balancer" : "Mô phỏng TCP", 80, 26, 265, 22, Ink, true);
        var endpoint = _proxy.ListeningEndpoint;
        Dot(g, 87, 51, 4, endpoint == null ? Amber : Accent);
        Label(g, endpoint == null ? "Đang khởi động" : $"{endpoint}    /    {_clock.Elapsed:hh\\:mm\\:ss}",
            97, 51, 345, 13, Muted, false, StringAlignment.Near, "Consolas");
        if (_demo != null) Label(g, "Cụm thử nghiệm", 335, 35, 145, 14, Amber, true);
        else Label(g, $"Từ chối   {_proxy.Rejected}", _width - 435, 37, 170, 14, _proxy.Rejected > 0 ? Amber : Muted,
            true, StringAlignment.Far);

        string[] labels = ["Kết nối hiện tại", "Máy chủ online", "Dữ liệu nhận", "Dữ liệu gửi"];
        string[] values = [active.ToString(), $"{online} / {_nodes.Length}", Bytes(_proxy.Received), Bytes(_proxy.Sent)];
        string[] icons = ["\uE774", "\uE950", "\uE896", "\uE898"];
        int width = (_width - 38) / 4;
        for (int i = 0; i < 4; i++)
        {
            int left = 26 + i * width;
            Color color = i == 1 ? (online < _nodes.Length ? Amber : Accent) : Series(i == 0 ? 1 : i == 2 ? 2 : 0);
            Box(g, new Rectangle(left, 77, width - 14, 86), Card);
            Box(g, new Rectangle(left + 16, 100, 40, 40), Color.FromArgb(31, color), 12);
            Label(g, icons[i], left + 16, 120, 40, 19, color, false, StringAlignment.Center, "Segoe MDL2 Assets");
            Label(g, labels[i], left + 69, 103, width - 88, 14, Muted);
            Label(g, values[i], left + 68, 133, width - 88, 25, Ink, true);
        }

        Chart(g);
        Distribution(g, active);
        Label(g, "Cụm máy chủ", 26, 396, 255, 19, Ink, true);
        if (_clock.Elapsed.TotalSeconds < _noteUntil)
        {
            Box(g, new Rectangle(193, 380, 242, 32), ButtonColor, 14);
            Label(g, _healthNote, 193, 396, 242, 14, Ink, true, StringAlignment.Center);
        }
        Label(g, "Thuật toán", _width - 422, 396, 96, 14, Muted);
        for (int i = 0; i < _nodes.Length; i++) DrawNode(g, i);
        Box(g, new Rectangle(26, _logY, _width - 52, _height - _logY - 19), Card);
        Label(g, "Nhật ký hoạt động", 44, _logY + 25, 207, 17, Ink, true);
        if (_paused) Label(g, "Đang tạm giữ", 250, _logY + 25, 155, 13, Amber);
        if (_log.Items.Count == 0)
            Label(g, "Chưa có sự kiện", 249, _logY + 25, 160, 13, Muted);
    }

    private void DrawNode(Graphics g, int index)
    {
        var n = _nodes[index];
        var box = NodeBox(index);
        int x = box.Left + 16, y = box.Top, w = box.Width;
        Box(g, box, Card);
        var color = Series(index);
        Box(g, new Rectangle(x, y + 16, 5, 34), color, 2);
        Label(g, $"Máy chủ {index + 1:00}", x + 14, y + 22, w - 151, 16, Ink, true);
        Label(g, n.Server.Endpoint.ToString(), x + 14, y + 44, w - 145, 13, Muted, false, StringAlignment.Near, "Consolas");
        var pct = 100.0 * n.Active / n.Server.MaxConnections;
        string status = !n.Healthy ? "Offline" : !n.Enabled ? "Tạm dừng" : pct >= 100 ? "Đầy" : "Online";
        var ink = !n.Healthy || pct >= 100 ? Red : !n.Enabled ? Amber : Accent;
        Box(g, new Rectangle(box.Right - 116, y + 17, 100, 26), Color.FromArgb(27, ink), 13);
        Dot(g, box.Right - 103, y + 30, 3, ink);
        Label(g, status, box.Right - 96, y + 30, 79, 13, ink, true);
        Label(g, $"{n.Active} / {n.Server.MaxConnections} kết nối", x, y + 68, w - 103, 14, Ink, true);
        Label(g, $"{pct:0.#}%", box.Right - 93, y + 68, 77, 14, color, true, StringAlignment.Far);
        Box(g, new Rectangle(x, y + 82, w - 32, 6), ButtonColor, 3);
        if (_barFill[index] > 0) Box(g, new Rectangle(x, y + 82, Math.Max(2, (int)((w - 32) * _barFill[index] / 100)), 6),
            pct >= 100 ? Red : pct >= 80 ? Color.DarkOrange : pct >= 60 ? Amber : color, 3);
        string latency = n.LatencyMs is double ms ? $"{ms:0.0} ms" : "—";
        Label(g, $"{latency}    ·    {n.Total} lượt", x, y + 109, w - 138, 13, Muted);
    }

    private void Distribution(Graphics g, int active)
    {
        int x = Split + 14, w = _width - 26 - x;
        Box(g, new Rectangle(x, 177, w, 187), Card);
        Label(g, "Phân bổ tải", x + 17, 206, w - 30, 17, Ink, true);
        var circle = new Rectangle(x + 37, 238, 101, 101);
        using (var track = new Pen(ButtonColor, 16)) g.DrawEllipse(track, circle);
        Label(g, active.ToString(), circle.Left, 281, circle.Width, 21, Ink, true, StringAlignment.Center);
        Label(g, "kết nối", circle.Left, 305, circle.Width, 12, Muted, false, StringAlignment.Center);
        float angle = -90;
        int entries = Math.Min(4, _nodes.Length);
        for (int i = 0; i < entries; i++)
        {
            bool group = i == 3 && _nodes.Length > 4;
            int count = group ? _nodes.Skip(3).Sum(n => n.Active) : _nodes[i].Active;
            var color = i == 3 ? Amber : Series(i);
            float sweep = count * 360f / Math.Max(1, active);
            using var pen = new Pen(color, 16);
            if (sweep > 0) g.DrawArc(pen, circle, angle, sweep == 360 ? sweep : Math.Max(.1f, sweep - 2));
            angle += sweep;
            int y = 289 + 30 * i - 15 * (entries - 1);
            Dot(g, x + 171, y, 4, color);
            Label(g, group ? "Còn lại" : $"Máy chủ {i + 1:00}", x + 182, y, w - 238, 14, Muted);
            Label(g, count.ToString(), x + w - 72, y, 50, 15, Ink, true, StringAlignment.Far);
        }
    }

    private int _cursor = -1;
    private Rectangle Plot => new(84, 240, Split - 84 - 29, 91);
    private void HoverChart(object? sender, MouseEventArgs e)
    {
        _cursor = Plot.Contains((int)(e.X / _scale), (int)(e.Y / _scale)) ? (int)(e.X / _scale) : -1;
        _surface.Invalidate();
    }

    private void Chart(Graphics g)
    {
        Box(g, new Rectangle(26, 177, Split - 26, 187), Card);
        Label(g, "Kết nối theo thời gian", 44, 206, Split - 186, 17, Ink, true);
        var plot = Plot;
        double now = _samples.LastOrDefault().Time;
        var values = _samples.Where(p => now - p.Time <= _range).ToArray();
        var peak = Math.Max(10, (int)Math.Ceiling(values.Select(v => v.Count).DefaultIfEmpty().Max() / 10.0) * 10);
        using var grid = new Pen(ButtonColor) { DashStyle = DashStyle.Dash };
        for (int i = 0; i <= 2; i++)
        {
            int y = plot.Bottom - plot.Height * i / 2;
            g.DrawLine(grid, plot.Left, y, plot.Right, y);
            Label(g, (peak * i / 2).ToString(), 30, y, 46, 12, Muted, false, StringAlignment.Far);
        }
        for (int i = 0; i <= 5; i++)
        {
            string tick = i == 5 ? "Hiện tại" : "−" + (_range * (5 - i) / 5) + "s";
            Label(g, tick, plot.Left + i * plot.Width / 5 - 33, 347, 66, 12, Muted, false, StringAlignment.Center);
        }
        if (values.Length < 1) return;
        var points = values.Select(v => new PointF(plot.Right - (float)(now - v.Time) / _range * plot.Width,
            plot.Bottom - plot.Height * v.Count / (float)peak)).ToArray();
        if (points.Length > 1)
        {
            using var fill = new LinearGradientBrush(plot, Color.FromArgb(90, Accent), Color.FromArgb(4, Accent), 90f);
            using var pen = new Pen(Accent, 2.4f) { LineJoin = LineJoin.Round };
            g.FillPolygon(fill, [.. points, new PointF(plot.Right, plot.Bottom), new PointF(points[0].X, plot.Bottom)]);
            g.DrawLines(pen, points);
        }
        Dot(g, points[^1].X, points[^1].Y, 9, Color.FromArgb(45, Accent));
        Dot(g, points[^1].X, points[^1].Y, 4, Accent);
        if (_cursor < points[0].X) return;
        int k = Enumerable.Range(0, points.Length).MinBy(i => Math.Abs(points[i].X - _cursor));
        int at = Math.Clamp(_cursor - 68, plot.Left, plot.Right - 140);
        Dot(g, points[k].X, points[k].Y, 4, Accent);
        Box(g, new Rectangle(at, 225, 140, 28), ButtonColor, 8);
        Label(g, $"{now - values[k].Time:0}s trước  ·  {values[k].Count}", at, 239, 140, 13, Ink, true, StringAlignment.Center);
    }
}
