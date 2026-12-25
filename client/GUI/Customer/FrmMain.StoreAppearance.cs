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
        private static readonly Color StoreBackground = Color.FromArgb(245, 243, 236);
        private static readonly Color StoreGreen = Color.FromArgb(24, 76, 57);
        private static readonly Color StoreForest = Color.FromArgb(21, 54, 44);
        private static readonly Color StoreInk = Color.FromArgb(28, 44, 36);
        private static readonly Color StoreMuted = Color.FromArgb(87, 99, 90);
        private static readonly Color StoreBorder = Color.FromArgb(221, 223, 214);
        private static readonly Color StoreImageBackground = Color.FromArgb(234, 232, 221);
        private static readonly Color StoreAvailable = Color.FromArgb(232, 241, 229);
        private static readonly Color StoreCream = Color.FromArgb(251, 247, 232);
        private static readonly Font StoreFont = new Font("Segoe UI", 10);
        private static readonly Font StoreNavFont = new Font("Segoe UI", 10, FontStyle.Bold);
        private static readonly Font StoreNameFont = new Font("Segoe UI", 13, FontStyle.Bold);
        private static readonly Font StorePriceFont = new Font("Segoe UI Semibold", 15);
        private static readonly Font StoreHeroFont = new Font("Georgia", 26);
        private static readonly Font StoreDetailFont = new Font("Georgia", 26);
        private static Label ProductLabel(string text, Font font, Color color)
        {
            return new Label
            {
                Text = text, Font = font, ForeColor = color, Dock = DockStyle.Fill,
                AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(3, 0, 3, 0)
            };
        }

        private static string ProductPrice(JToken product)
        {
            return string.IsNullOrWhiteSpace((string)product["price"]) ? "Chưa có giá" : (Amount(product["price"]) + " " + ((string)product["currency"] == "VND" ? "₫" : (string)product["currency"])).Trim();
        }

        private static Label AvailabilityLabel(JToken product, bool compact)
        {
            var stock = (int?)product["stock"];
            bool available = (bool?)product["can_order"] == true;
            bool soldOut = stock == 0 || (string)product["stock_status"] == "outofstock";
            var message = available ? "Còn " + stock + (compact ? "" : " trong kho")
                : soldOut ? "Hết hàng" : "Chưa mở bán";
            var label = ProductLabel(message, StoreFont, available ? StoreGreen : StoreMuted);
            label.BackColor = available ? StoreAvailable : StoreBackground;
            if (available && stock <= 5) { label.BackColor = Color.FromArgb(255, 241, 215); label.ForeColor = Color.SaddleBrown; }
            Ui.Round(label, 11);
            label.TextAlign = ContentAlignment.MiddleCenter;
            return label;
        }

        private static Button StoreButton(string title, Action action, bool primary = false)
        {
            var button = new Button
            {
                Text = title, AutoSize = true, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand, UseMnemonic = false,
                BackColor = primary ? StoreGreen : Color.White, ForeColor = primary ? Color.White : StoreInk,
                Padding = new Padding(8, 3, 8, 3)
            };
            button.Font = Ui.Strong;
            Ui.Round(button);
            button.FlatAppearance.BorderSize = 0;
            if (!primary) button.BackColor = StoreAvailable;
            button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(35, 99, 75) : StoreAvailable;
            button.FlatAppearance.MouseDownBackColor = primary ? StoreForest : StoreImageBackground;
            button.Click += (sender, e) => action();
            button.EnabledChanged += (sender, e) =>
            {
                button.BackColor = button.Enabled ? (primary ? StoreGreen : StoreAvailable) : StoreBackground;
                button.FlatAppearance.BorderColor = button.Enabled && primary ? StoreGreen : StoreBorder;
            };
            return button;
        }

        private static PictureBox ProductImage(JToken product)
        {
            var picture = new StorePicture
            {
                Dock = DockStyle.Fill, BackColor = StoreImageBackground,
                Margin = new Padding(0), AccessibleName = (string)product["name"]
            };
            picture.Paint += (sender, e) =>
            {
                int x = picture.Width / 2;
                int y = picture.Height / 2 - 10;
                using (var pen = new Pen(StoreMuted, 1.3f))
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    e.Graphics.DrawRectangle(pen, x - 15, y - 15, 30, 23);
                    e.Graphics.DrawEllipse(pen, x + 3, y - 11, 4, 4);
                    e.Graphics.DrawLines(pen, new[]
                    {
                        new Point(x - 13, y + 6), new Point(x - 5, y - 3), new Point(x + 2, y + 4),
                        new Point(x + 7, y), new Point(x + 13, y + 6)
                    });
                }
                var caption = new Rectangle(0, y + 15, picture.Width, 22);
                TextRenderer.DrawText(e.Graphics, "Chưa có ảnh", StoreFont, caption,
                    StoreMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            if (Uri.TryCreate((string)product["image_url"], UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                picture.HandleCreated += LoadOnHandleCreated;

                async void LoadOnHandleCreated(object sender, EventArgs e)
                {
                    picture.HandleCreated -= LoadOnHandleCreated;
                    await LoadProductImage(picture, uri);
                }
            }
            return picture;
        }

        private static async Task LoadProductImage(PictureBox picture, Uri uri)
        {
            using (var cancellation = new CancellationTokenSource())
            {
                EventHandler cancel = (sender, e) => cancellation.Cancel();
                picture.Disposed += cancel;
                try
                {
                    using (var response = await RetailApi.Http.GetAsync(uri, cancellation.Token))
                    {
                        if (!response.IsSuccessStatusCode || picture.IsDisposed)
                            return;
                        using (var stream = await response.Content.ReadAsStreamAsync())
                        using (var image = Image.FromStream(stream))
                        {
                            if (!picture.IsDisposed)
                            {
                                var bitmap = new Bitmap(image);
                                picture.Image = bitmap;
                                picture.Disposed += (sender, e) => bitmap.Dispose();
                            }
                        }
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException || ex is IOException ||
                    ex is ArgumentException || ex is OperationCanceledException)
                {
                    // Leave the placeholder visible when the image cannot be loaded.
                }
                finally
                {
                    picture.Disposed -= cancel;
                }
            }
        }

        private sealed class StoreSurface : TableLayoutPanel
        {
            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                int diameter = Math.Min(24, Math.Min(Width, Height));
                if (diameter < 2)
                    return;

                using (var path = new GraphicsPath())
                {
                    path.AddArc(0, 0, diameter, diameter, 180, 90);
                    path.AddArc(Width - diameter, 0, diameter, diameter, 270, 90);
                    path.AddArc(Width - diameter, Height - diameter, diameter, diameter, 0, 90);
                    path.AddArc(0, Height - diameter, diameter, diameter, 90, 90);
                    path.CloseFigure();
                    Region = new Region(path);
                }
            }
        }

        private sealed class StorePicture : PictureBox
        {
            internal Color FadeColor { get; set; }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Image == null || Width < 1 || Height < 1)
                {
                    base.OnPaint(e);
                    return;
                }

                var target = ClientRectangle;
                if (!FadeColor.IsEmpty)
                {
                    target.Width = Math.Min(Width, (int)(Height * 3.1f));
                    target.X = Width - target.Width;
                }
                float scale = Math.Max((float)target.Width / Image.Width, (float)Height / Image.Height);
                float visibleWidth = target.Width / scale;
                float visibleHeight = Height / scale;
                var crop = new RectangleF((Image.Width - visibleWidth) / 2,
                    (Image.Height - visibleHeight) * (FadeColor.IsEmpty ? 0.43f : 0.25f), visibleWidth, visibleHeight);
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(Image, target, crop, GraphicsUnit.Pixel);

                if (!FadeColor.IsEmpty && Width > 4)
                {
                    var fade = new Rectangle(target.X, 0, target.Width / 3, Height);
                    using (var brush = new LinearGradientBrush(fade, FadeColor,
                        Color.FromArgb(0, FadeColor), LinearGradientMode.Horizontal))
                        e.Graphics.FillRectangle(brush, fade);
                }
            }
        }
    }
}
