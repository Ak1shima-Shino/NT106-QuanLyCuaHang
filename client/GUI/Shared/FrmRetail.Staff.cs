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
    internal sealed partial class FrmRetail
    {
        private RetailList _products;
        private RetailList _categories;
        private RetailList _stock;
        private RetailList _customers;
        private RetailList _employees;
        private TabPage _dashboardTab;
        private RetailList _dashboard;
        private DateTimePicker _from;
        private DateTimePicker _to;
        private TextBox _dashboardSummary;

        private void BuildStaffTabs()
        {
            _products = new RetailList("Sản phẩm", "Mã", "Tên", "Giá", "Trạng thái", "Tồn kho");
            _products.AddSearch(RefreshTab);
            RetailControls.Button(_products.Actions, "Thêm sản phẩm", () => EditProduct(null));
            RetailControls.Button(_products.Actions, "Sửa / ngừng bán", () =>
            {
                if (_products.Selected != null) EditProduct(_products.Selected);
            });
            RetailControls.Button(_products.Actions, "Tải ảnh lên", UploadImage);
            _products.AddPager(RefreshTab);
            AddTab(_products.Tab, () => LoadProducts(_products));

            _categories = new RetailList("Danh mục", "Mã", "Tên", "Mã danh mục cha");
            RetailControls.Button(_categories.Actions, "Làm mới", RefreshTab);
            RetailControls.Button(_categories.Actions, "Thêm", () => EditCategory(null));
            RetailControls.Button(_categories.Actions, "Sửa", () =>
            {
                if (_categories.Selected != null) EditCategory(_categories.Selected);
            });
            RetailControls.Button(_categories.Actions, "Xóa danh mục trống", DeleteCategory);
            AddTab(_categories.Tab, LoadCategories);

            _stock = new RetailList("Kho", "Mã", "Sản phẩm", "Giá", "Trạng thái", "Tồn kho");
            _stock.AddSearch(RefreshTab);
            RetailControls.Button(_stock.Actions, "Nhập kho", () => ChangeStock("import"));
            RetailControls.Button(_stock.Actions, "Điều chỉnh tồn", () => ChangeStock("adjust"));
            RetailControls.Button(_stock.Actions, "Lịch sử", ShowStockHistory);
            _stock.AddPager(RefreshTab);
            AddTab(_stock.Tab, () => LoadProducts(_stock));

            _customers = new RetailList("Khách hàng", "Mã", "Tên đăng nhập", "Họ tên", "Email", "Điện thoại", "Địa chỉ");
            _customers.AddSearch(RefreshTab);
            RetailControls.Button(_customers.Actions, "Xem đơn của khách", ViewCustomerOrders);
            _customers.AddPager(RefreshTab);
            AddTab(_customers.Tab, () => LoadPeople(_customers, "admin/customers"));

            BuildOrderTab();
            if (!_manager)
                return;

            _employees = new RetailList("Nhân viên", "Mã", "Tên đăng nhập", "Họ tên", "Email", "Trạng thái");
            _employees.AddSearch(RefreshTab);
            RetailControls.Button(_employees.Actions, "Tạo nhân viên", CreateEmployee);
            RetailControls.Button(_employees.Actions, "Khóa / mở khóa", ToggleEmployeeLock);
            _employees.AddPager(RefreshTab);
            AddTab(_employees.Tab, () => LoadPeople(_employees, "admin/employees"));
            BuildDashboard();
        }

        private async Task LoadProducts(RetailList page)
        {
            var result = await RetailApi.Get("admin/products?page=" + page.Page +
                "&search=" + RetailApi.Query(page.SearchBox.Text.Trim()));
            page.SetRows(Rows(result["products"]), row => new object[]
            {
                (int)row["id"], (string)row["name"], Amount(row["price"]),
                (string)row["status"] == "publish" ? "Đang bán" : "Ngừng bán", (string)row["stock"] ?? "–"
            });
            page.SetPageCount((int)result["pagination"]["total_pages"]);
        }

        private void EditProduct(JToken product)
        {
            Run(async () =>
            {
                var response = await RetailApi.Get("categories");
                using (var name = RetailControls.TextField((string)product?["name"]))
                using (var price = RetailControls.TextField((string)product?["regular_price"] ?? (string)product?["price"] ?? "0"))
                using (var description = RetailControls.TextField((string)product?["description"], multiline: true))
                using (var status = RetailControls.Choices())
                using (var category = RetailControls.Choices())
                {
                    status.Items.Add(new Choice("publish", "Đang bán"));
                    status.Items.Add(new Choice("draft", "Ngừng bán"));
                    Select(status, (string)product?["status"] ?? "publish");
                    category.Items.Add(new Choice("0", "Danh mục mặc định"));
                    foreach (var item in Rows(response["categories"]))
                        category.Items.Add(new Choice((string)item["id"], (string)item["name"]));
                    var currentCategory = (string)product?["category_ids"]?.First ?? "0";
                    Select(category, currentCategory);
                    if (!RetailControls.Ask(this, "Thông tin sản phẩm", ("Tên", name), ("Giá", price),
                        ("Mô tả", description), ("Trạng thái", status), ("Danh mục", category)))
                        return;

                    await RetailApi.Post("admin/products", new
                    {
                        id = (int?)product?["id"], name = name.Text, price = price.Text.Trim().Replace(',', '.'),
                        description = description.Text, status = Picked(status),
                        category_id = product != null && Picked(category) == currentCategory
                            ? (int?)null : int.Parse(Picked(category), CultureInfo.InvariantCulture)
                    });
                    await LoadProducts(_products);
                }
            });
        }

        private void UploadImage()
        {
            var product = _products.Selected;
            if (product == null)
                return;
            using (var picker = new OpenFileDialog { Filter = "Ảnh|*.jpg;*.jpeg;*.png;*.webp" })
            {
                if (picker.ShowDialog(this) != DialogResult.OK)
                    return;
                var filename = picker.FileName;
                Run(async () =>
                {
                    await RetailApi.UploadImage("admin/products/" + (int)product["id"] + "/image", filename);
                    await LoadProducts(_products);
                });
            }
        }

        private async Task LoadCategories()
        {
            var result = await RetailApi.Get("categories");
            _categories.SetRows(Rows(result["categories"]), row => new object[]
            {
                (int)row["id"], (string)row["name"], (int)row["parent_id"]
            });
        }

        private void EditCategory(JToken category)
        {
            using (var name = RetailControls.TextField((string)category?["name"]))
            using (var parent = RetailControls.TextField((string)category?["parent_id"] ?? "0"))
            {
                if (!RetailControls.Ask(this, "Danh mục", ("Tên", name), ("Mã danh mục cha (0 nếu không có)", parent)))
                    return;
                var body = new { id = (int?)category?["id"], name = name.Text, parent_id = parent.Text.Trim() };
                Run(async () =>
                {
                    await RetailApi.Post("admin/categories", body);
                    await LoadCategories();
                });
            }
        }

        private void DeleteCategory()
        {
            var category = _categories.Selected;
            if (category == null || MessageBox.Show(this, "Xóa danh mục " + (string)category["name"] + "?",
                "Danh mục", MessageBoxButtons.YesNo) != DialogResult.Yes)
                return;
            Run(async () =>
            {
                await RetailApi.Send(HttpMethod.Delete, "admin/categories/" + (int)category["id"]);
                await LoadCategories();
            });
        }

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
                        history.Actions.Enabled = false;
                        try { await LoadHistory(); }
                        catch (Exception error) { if (!dialog.IsDisposed) MessageBox.Show(dialog, error.Message); }
                        finally { if (!dialog.IsDisposed) history.Actions.Enabled = true; }
                    });
                    await LoadHistory();
                    dialog.ShowDialog(this);
                }
            });
        }

        private async Task LoadPeople(RetailList page, string route)
        {
            var result = await RetailApi.Get(route + "?page=" + page.Page +
                "&search=" + RetailApi.Query(page.SearchBox.Text.Trim()));
            page.SetRows(Rows(result["people"]), row => page == _employees ? new object[]
            {
                (int)row["id"], (string)row["username"], (string)row["name"], (string)row["email"],
                (bool)row["locked"] ? "Đã khóa" : "Hoạt động"
            } : new object[]
            {
                (int)row["id"], (string)row["username"], (string)row["name"], (string)row["email"],
                (string)row["phone"], (string)row["address"]
            });
            page.SetPageCount((int)result["pagination"]["total_pages"]);
        }

        private void ViewCustomerOrders()
        {
            if (_customers.Selected == null)
                return;
            _customerFilter.Text = (string)_customers.Selected["id"];
            _orders.Page = 1;
            _orderStatuses.SelectedIndex = 0;
            _tabs.SelectedTab = _orders.Tab;
        }

        private void CreateEmployee()
        {
            using (var name = RetailControls.TextField())
            using (var username = RetailControls.TextField())
            using (var email = RetailControls.TextField())
            using (var password = RetailControls.TextField(password: true))
            {
                if (!RetailControls.Ask(this, "Tạo nhân viên", ("Họ tên", name), ("Tên đăng nhập", username),
                    ("Email", email), ("Mật khẩu", password)))
                    return;
                var body = new { name = name.Text, username = username.Text, email = email.Text, password = password.Text };
                Run(async () =>
                {
                    await RetailApi.Post("admin/employees", body);
                    await LoadPeople(_employees, "admin/employees");
                });
            }
        }

        private void ToggleEmployeeLock()
        {
            var employee = _employees.Selected;
            if (employee == null)
                return;
            var locked = !(bool)employee["locked"];
            if (MessageBox.Show(this, (locked ? "Khóa " : "Mở khóa ") + (string)employee["username"] + "?",
                "Nhân viên", MessageBoxButtons.YesNo) != DialogResult.Yes)
                return;
            Run(async () =>
            {
                await RetailApi.Post("admin/employees/" + (int)employee["id"] + "/lock", new { locked });
                await LoadPeople(_employees, "admin/employees");
            });
        }

        private void BuildDashboard()
        {
            _dashboard = new RetailList("Dashboard", "Mã", "Sản phẩm tồn ≤ 5", "Tồn kho");
            _dashboardTab = _dashboard.Tab;
            var today = DateTime.UtcNow.AddHours(7).Date;
            _from = new DateTimePicker { Format = DateTimePickerFormat.Short, Value = new DateTime(today.Year, today.Month, 1) };
            _to = new DateTimePicker { Format = DateTimePickerFormat.Short, Value = today };
            _dashboard.Actions.Controls.AddRange(new Control[]
            {
                new Label { Text = "Từ ngày", AutoSize = true, Padding = new Padding(0, 7, 0, 0) }, _from,
                new Label { Text = "Đến ngày", AutoSize = true, Padding = new Padding(0, 7, 0, 0) }, _to
            });
            RetailControls.Button(_dashboard.Actions, "Xem thống kê", RefreshTab);
            _dashboardSummary = new TextBox { Multiline = true, ReadOnly = true, Width = 510, Height = 62 };
            _dashboard.Actions.Controls.Add(_dashboardSummary);
            AddTab(_dashboardTab, LoadDashboard);
        }

        private async Task LoadDashboard()
        {
            var result = await RetailApi.Get("admin/dashboard?from=" + _from.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) +
                "&to=" + _to.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            var revenue = Rows(result["revenue"]).Select(row => Amount(row["total"]) + " " + (string)row["currency"]);
            var counts = ((JObject)result["counts"]).Properties().Select(item => StatusName(item.Name) + " " + item.Value);
            _dashboardSummary.Text = "Đơn tạo trong kỳ: " + (int)result["order_count"] + "\r\n" +
                string.Join("  |  ", counts) + "\r\nDoanh thu đơn hoàn thành: " +
                (revenue.Any() ? string.Join("  |  ", revenue) : "0");
            _dashboard.SetRows(Rows(result["low_stock"]), row => new object[]
            {
                (int)row["id"], (string)row["name"], (int)row["stock"]
            });
        }
    }
}
