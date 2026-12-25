using Newtonsoft.Json.Linq;
using RetailClient.Services;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal sealed partial class FrmMain
    {
        private void ShowProduct(int id)
        {
            Run(async () =>
            {
                var response = await RetailApi.Get("products/" + id);
                var product = response["product"];
                var name = (string)product["name"];
                using (var detail = new Form
                {
                    Text = name, ClientSize = new Size(920, 496), MinimumSize = new Size(890, 440),
                    StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
                    MinimizeBox = false, BackColor = StoreBackground, Font = StoreFont
                })
                {
                    detail.SuspendLayout();
                    var layout = new TableLayoutPanel
                    {
                        ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, Padding = new Padding(18)
                    };
                    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 49));
                    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 51));
                    var photo = new StoreSurface
                    {
                        Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1, Margin = new Padding(0)
                    };
                    photo.Controls.Add(ProductImage(product), 0, 0);
                    layout.Controls.Add(photo, 0, 0);

                    var info = new StoreSurface
                    {
                        ColumnCount = 1, RowCount = 5, Dock = DockStyle.Fill, BackColor = Color.White,
                        Padding = new Padding(21, 14, 21, 18), Margin = new Padding(14, 0, 0, 0)
                    };
                    info.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
                    info.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
                    info.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
                    info.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                    info.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    info.Controls.Add(ProductLabel(name, StoreDetailFont, StoreInk), 0, 0);
                    info.Controls.Add(ProductLabel(ProductPrice(product), StorePriceFont, StoreGreen), 0, 1);
                    var stock = AvailabilityLabel(product, compact: false);
                    stock.Dock = DockStyle.None;
                    stock.Anchor = AnchorStyles.Left;
                    stock.AutoSize = true;
                    stock.Padding = new Padding(8, 5, 8, 5);
                    info.Controls.Add(stock, 0, 2);

                    string description = (string)product["description"];
                    if (string.IsNullOrWhiteSpace(description))
                        description = (string)product["short_description"];
                    if (!string.IsNullOrWhiteSpace(description))
                    {
                        info.Controls.Add(new RichTextBox
                        {
                            Dock = DockStyle.Fill, ReadOnly = true, TabStop = false, BorderStyle = BorderStyle.None,
                            ScrollBars = RichTextBoxScrollBars.Vertical, BackColor = Color.White, ForeColor = StoreInk,
                            AccessibleName = "Mô tả sản phẩm", Text = description, Margin = new Padding(4, 12, 3, 0)
                        }, 0, 3);
                    }

                    var actions = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
                    var qty = new NumericUpDown { Minimum = 1, Maximum = Math.Max(1, Math.Min(1000, (int?)product["stock"] ?? 1)),
                        Width = 60, Font = Ui.Heading, Margin = new Padding(0, 7, 5, 0), AccessibleName = "Số lượng" };
                    var buy = StoreButton("Mua ngay", () => detail.DialogResult = DialogResult.Yes, true);
                    var add = StoreButton("Thêm vào giỏ", () => detail.DialogResult = DialogResult.OK);
                    buy.Enabled = add.Enabled = (bool?)product["can_order"] == true;
                    var close = StoreButton("Đóng", detail.Close);
                    close.DialogResult = DialogResult.Cancel;
                    detail.CancelButton = close;
                    actions.Controls.AddRange(new Control[] { qty, add, buy, close });
                    info.Controls.Add(actions, 0, 4);
                    layout.Controls.Add(info, 1, 0);
                    detail.Controls.Add(layout);
                    detail.ActiveControl = close;
                    detail.AutoScaleDimensions = new SizeF(96F, 96F);
                    detail.AutoScaleMode = AutoScaleMode.Dpi;
                    detail.ResumeLayout(true);

                    var choice = detail.ShowDialog(this);
                    if (choice == DialogResult.OK || choice == DialogResult.Yes)
                        PutInCart(product, (int)qty.Value, choice == DialogResult.Yes);
                }
            });
        }
    }
}
