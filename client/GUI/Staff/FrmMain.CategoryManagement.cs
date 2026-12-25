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
        private RetailList _categories;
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
    }
}
