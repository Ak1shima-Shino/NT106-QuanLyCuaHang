using Newtonsoft.Json.Linq;
using RetailClient.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal sealed partial class FrmRetail
    {
        private RetailList _store;
        private RetailList _cartPage;
        private RetailList _orders;
        private ComboBox _storeCategories;
        private ComboBox _orderStatuses;
        private TextBox _customerFilter;
        private TabPage _profileTab;
        private TextBox _profileName;
        private TextBox _profilePhone;
        private TextBox _profileAddress;
        private Label _profileEmail;
        private readonly Dictionary<int, CartItem> _cart = new Dictionary<int, CartItem>();
        private CheckoutAttempt _pendingOrder;
        private Label _cartTotal;

        private sealed class CartItem
        {
            internal string Name;
            internal decimal Price;
            internal int Quantity;
        }

        private sealed class CheckoutAttempt
        {
            internal readonly string Key = Guid.NewGuid().ToString();
            internal object Body;
        }

        private void BuildCustomerTabs()
        {
            _store = new RetailList("Cửa hàng", "Mã", "Sản phẩm", "Giá", "Tồn kho");
            _store.AddSearch(RefreshTab);
            _storeCategories = RetailControls.Choices();
            _storeCategories.Items.Add(new Choice("", "Tất cả danh mục"));
            _storeCategories.SelectedIndex = 0;
            _storeCategories.SelectionChangeCommitted += (sender, e) => { _store.Page = 1; RefreshTab(); };
            _store.Actions.Controls.Add(_storeCategories);
            RetailControls.Button(_store.Actions, "Xem chi tiết", ShowProduct);
            RetailControls.Button(_store.Actions, "Thêm vào giỏ", AddToCart);
            _store.Grid.CellDoubleClick += (sender, e) => { if (e.RowIndex >= 0) ShowProduct(); };
            _store.AddPager(RefreshTab);
            AddTab(_store.Tab, LoadStore);

            _cartPage = new RetailList("Giỏ hàng", "Mã", "Sản phẩm", "Đơn giá", "Số lượng", "Thành tiền");
            RetailControls.Button(_cartPage.Actions, "Đổi số lượng", EditQuantity);
            RetailControls.Button(_cartPage.Actions, "Bỏ sản phẩm", RemoveFromCart);
            RetailControls.Button(_cartPage.Actions, "Cập nhật giá", () => Run(UpdateCartProducts));
            RetailControls.Button(_cartPage.Actions, "Đặt COD / thử lại", () => Run(Checkout));
            _cartTotal = new Label { AutoSize = true, Padding = new Padding(8, 7, 2, 0) };
            _cartPage.Actions.Controls.Add(_cartTotal);
            AddTab(_cartPage.Tab, () => { ShowCart(); return Task.CompletedTask; });

            BuildOrderTab();
            BuildProfileTab();
        }

        private async Task LoadStore()
        {
            var category = Picked(_storeCategories);
            var categories = await RetailApi.Get("categories");
            _storeCategories.Items.Clear();
            _storeCategories.Items.Add(new Choice("", "Tất cả danh mục"));
            foreach (var row in Rows(categories["categories"]))
                _storeCategories.Items.Add(new Choice((string)row["slug"], (string)row["name"]));
            Select(_storeCategories, category);
            var result = await RetailApi.Get("products?per_page=25&page=" + _store.Page +
                "&search=" + RetailApi.Query(_store.SearchBox.Text.Trim()) +
                "&category=" + RetailApi.Query(Picked(_storeCategories)));
            _store.SetRows(Rows(result["products"]), row => new object[]
            {
                (int)row["id"], (string)row["name"], Amount(row["price"]), (string)row["stock"] ?? "–"
            });
            _store.SetPageCount((int)result["pagination"]["total_pages"]);
        }

        private void ShowProduct()
        {
            var selected = _store.Selected;
            if (selected == null)
                return;
            Run(async () =>
            {
                var response = await RetailApi.Get("products/" + (int)selected["id"]);
                var product = response["product"];
                using (var detail = new Form { Text = (string)product["name"], Width = 580, Height = 410,
                    StartPosition = FormStartPosition.CenterParent })
                {
                    var info = RetailControls.TextField(
                        (string)product["name"] + "\r\nGiá: " + Amount(product["price"]) +
                        "\r\nTồn kho: " + ((string)product["stock"] ?? "–") + "\r\n\r\n" +
                        ((string)product["description"] ?? ""), multiline: true);
                    info.Dock = DockStyle.Fill;
                    info.ReadOnly = true;
                    var commands = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 38 };
                    var add = RetailControls.Button(commands, "Thêm vào giỏ", () => detail.DialogResult = DialogResult.OK);
                    add.Enabled = (bool?)product["can_order"] == true;
                    RetailControls.Button(commands, "Đóng", detail.Close);
                    detail.Controls.Add(info);
                    var url = (string)product["image_url"];
                    if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                    {
                        var picture = new PictureBox { Dock = DockStyle.Right, Width = 210,
                            SizeMode = PictureBoxSizeMode.Zoom };
                        detail.Controls.Add(picture);
                        picture.LoadAsync(uri.AbsoluteUri);
                    }
                    detail.Controls.Add(commands);
                    if (detail.ShowDialog(this) == DialogResult.OK)
                        PutInCart(product);
                }
            });
        }

        private void AddToCart()
        {
            if (_store.Selected != null)
                PutInCart(_store.Selected);
        }

        private void PutInCart(JToken product)
        {
            if (!CanEditCart())
                return;
            var id = (int)product["id"];
            _cart.TryGetValue(id, out var item);
            var qty = (item?.Quantity ?? 0) + 1;
            if ((bool?)product["can_order"] != true || qty > ((int?)product["stock"] ?? 0) || qty > 1000)
            {
                MessageBox.Show(this, "Sản phẩm không đủ số lượng hoặc hiện chưa bán.");
                return;
            }
            _cart[id] = new CartItem { Name = (string)product["name"], Quantity = qty,
                Price = RetailApi.Money(product["price"]) };
            _status.Text = "Đã thêm vào giỏ";
        }

        private bool CanEditCart()
        {
            if (_pendingOrder == null)
                return true;
            MessageBox.Show(this, "Kết quả đặt hàng chưa rõ. Hãy bấm Đặt COD / thử lại để kiểm tra cùng yêu cầu.");
            return false;
        }

        private void ShowCart()
        {
            var rows = _cart.Select(item => new JObject
            {
                ["id"] = item.Key, ["name"] = item.Value.Name, ["price"] = item.Value.Price,
                ["quantity"] = item.Value.Quantity
            });
            _cartPage.SetRows(rows, row => new object[]
            {
                (int)row["id"], (string)row["name"], Amount(row["price"]), (int)row["quantity"],
                (RetailApi.Money(row["price"]) * (int)row["quantity"]).ToString("#,0.##")
            });
            _cartTotal.Text = "Tạm tính " + CartTotal().ToString("#,0.##");
        }

        private decimal CartTotal()
        {
            return _cart.Values.Sum(item => item.Price * item.Quantity);
        }

        private void EditQuantity()
        {
            if (_cartPage.Selected == null || !CanEditCart())
                return;
            var item = _cart[(int)_cartPage.Selected["id"]];
            using (var qty = new NumericUpDown { Minimum = 1, Maximum = 1000, Value = item.Quantity })
            {
                if (RetailControls.Ask(this, "Đổi số lượng", ("Số lượng", qty)))
                {
                    item.Quantity = (int)qty.Value;
                    ShowCart();
                }
            }
        }

        private void RemoveFromCart()
        {
            if (_cartPage.Selected == null || !CanEditCart())
                return;
            _cart.Remove((int)_cartPage.Selected["id"]);
            ShowCart();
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
            _notice.Text = "Đã đặt đơn #" + (int)response["order"]["id"] + ". Xem trong Đơn của tôi.";
        }

        private void BuildProfileTab()
        {
            _profileTab = new TabPage("Tài khoản");
            var fields = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true,
                ColumnCount = 2, Padding = new Padding(12) };
            _profileName = RetailControls.TextField();
            _profilePhone = RetailControls.TextField();
            _profileAddress = RetailControls.TextField();
            _profileEmail = new Label { AutoSize = true };
            RetailControls.Field(fields, "Email", _profileEmail);
            RetailControls.Field(fields, "Họ tên", _profileName);
            RetailControls.Field(fields, "Điện thoại", _profilePhone);
            RetailControls.Field(fields, "Địa chỉ", _profileAddress);
            RetailControls.Button(fields, "Lưu hồ sơ", () => Run(SaveProfile));
            RetailControls.Button(fields, "Làm mới", RefreshTab);
            _profileTab.Controls.Add(fields);
            AddTab(_profileTab, LoadProfile);
        }

        private async Task LoadProfile()
        {
            SetProfile((await RetailApi.Get("profile"))["profile"]);
        }

        private async Task SaveProfile()
        {
            var result = await RetailApi.Post("profile", new
            {
                name = _profileName.Text, phone = _profilePhone.Text, address = _profileAddress.Text
            });
            SetProfile(result["profile"]);
        }

        private void SetProfile(JToken profile)
        {
            _profileName.Text = (string)profile["name"];
            _profilePhone.Text = (string)profile["phone"];
            _profileAddress.Text = (string)profile["address"];
            _profileEmail.Text = (string)profile["email"];
        }

        private void BuildOrderTab()
        {
            _orders = new RetailList(_staff ? "Quản lý đơn" : "Đơn của tôi",
                "Mã đơn", "Người nhận", "Trạng thái", "Tổng COD", "Ngày đặt");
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
                var lines = Rows(order["items"]).Select(item => (string)item["name"] + " × " +
                    (int)item["quantity"] + "   " + Amount(item["total"]));
                using (var info = RetailControls.TextField(
                    "Trạng thái: " + StatusName((string)order["status"]) +
                    "\r\nNgười nhận: " + (string)order["recipient"] +
                    "\r\nĐiện thoại: " + (string)order["phone"] + "\r\nĐịa chỉ: " + (string)order["address"] +
                    "\r\nTổng COD: " + Amount(order["total"]) + " " + (string)order["currency"] +
                    "\r\nLý do hủy: " + (string)order["cancel_reason"] + "\r\n\r\n" + string.Join("\r\n", lines),
                    multiline: true))
                {
                    info.ReadOnly = true;
                    info.Width = 420;
                    info.Height = 270;
                    RetailControls.Ask(this, "Đơn #" + (int)order["id"], ("Chi tiết", info));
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
