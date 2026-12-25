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
        private void BuildStaffTabs()
        {
            _products = new RetailList("Sản phẩm", "Mã", "Tên", "Giá", "Trạng thái", "Tồn kho");
            _products.Grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && _products.Selected != null) EditProduct(_products.Selected);
            };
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
    }
}
