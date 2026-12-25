using Newtonsoft.Json.Linq;
using RetailClient.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal sealed partial class FrmMain
    {
        private RetailList _orders;
        private ComboBox _orderStatuses;
        private TextBox _customerFilter;
        private void BuildOrderTab()
        {
            _orders = new RetailList(_staff ? "Quản lý đơn" : "Đơn của tôi",
                "Mã đơn", "Người nhận", "Trạng thái", "Tổng COD", "Ngày đặt");
            if (!_staff)
            {
                _orders.Tab.BackColor = StoreBackground;
                _orders.Tab.Padding = new Padding(22, 18, 22, 18);
                _orders.Actions.Controls.Add(Ui.Label("Đơn của tôi    ", Ui.Heading, StoreGreen));
            }
            _orderStatuses = RetailControls.Choices();
            _orderStatuses.Items.Add(new Choice("", "Mọi trạng thái"));
            foreach (var status in new[] { "pending", "on-hold", "processing", "completed", "cancelled" })
                _orderStatuses.Items.Add(new Choice(status, StatusName(status)));
            _orderStatuses.SelectedIndex = 0;
            _orderStatuses.SelectionChangeCommitted += (sender, e) => { _orders.Page = 1; RefreshTab(); };
            _orders.Actions.Controls.Add(_orderStatuses);
            if (_staff)
            {
                _customerFilter = new TextBox { Width = 70, AccessibleName = "Mã khách hàng" };
                _orders.Actions.Controls.Add(new Label { Text = "Mã KH", AutoSize = true, Padding = new Padding(0, 7, 0, 0) });
                _orders.Actions.Controls.Add(_customerFilter);
            }
            RetailControls.Button(_orders.Actions, "Lọc / làm mới", () => { _orders.Page = 1; RefreshTab(); });
            RetailControls.Button(_orders.Actions, "Chi tiết", ShowOrder);
            RetailControls.Button(_orders.Actions, _staff ? "Cập nhật đơn" : "Hủy đơn", ChangeOrder);
            _orders.Grid.CellDoubleClick += (sender, e) => { if (e.RowIndex >= 0) ShowOrder(); };
            _orders.AddPager(RefreshTab);
            AddTab(_orders.Tab, LoadOrders);
        }

        private string OrderRoute => _staff ? "admin/orders" : "orders";

        private async Task LoadOrders()
        {
            int id;
            var filter = _staff ? _customerFilter.Text.Trim() : "";
            if (filter.Length > 0 && (!int.TryParse(filter, out id) || id <= 0))
                throw new InvalidOperationException("Nhập mã khách hàng là số nguyên dương.");
            var result = await RetailApi.Get(OrderRoute + "?page=" + _orders.Page +
                "&status=" + Picked(_orderStatuses) + "&customer_id=" + RetailApi.Query(filter));
            _orders.SetRows(Rows(result["orders"]), row => new object[]
            {
                (int)row["id"], (string)row["recipient"], StatusName((string)row["status"]),
                Amount(row["total"]) + " " + (string)row["currency"], DisplayDate(row["created_at"])
            });
            _orders.SetPageCount((int)result["pagination"]["total_pages"]);
        }

        private void ShowOrder()
        {
            var row = _orders.Selected;
            if (row == null)
                return;
            Run(async () =>
            {
                var result = await RetailApi.Get(OrderRoute + "/" + (int)row["id"]);
                var order = result["order"];
                using (var dialog = new Form { Text = "Retail   /   Chi tiết đơn hàng", ClientSize = new Size(710, 540),
                    MinimumSize = new Size(680, 500), BackColor = Ui.Paper, ForeColor = Ui.Ink, Font = Ui.Body,
                    Padding = new Padding(24), StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false })
                {
                    var title = Ui.Label("Đơn hàng  #" + (int)order["id"], Ui.Title, Ui.Ink);
                    title.Dock = DockStyle.Top;
                    title.Padding = new Padding(0, 0, 0, 16);
                    var steps = new TableLayoutPanel { Dock = DockStyle.Top, Height = 49, RowCount = 1 };
                    string state = (string)order["status"];
                    var flow = new[] { "pending", "on-hold", "processing", "completed" };
                    if (!flow.Contains(state)) flow = new[] { state };
                    steps.ColumnCount = flow.Length;
                    for (int i = 0; i < flow.Length; i++)
                    {
                        bool done = i <= Array.IndexOf(flow, state);
                        steps.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / flow.Length));
                        var step = Ui.Label(StatusName(flow[i]), Ui.Strong, done ? Color.White : Ui.Muted);
                        step.Dock = DockStyle.Fill;
                        step.AutoSize = false;
                        step.TextAlign = ContentAlignment.MiddleCenter;
                        step.BackColor = state == "cancelled" ? Ui.Rust : done ? Ui.Teal : Ui.Line;
                        Ui.Round(step);
                        steps.Controls.Add(step, i, 0);
                    }
                    var delivery = new TextBox { Dock = DockStyle.Top, Height = 96, Multiline = true,
                        BorderStyle = BorderStyle.None, BackColor = Ui.Paper, ForeColor = Ui.Ink, ReadOnly = true,
                        ScrollBars = ScrollBars.Vertical, Text = Environment.NewLine + order["recipient"] + "    ·    " +
                        order["phone"] + Environment.NewLine + order["address"] +
                        (state == "cancelled" ? Environment.NewLine + "Lý do hủy đơn  ·  " + order["cancel_reason"] : "") };
                    var lines = RetailControls.Grid();
                    foreach (var column in new[] { "Sản phẩm", "Số lượng", "Thành tiền" }) lines.Columns.Add(column, column);
                    lines.Columns[0].FillWeight = 200;
                    foreach (var item in Rows(order["items"]))
                        lines.Rows.Add((string)item["name"], (int)item["quantity"], Amount(item["total"]));
                    var total = Ui.Label("Tổng COD     " + Amount(order["total"]) + " " + order["currency"], Ui.Heading, Ui.Teal);
                    total.Dock = DockStyle.Bottom;
                    total.Padding = new Padding(0, 18, 0, 0);
                    dialog.Controls.AddRange(new Control[] { lines, total, delivery, steps, title });
                    dialog.ShowDialog(this);
                }
            });
        }

        private void ChangeOrder()
        {
            var row = _orders.Selected;
            if (row == null)
                return;
            var current = (string)row["status"];
            var options = new List<string>();
            if (_staff)
            {
                if (current == "pending") options.Add("on-hold");
                if (current == "on-hold") options.Add("processing");
                if (current == "processing") options.Add("completed");
            }
            if (current == "pending" || (_staff && current == "on-hold"))
                options.Add("cancelled");
            if (options.Count == 0)
            {
                MessageBox.Show(this, "Đơn đang ở trạng thái không thể thay đổi.");
                return;
            }
            Run(async () =>
            {
                using (var choice = RetailControls.Choices())
                using (var reason = RetailControls.TextField())
                {
                    foreach (var status in options)
                        choice.Items.Add(new Choice(status, StatusName(status)));
                    choice.SelectedIndex = 0;
                    var id = (int)row["id"];
                    if (!RetailControls.Ask(this, "Cập nhật đơn #" + id,
                        ("Trạng thái mới", choice), ("Lý do (bắt buộc khi hủy)", reason)))
                        return;
                    await RetailApi.Post(OrderRoute + "/" + id + (_staff ? "/status" : "/cancel"),
                        new { status = Picked(choice), reason = reason.Text });
                    await LoadOrders();
                }
            });
        }
    }
}
