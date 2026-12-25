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
    }
}
