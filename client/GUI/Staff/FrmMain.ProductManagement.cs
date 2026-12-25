using Newtonsoft.Json.Linq;
using RetailClient.Services;
using System;
using System.Drawing;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal sealed partial class FrmMain
    {
        private RetailList _products;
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
            if (page == _products) AttachThumbnails(page.Grid);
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
                if (!string.Equals(Path.GetExtension(filename), ".webp", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        using (var image = Image.FromFile(filename))
                        using (var preview = new PictureBox { Image = image, SizeMode = PictureBoxSizeMode.Zoom,
                            BackColor = Ui.Paper, Width = 350, Height = 240 })
                        {
                            if (!RetailControls.Ask(this, "Ảnh sản phẩm", ("Xem trước", preview))) return;
                        }
                    }
                    catch (Exception ex) when (ex is ArgumentException || ex is OutOfMemoryException || ex is IOException)
                    {
                        MessageBox.Show(this, "Không đọc được ảnh. Hãy chọn lại tệp.");
                        return;
                    }
                }
                Run(async () =>
                {
                    await RetailApi.UploadImage("admin/products/" + (int)product["id"] + "/image", filename);
                    await LoadProducts(_products);
                });
            }
        }
    }
}
