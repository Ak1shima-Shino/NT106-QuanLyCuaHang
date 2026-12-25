using Newtonsoft.Json.Linq;
using RetailClient.Services;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal sealed partial class FrmMain
    {
        private TabPage _dashboardTab;
        private RetailList _dashboard;
        private DateTimePicker _from, _to;
        private Canvas _summary;
        private JObject _report;
        private DateTime _startDay, _endDay;
        private ComboBox _currency;

        private void BuildDashboard()
        {
            _dashboard = new RetailList("Tổng quan", "Mã", "Sản phẩm sắp hết hàng", "Tồn kho");
            _dashboardTab = _dashboard.Tab;
            var today = DateTime.UtcNow.AddHours(7).Date;
            DateTimePicker Picker(DateTime value) => new DateTimePicker { Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy", Width = 138, Value = value, Margin = new Padding(7, 7, 15, 3) };
            _from = Picker(new DateTime(today.Year, today.Month, 1));
            _to = Picker(today);
            _dashboard.Actions.Controls.AddRange(new Control[] {
                Ui.Label("Từ ngày", Ui.Strong, Ui.Muted), _from, Ui.Label("Đến ngày", Ui.Strong, Ui.Muted), _to });
            RetailControls.Button(_dashboard.Actions, "Xem thống kê", RefreshTab);
            _currency = RetailControls.Choices();
            _currency.Width = 90;
            _currency.Visible = false;
            _currency.AccessibleName = "Tiền tệ";
            _dashboard.Actions.Controls.Add(_currency);
            _summary = new Canvas { Dock = DockStyle.Fill, Margin = new Padding(3, 0, 3, 14), AccessibleName = "Thống kê đơn hàng" };
            _summary.Paint += DrawSummary;
            _currency.SelectedIndexChanged += (s, e) => _summary.Invalidate();
            var layout = _dashboard.Layout;
            layout.RowCount = 4;
            layout.SetRow(_dashboard.Footer, 3);
            layout.SetRow(_dashboard.Grid, 2);
            layout.RowStyles.Insert(1, new RowStyle(SizeType.Percent, 62));
            layout.RowStyles[2].Height = 38;
            layout.Controls.Add(_summary, 0, 1);
            _dashboardTab.AutoScroll = true;
            layout.Dock = DockStyle.Top;
            void Fit(object sender, EventArgs args)
            {
                layout.Height = Math.Max(layout.LogicalToDeviceUnits(545), _dashboardTab.ClientSize.Height - _dashboardTab.Padding.Vertical);
            }
            _dashboardTab.Resize += Fit;
            _dashboardTab.HandleCreated += Fit;
            AddTab(_dashboardTab, LoadDashboard);
        }

        private async Task LoadDashboard()
        {
            var start = _from.Value.Date;
            var end = _to.Value.Date;
            var result = await RetailApi.Get("admin/dashboard?from=" + start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) +
                "&to=" + end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            if (IsDisposed) return;
            _report = result;
            _startDay = start;
            _endDay = end;
            var previous = _currency.Text;
            _currency.Items.Clear();
            foreach (var row in Rows(result["revenue"])) _currency.Items.Add((string)row["currency"]);
            _currency.Visible = _currency.Items.Count > 1;
            if (_currency.Items.Count > 0) _currency.SelectedIndex = Math.Max(0, _currency.Items.IndexOf(previous));
            _summary.Invalidate();
            _dashboard.SetRows(Rows(result["low_stock"]), row => new object[]
            {
                (int)row["id"], (string)row["name"], (int)row["stock"]
            });
        }

        private void DrawSummary(object sender, PaintEventArgs args)
        {
            if (_report == null || _summary.Width < 300 || _summary.Height < 100) return;
            var g = args.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int D(int n) => _summary.LogicalToDeviceUnits(n);
            int w = _summary.Width, h = _summary.Height, gap = D(14), top = D(90);
            string unit = _currency.Text;
            var money = Rows(_report["revenue"]).FirstOrDefault(x => (string)x["currency"] == unit);
            var total = (int)_report["order_count"];
            var order = new[] { "pending", "on-hold", "processing", "completed", "cancelled" };
            var counts = ((JObject)_report["counts"]).Properties().OrderBy(p => Array.IndexOf(order, p.Name)).ToArray();
            void Card(Rectangle r, Color color)
            {
                using (var p = Ui.Shape(r, D(15)))
                using (var b = new SolidBrush(color)) g.FillPath(b, p);
            }
            string[] titles = { "Doanh thu đơn hoàn thành", "Đơn tạo trong kỳ", "Đơn đã hoàn thành", "Sản phẩm tồn ≤ 5" };
            string[] values = { (money == null ? "0" : Amount(money["total"])) + " " + unit, total.ToString(),
                (string)_report["counts"]["completed"] ?? "0", Rows(_report["low_stock"]).Count().ToString() };
            var colors = new[] { Color.White, Ui.Ink, Ui.Teal, Ui.Rust };
            for (int i = 0; i < 4; i++)
            {
                int x = i == 0 ? 0 : (w + gap) * i * 22 / 100 + (w + gap) * 12 / 100;
                int width = (w + gap) * (i == 0 ? 34 : 22) / 100 - gap;
                Card(new Rectangle(x, 0, width, top), i == 0 ? Ui.Navy : Color.White);
                var label = new Rectangle(x + D(15), D(9), width - D(21), D(25));
                Ui.DrawText(g, label, titles[i], Ui.Small, i == 0 ? Color.LightCyan : Ui.Muted);
                var font = TextRenderer.MeasureText(values[i], Ui.Title).Width <= label.Width ? Ui.Title : Ui.Heading;
                Ui.DrawText(g, new Rectangle(label.X, D(34), label.Width, D(42)), values[i], font, colors[i]);
            }
            int y = top + gap, split = w * 55 / 100, right = split + gap;
            Card(new Rectangle(0, y, split, h - y), Color.White);
            Card(new Rectangle(right, y, w - right, h - y), Color.White);
            Ui.DrawText(g, new Rectangle(D(16), y + D(8), split - D(24), D(30)), "Doanh thu theo ngày" + (unit.Length > 0 ? "  ·  " + unit : ""), Ui.Strong, Ui.Ink);
            Ui.DrawText(g, new Rectangle(right + D(16), y + D(8), w - right - D(20), D(30)), "Trạng thái đơn hàng", Ui.Strong, Ui.Ink);
            var box = new Rectangle(D(20), y + D(61), split - D(40), h - y - D(96));
            if (box.Height < 8) return;
            var daily = Rows(_report["daily_revenue"]).Where(r => (string)r["currency"] == unit).ToArray();
            if (daily.Length == 0)
                Ui.DrawText(g, box, money == null ? "Chưa có doanh thu trong kỳ" : "Chưa có dữ liệu theo ngày",
                    Ui.Body, Ui.Muted, TextFormatFlags.HorizontalCenter);
            else
            {
                var series = new decimal[(_endDay - _startDay).Days + 1];
                foreach (var row in daily)
                {
                    var day = DateTime.ParseExact((string)row["date"], "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    int index = (day - _startDay).Days;
                    if (index >= 0 && index < series.Length) series[index] = RetailApi.Money(row["total"]);
                }
                var peak = Math.Max(1, series.Max());
                int peakIndex = Array.IndexOf(series, series.Max());
                var peakText = series.Max().ToString("#,0.##") + "   ·   " + _startDay.AddDays(peakIndex).ToString("dd/MM");
                Ui.DrawText(g, new Rectangle(box.X, box.Y - D(26), box.Width, D(23)), peakText, Ui.Small, Ui.Teal, TextFormatFlags.Right);
                using (var pen = new Pen(Ui.Line))
                for (int i = 0; i <= 3; i++) g.DrawLine(pen, box.Left, box.Y + box.Height * i / 3, box.Right, box.Y + box.Height * i / 3);
                var points = series.Select((v, i) => new PointF(box.X + box.Width * (i + .5f) / series.Length,
                    box.Bottom - box.Height * (float)(v / peak))).ToArray();
                if (points.Length > 1)
                {
                    var polygon = points.Concat(new[] { new PointF(points.Last().X, box.Bottom), new PointF(points[0].X, box.Bottom) }).ToArray();
                    using (var gradient = new LinearGradientBrush(box, Color.FromArgb(105, Ui.Teal), Color.FromArgb(2, Ui.Teal), 90f))
                        g.FillPolygon(gradient, polygon);
                    using (var pen = new Pen(Ui.Teal, D(2)) { LineJoin = LineJoin.Round }) g.DrawLines(pen, points);
                }
                using (var fill = new SolidBrush(Ui.Teal))
                    g.FillEllipse(fill, points[peakIndex].X - D(4), points[peakIndex].Y - D(4), D(8), D(8));
                var dates = new Rectangle(box.X, box.Bottom, box.Width, D(28));
                Ui.DrawText(g, dates, _startDay.ToString("dd/MM"), Ui.Small, Ui.Muted);
                Ui.DrawText(g, dates, _endDay.ToString("dd/MM"), Ui.Small, Ui.Muted, TextFormatFlags.Right);
            }
            var palette = new[] { Color.Goldenrod, Color.SteelBlue, Color.MediumSlateBlue, Ui.Teal, Color.IndianRed };
            int diameter = Math.Min((w - right) * 34 / 100, h - y - D(76));
            int middle = (y + h + D(32)) / 2;
            var circle = new Rectangle(right + D(24), middle - diameter / 2, diameter, diameter);
            if (diameter <= 5) return;
            float angle = -90;
            int line = Math.Min(D(29), (h - y - D(42)) / Math.Max(1, counts.Length));
            using (var pen = new Pen(Ui.Line, D(14))) g.DrawEllipse(pen, circle);
            Ui.DrawText(g, circle, total.ToString(), Ui.Heading, Ui.Ink, TextFormatFlags.HorizontalCenter);
            for (int i = 0; i < counts.Length; i++)
            {
                int value = (int)counts[i].Value;
                float sweep = value * 360f / Math.Max(1, total);
                int x = circle.Right + D(24), cy = middle + line * i - line * (counts.Length - 1) / 2;
                using (var pen = new Pen(palette[i % palette.Length], D(14)))
                {
                    if (sweep > 0) g.DrawArc(pen, circle, angle, sweep);
                    g.FillEllipse(pen.Brush, x, cy - D(4), D(8), D(8));
                }
                angle += sweep;
                var rect = new Rectangle(x + D(14), cy - line / 2, w - x - D(27), line);
                Ui.DrawText(g, rect, value.ToString(), Ui.Strong, Ui.Ink, TextFormatFlags.Right);
                rect.Width -= D(36);
                Ui.DrawText(g, rect, StatusName(counts[i].Name), Ui.Small, Ui.Muted);
            }
        }
    }
}
