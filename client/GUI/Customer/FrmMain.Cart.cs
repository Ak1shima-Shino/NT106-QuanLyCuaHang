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
        private TabPage _cartTab;
        private Panel _items;
        private Button _checkout;
        private Label _quantity;
        private string _unit = "";
        private readonly Dictionary<int, CartItem> _cart = new Dictionary<int, CartItem>();
        private CheckoutAttempt _pendingOrder;
        private Label _cartTotal;

        private sealed class CartItem
        {
            internal string Name;
            internal JToken Product;
            internal decimal Price;
            internal int Quantity;
        }

        private sealed class CheckoutAttempt
        {
            internal readonly string Key = Guid.NewGuid().ToString();
            internal object Body;
        }

        private void PutInCart(JToken product, int count = 1, bool openCart = false)
        {
            if (!CanEditCart())
                return;
            var id = (int)product["id"];
            _cart.TryGetValue(id, out var item);
            var qty = (item?.Quantity ?? 0) + count;
            if ((bool?)product["can_order"] != true || qty > ((int?)product["stock"] ?? 0) || qty > 1000)
            {
                MessageBox.Show(this, "Sản phẩm không đủ số lượng hoặc hiện chưa bán.");
                return;
            }
            _unit = (string)product["currency"] ?? _unit;
            _cart[id] = new CartItem { Product = product, Name = (string)product["name"], Quantity = qty,
                Price = RetailApi.Money(product["price"]) };
            UpdateCustomerNavigation();
            Notify("Đã thêm " + count + " sản phẩm vào giỏ hàng");
            if (openCart) _tabs.SelectedTab = _cartTab;
        }

        private bool CanEditCart()
        {
            if (_pendingOrder == null)
                return true;
            MessageBox.Show(this, "Kết quả đặt hàng chưa rõ. Hãy bấm Đặt COD / thử lại để kiểm tra cùng yêu cầu.");
            return false;
        }

        private void BuildCartTab()
        {
            _cartTab = new TabPage("Giỏ hàng") { BackColor = StoreBackground, Padding = new Padding(24), AutoScroll = true };
            _items = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(0, 0, 18, 0) };
            var side = new Panel { Dock = DockStyle.Right, Width = 290 };
            var summary = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, BackColor = Color.White, Padding = new Padding(18), AutoSize = true };
            Ui.Round(summary, 14);
            _quantity = Ui.Label("", Ui.Strong, StoreMuted);
            _quantity.Margin = new Padding(3, 20, 0, 6);
            _cartTotal = Ui.Label("", Ui.Title, StoreGreen);
            _cartTotal.Margin = new Padding(3, 0, 0, 12);
            _checkout = StoreButton("Đặt COD / thử lại", () => Run(Checkout), true);
            var update = StoreButton("Cập nhật giá", () => Run(UpdateCartProducts));
            var shop = StoreButton("Tiếp tục mua sắm", () => _tabs.SelectedTab = _storeTab);
            foreach (var button in new[] { _checkout, update, shop })
            {
                button.AutoSize = false;
                button.Size = new Size(248, 42);
                button.Margin = new Padding(3, 6, 3, 2);
            }
            var method = Ui.Label("Thanh toán khi nhận hàng", Ui.Small, StoreMuted);
            method.Margin = new Padding(3, 0, 0, 18);
            summary.Controls.AddRange(new Control[] { Ui.Label("Tóm tắt đơn hàng", Ui.Heading, StoreInk),
                _quantity, _cartTotal, method, _checkout, update, shop });
            side.Controls.Add(summary);
            _cartTab.Controls.AddRange(new Control[] { _items, side });
            AddTab(_cartTab, () => { ShowCart(); return Task.CompletedTask; });
        }

        private void ShowCart()
        {
            _items.SuspendLayout();
            while (_items.Controls.Count > 0) _items.Controls[0].Dispose();
            if (_cart.Count == 0)
            {
                var empty = Ui.Label("Giỏ hàng của bạn đang trống", Ui.Heading, StoreMuted);
                empty.Dock = DockStyle.Fill;
                empty.AutoSize = false;
                empty.TextAlign = ContentAlignment.MiddleCenter;
                _items.Controls.Add(empty);
            }
            foreach (var entry in _cart.Reverse())
            {
                var item = entry.Value;
                var row = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 4, RowCount = 1,
                    BackColor = Color.White, Padding = new Padding(10), Height = _items.LogicalToDeviceUnits(108) };
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, _items.LogicalToDeviceUnits(82)));
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, _items.LogicalToDeviceUnits(130)));
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, _items.LogicalToDeviceUnits(56)));
                var name = ProductLabel("", Ui.Strong, StoreInk);
                void DisplayPrice() => name.Text = item.Name + Environment.NewLine +
                    item.Price.ToString("#,0.##") + " × " + item.Quantity + "  =  " +
                    (item.Price * item.Quantity).ToString("#,0.##") + " " + _unit;
                DisplayPrice();
                name.Margin = new Padding(12, 0, 4, 0);
                var step = new FlowLayoutPanel { Anchor = AnchorStyles.None, AutoSize = true, WrapContents = false };
                var number = Ui.Label(item.Quantity.ToString(), Ui.Strong, StoreInk);
                var minus = StoreButton("−", () => Adjust(-1));
                var plus = StoreButton("+", () => Adjust(1));
                void Adjust(int delta)
                {
                    if (!CanEditCart() || item.Quantity + delta < 1 || item.Quantity + delta > 1000) return;
                    item.Quantity += delta;
                    number.Text = item.Quantity.ToString();
                    DisplayPrice();
                    UpdateTotals();
                }
                foreach (var b in new[] { minus, plus })
                {
                    b.AutoSize = false;
                    b.Padding = Padding.Empty;
                    b.Size = _items.LogicalToDeviceUnits(new Size(32, 34));
                }
                minus.AccessibleName = "Giảm số lượng";
                plus.AccessibleName = "Tăng số lượng";
                step.Controls.AddRange(new Control[] { minus, number, plus });
                var remove = StoreButton("Bỏ", () => { if (CanEditCart()) { _cart.Remove(entry.Key); ShowCart(); } });
                remove.Anchor = AnchorStyles.None;
                remove.Padding = Padding.Empty;
                remove.ForeColor = Ui.Rust;
                remove.BackColor = Color.MistyRose;
                row.Controls.Add(ProductImage(item.Product), 0, 0);
                row.Controls.Add(name, 1, 0);
                row.Controls.Add(step, 2, 0);
                row.Controls.Add(remove, 3, 0);
                Ui.Round(row, 14);
                _items.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12 });
                _items.Controls.Add(row);
            }
            _items.ResumeLayout(true);
            UpdateTotals();
        }

        private void UpdateTotals()
        {
            _quantity.Text = "Tạm tính   ·   " + _cart.Values.Sum(x => x.Quantity) + " sản phẩm";
            _cartTotal.Text = CartTotal().ToString("#,0.##") + " " + _unit;
            _checkout.Enabled = _cart.Count > 0;
            UpdateCustomerNavigation();
        }

        private decimal CartTotal()
        {
            return _cart.Values.Sum(item => item.Price * item.Quantity);
        }

        private async Task UpdateCartProducts()
        {
            if (!CanEditCart())
                return;

            var unavailable = new List<string>();
            var updated = new Dictionary<int, decimal>();
            foreach (var entry in _cart)
            {
                try
                {
                    var result = await RetailApi.Get("products/" + entry.Key);
                    var product = result["product"];
                    if ((bool?)product["can_order"] != true || (int?)product["stock"] < entry.Value.Quantity)
                        unavailable.Add(entry.Value.Name);
                    updated.Add(entry.Key, RetailApi.Money(product["price"]));
                }
                catch (RetailApiException ex) when (ex.Status == HttpStatusCode.NotFound)
                {
                    unavailable.Add(entry.Value.Name);
                }
            }
            foreach (var entry in updated)
                _cart[entry.Key].Price = entry.Value;
            ShowCart();
            if (unavailable.Count > 0)
                MessageBox.Show(this, "Kiểm tra lại số lượng hoặc bỏ sản phẩm: " + string.Join(", ", unavailable));
        }

        private async Task Checkout()
        {
            if (_cart.Count == 0)
                return;
            if (_pendingOrder == null)
            {
                var result = await RetailApi.Get("profile");
                var profile = result["profile"];
                using (var name = RetailControls.TextField((string)profile["name"]))
                using (var phone = RetailControls.TextField((string)profile["phone"]))
                using (var address = RetailControls.TextField((string)profile["address"]))
                {
                    if (!RetailControls.Ask(this, "Đặt COD • " + CartTotal().ToString("#,0.##"),
                        ("Người nhận", name), ("Điện thoại", phone), ("Địa chỉ", address)))
                        return;
                    _pendingOrder = new CheckoutAttempt
                    {
                        Body = new
                        {
                            items = _cart.Select(item => new { product_id = item.Key, quantity = item.Value.Quantity }).ToArray(),
                            recipient = new { name = name.Text.Trim(), phone = phone.Text.Trim(), address = address.Text.Trim() },
                            expected_subtotal = CartTotal()
                        }
                    };
                }
            }

            JObject response;
            try
            {
                response = await RetailApi.Post("orders", _pendingOrder.Body, _pendingOrder.Key);
            }
            catch (RetailApiException ex) when ((int)ex.Status >= 400 && (int)ex.Status < 500)
            {
                _pendingOrder = null;
                throw;
            }
            catch (Exception ex) when (!(ex is UnauthorizedAccessException))
            {
                throw new InvalidOperationException("Chưa rõ kết quả. Bấm Đặt COD / thử lại để gửi cùng mã đơn.\r\n" + ex.Message, ex);
            }

            _pendingOrder = null;
            _cart.Clear();
            ShowCart();
            Notify("Đã đặt đơn #" + (int)response["order"]["id"] + ". Xem trong Đơn của tôi.");
        }
    }
}
