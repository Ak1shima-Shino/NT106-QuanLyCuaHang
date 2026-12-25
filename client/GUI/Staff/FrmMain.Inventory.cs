using Newtonsoft.Json.Linq;
using RetailClient.Services;
using System;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal sealed partial class FrmMain
    {
        private RetailList _stock;
        private void ChangeStock(string mode)
        {
            var product = _stock.Selected;
            if (product == null)
                return;
            bool import = mode == "import";
            using (var qty = new NumericUpDown
            {
                Minimum = import ? 1 : 0, Maximum = 1000000000, Width = 150,
                Value = import ? 1 : Math.Min(1000000000, Math.Max(0, (int?)product["stock"] ?? 0))
            })
            using (var reason = RetailControls.TextField())
            {
                if (!RetailControls.Ask(this, (import ? "Nhập kho • " : "Điều chỉnh tồn • ") + (string)product["name"],
                    (import ? "Số lượng nhập" : "Tồn mới", qty), ("Lý do", reason)))
                    return;
                var body = new { mode, quantity = (int)qty.Value, reason = reason.Text };
                Run(async () =>
                {
                    await RetailApi.Post("admin/stock/" + (int)product["id"], body);
                    await LoadProducts(_stock);
                });
            }
        }

        private void ShowStockHistory()
        {
            var product = _stock.Selected;
            if (product == null)
                return;
            Run(async () =>
            {
                var id = (int)product["id"];
                using (var dialog = new Form { Text = "Lịch sử kho • " + (string)product["name"],
                    Width = 820, Height = 430, StartPosition = FormStartPosition.CenterParent })
                {
                    var history = new RetailList("Lịch sử", "Thời gian (UTC)", "Thay đổi", "Tồn mới", "Đơn", "Người thực hiện", "Lý do");
                    var tabs = new TabControl { Dock = DockStyle.Fill };
                    tabs.TabPages.Add(history.Tab);
                    dialog.Controls.Add(tabs);
                    async Task LoadHistory()
                    {
                        var result = await RetailApi.Get("admin/stock/" + id + "?page=" + history.Page);
                        if (dialog.IsDisposed) return;
                        history.SetRows(Rows(result["moves"]), item => new object[]
                        {
                            (string)item["created_at"], (int)item["change_qty"], (int)item["stock_after"],
                            (int)item["order_id"], (int)item["actor_id"], (string)item["reason"]
                        });
                        history.SetPageCount(history.Page + ((bool)result["has_more"] ? 1 : 0));
                    }
                    history.AddPager(async () =>
                    {
                        history.Footer.Enabled = false;
                        try { await LoadHistory(); }
                        catch (Exception error) { if (!dialog.IsDisposed) MessageBox.Show(dialog, error.Message); }
                        finally { if (!dialog.IsDisposed) history.Footer.Enabled = true; }
                    });
                    await LoadHistory();
                    dialog.ShowDialog(this);
                }
            });
        }
    }
}
