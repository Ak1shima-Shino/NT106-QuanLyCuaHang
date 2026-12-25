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
        private RetailList _employees;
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
    }
}
