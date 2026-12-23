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
    internal sealed partial class FrmRetail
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
        private static readonly Font StorePriceFont = new Font("Segoe UI", 16, FontStyle.Bold);
        private static readonly Font StoreHeroFont = new Font("Georgia", 32);
        private static readonly Font StoreDetailFont = new Font("Georgia", 26);
        private readonly Dictionary<TabPage, Button> _customerNavigation = new Dictionary<TabPage, Button>();

        private TabPage _storeTab;
        private FlowLayoutPanel _storeCards;
        private TextBox _storeSearch;
        private ComboBox _storeCategories;
        private Label _storeCount;
        private Label _storePageLabel;
        private Button _storePrevious;
        private Button _storeNext;
        private FlowLayoutPanel _storePager;
        private JToken _storeProducts;
        private int _storePage = 1;

        private Control BuildCustomerNavigation(Action logout)
        {
            _tabs.Appearance = TabAppearance.FlatButtons;
            _tabs.SizeMode = TabSizeMode.Fixed;
            _tabs.ItemSize = new Size(0, 1);
            _tabs.TabStop = false;

            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 58, ColumnCount = 2, RowCount = 1,
                BackColor = Color.White, Font = StoreNavFont, Padding = new Padding(18, 6, 18, 6)
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var links = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0)
            };
            foreach (TabPage page in _tabs.TabPages)
            {
                var link = StoreButton(page.Text, () =>
                {
                    if (!_busy)
                        _tabs.SelectedTab = page;
                });
                link.Margin = new Padding(2, 2, 8, 2);
                link.Padding = new Padding(12, 5, 12, 5);
                link.TabStop = true;
                _customerNavigation.Add(page, link);
                links.Controls.Add(link);
            }
            header.Controls.Add(links, 0, 0);
            var logoutButton = StoreButton("Đăng xuất", logout);
            logoutButton.Anchor = AnchorStyles.Right;
            header.Controls.Add(logoutButton, 1, 0);
            UpdateCustomerNavigation();
            return header;
        }

        private void UpdateCustomerNavigation()
        {
            foreach (var entry in _customerNavigation)
            {
                var selected = entry.Key == _tabs.SelectedTab;
                entry.Value.BackColor = selected ? StoreAvailable : Color.White;
                entry.Value.ForeColor = selected ? StoreGreen : StoreMuted;
                entry.Value.FlatAppearance.BorderSize = 0;
                entry.Value.AccessibleDescription = selected ? "Mục đang mở" : "";
            }

            if (_cartPage != null && _customerNavigation.TryGetValue(_cartPage.Tab, out var cartLink))
            {
                int quantity = _cart.Values.Sum(item => item.Quantity);
                cartLink.Text = quantity > 0 ? "Giỏ hàng (" + quantity + ")" : "Giỏ hàng";
            }
        }

        private void BuildStoreTab()
        {
            _storeTab = new TabPage("Cửa hàng") { BackColor = StoreBackground };
            var layout = new TableLayoutPanel
            {
                ColumnCount = 1, RowCount = 4, Dock = DockStyle.Fill,
                Font = StoreFont, ForeColor = StoreInk, Padding = new Padding(24, 12, 24, 8)
            };
            var heroRow = new RowStyle(SizeType.Absolute, 146);
            layout.RowStyles.Add(heroRow);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var hero = BuildStoreHero();
            layout.Controls.Add(hero, 0, 0);
            void ResizeStoreLayout(object sender, EventArgs e)
            {
                if (!layout.IsHandleCreated)
                    return;

                var side = Math.Max(layout.LogicalToDeviceUnits(22),
                    (layout.ClientSize.Width - layout.LogicalToDeviceUnits(1540)) / 2);
                var padding = new Padding(side, layout.LogicalToDeviceUnits(12), side, layout.LogicalToDeviceUnits(8));
                if (layout.Padding != padding)
                    layout.Padding = padding;
                bool showHero = layout.ClientSize.Height >= layout.LogicalToDeviceUnits(470);
                int height = layout.ClientSize.Height >= layout.LogicalToDeviceUnits(660) ? 168 : 146;
                heroRow.Height = showHero ? layout.LogicalToDeviceUnits(height) : 0;
                hero.Visible = showHero;
            }
            layout.HandleCreated += ResizeStoreLayout;
            layout.SizeChanged += ResizeStoreLayout;
            layout.DpiChangedAfterParent += ResizeStoreLayout;

            var filters = new StoreSurface
            {
                ColumnCount = 4, RowCount = 1, AutoSize = true, Dock = DockStyle.Fill,
                BackColor = Color.White, Margin = new Padding(0, 2, 0, 0), Padding = new Padding(14, 6, 14, 6)
            };
            filters.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            filters.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 194));
            filters.Controls.Add(new Label
            {
                Text = "Tìm sản phẩm", AutoSize = true, Anchor = AnchorStyles.Left, Font = StoreNavFont,
                Margin = new Padding(3, 3, 10, 3)
            }, 0, 0);
            _storeSearch = new TextBox
            {
                AccessibleName = "Tìm sản phẩm", Anchor = AnchorStyles.Left | AnchorStyles.Right
            };
            _storeSearch.KeyDown += (sender, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                    return;
                e.SuppressKeyPress = true;
                OpenStorePage(1);
            };
            filters.Controls.Add(_storeSearch, 1, 0);
            filters.Controls.Add(StoreButton("Tìm / làm mới", () => OpenStorePage(1), primary: true), 2, 0);
            _storeCategories = RetailControls.Choices();
            _storeCategories.AccessibleName = "Danh mục";
            _storeCategories.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _storeCategories.Items.Add(new Choice("", "Tất cả danh mục"));
            _storeCategories.SelectedIndex = 0;
            _storeCategories.SelectionChangeCommitted += (sender, e) => OpenStorePage(1);
            filters.Controls.Add(_storeCategories, 3, 0);
            layout.Controls.Add(filters, 0, 1);

            _storeCards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 16, 0, 0)
            };
            _storeCards.SizeChanged += (sender, e) => ResizeStoreCards();
            _storeCards.DpiChangedAfterParent += (sender, e) => ResizeStoreCards();
            layout.Controls.Add(_storeCards, 0, 2);

            var footer = new TableLayoutPanel
            {
                ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0)
            };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _storeCount = new Label { AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = StoreMuted };
            _storePager = new FlowLayoutPanel
            {
                AutoSize = true, WrapContents = false, Margin = new Padding(0), Visible = false
            };
            _storePrevious = StoreButton("Trang trước", () => OpenStorePage(_storePage - 1));
            _storeNext = StoreButton("Trang sau", () => OpenStorePage(_storePage + 1));
            _storePrevious.Enabled = _storeNext.Enabled = false;
            _storePageLabel = new Label
            {
                AutoSize = true, Text = "1 / 1", Anchor = AnchorStyles.Left, Margin = new Padding(8, 3, 8, 3)
            };
            _storePager.Controls.AddRange(new Control[] { _storePrevious, _storePageLabel, _storeNext });
            footer.Controls.Add(_storeCount, 0, 0);
            footer.Controls.Add(_storePager, 1, 0);
            layout.Controls.Add(footer, 0, 3);

            _storeTab.Controls.Add(layout);
            AddTab(_storeTab, () => LoadStore(_storePage, resetScroll: false));
        }

        private static Control BuildStoreHero()
        {
            var hero = new StoreSurface
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1,
                BackColor = StoreForest, Margin = new Padding(0, 0, 0, 12)
            };
            hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
            hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
            var copy = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0),
                Padding = new Padding(23, 12, 5, 14)
            };
            copy.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            copy.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var title = ProductLabel("Cửa hàng", StoreHeroFont, StoreCream);
            title.TextAlign = ContentAlignment.BottomLeft;
            copy.Controls.Add(title, 0, 0);
            copy.Controls.Add(new Label
            {
                Text = "Đặt hàng và thanh toán khi nhận", AutoSize = true,
                ForeColor = Color.FromArgb(217, 232, 217), Margin = new Padding(5, 5, 0, 4)
            }, 0, 1);
            hero.Controls.Add(copy, 0, 0);

            using (var stream = typeof(FrmRetail).Assembly.GetManifestResourceStream("RetailClient.StoreHero.png"))
            {
                if (stream != null)
                {
                    using (var source = Image.FromStream(stream))
                    {
                        var bitmap = new Bitmap(source);
                        var picture = new StorePicture
                        {
                            Dock = DockStyle.Fill, Margin = new Padding(0),
                            Image = bitmap, BackColor = StoreForest, FadeColor = StoreForest,
                            AccessibleName = "Ảnh đồ uống"
                        };
                        picture.Disposed += (sender, e) => bitmap.Dispose();
                        hero.Controls.Add(picture, 1, 0);
                    }
                }
            }
            return hero;
        }

        private void OpenStorePage(int page)
        {
            Run(() => LoadStore(page, resetScroll: true));
        }

        private async Task LoadStore(int page, bool resetScroll)
        {
            var category = Picked(_storeCategories);
            var categories = await RetailApi.Get("categories");
            _storeCategories.Items.Clear();
            _storeCategories.Items.Add(new Choice("", "Tất cả danh mục"));
            foreach (var row in Rows(categories["categories"]))
                _storeCategories.Items.Add(new Choice((string)row["slug"], (string)row["name"]));
            Select(_storeCategories, category);

            var filters = "&search=" + RetailApi.Query(_storeSearch.Text.Trim()) +
                "&category=" + RetailApi.Query(Picked(_storeCategories));
            var productRoute = "products?per_page=25" + filters + "&page=";
            var result = await RetailApi.Get(productRoute + page);
            var totalPages = Math.Max(1, (int)result["pagination"]["total_pages"]);
            if (page > totalPages)
            {
                page = totalPages;
                result = await RetailApi.Get(productRoute + page);
                totalPages = Math.Max(1, (int)result["pagination"]["total_pages"]);
            }

            _storePage = page;
            _storeCount.Text = (int)result["pagination"]["total"] + " sản phẩm";
            _storePageLabel.Text = page + " / " + totalPages;
            _storePrevious.Enabled = page > 1;
            _storeNext.Enabled = page < totalPages;
            _storePager.Visible = totalPages > 1;
            ShowStoreCards(result["products"], resetScroll);
        }

        private void ShowStoreCards(JToken products, bool resetScroll)
        {
            var scroll = _storeCards.AutoScrollPosition;
            if (!JToken.DeepEquals(_storeProducts, products))
            {
                _storeProducts = products;
                _storeCards.SuspendLayout();
                while (_storeCards.Controls.Count > 0)
                    _storeCards.Controls[0].Dispose();

                foreach (var product in Rows(products))
                    _storeCards.Controls.Add(CreateProductCard(product));
                if (_storeCards.Controls.Count == 0)
                    _storeCards.Controls.Add(new Label
                    {
                        Text = "Không tìm thấy sản phẩm.", AutoSize = true,
                        ForeColor = StoreMuted, Margin = new Padding(6, 18, 0, 0)
                    });

                ResizeStoreCards();
                _storeCards.ResumeLayout();
            }
            _storeCards.AutoScrollPosition = resetScroll ? Point.Empty : new Point(-scroll.X, -scroll.Y);
        }

        private void ResizeStoreCards()
        {
            int minimumCardWidth = _storeCards.LogicalToDeviceUnits(222);
            int gutter = _storeCards.LogicalToDeviceUnits(14);
            // Leave room for the scrollbar so adding a row never causes horizontal scrolling.
            int available = _storeCards.Width - SystemInformation.VerticalScrollBarWidth;
            int columns = Math.Max(1, Math.Min(4, available / (minimumCardWidth + gutter)));
            int width = Math.Max(1, available / columns - gutter);
            int imageHeight = Math.Max(_storeCards.LogicalToDeviceUnits(104),
                Math.Min(Math.Min(_storeCards.LogicalToDeviceUnits(250), width * 3 / 4),
                    _storeCards.ClientSize.Height - _storeCards.LogicalToDeviceUnits(146)));

            _storeCards.SuspendLayout();
            foreach (Control control in _storeCards.Controls)
                if (control is StoreSurface card)
                {
                    card.Width = width;
                    card.Height = imageHeight + _storeCards.LogicalToDeviceUnits(130);
                }
            _storeCards.ResumeLayout();
        }

        private Control CreateProductCard(JToken product)
        {
            int Scale(int value) => _storeCards.LogicalToDeviceUnits(value);
            var name = (string)product["name"];
            int id = (int)product["id"];
            var card = new StoreSurface
            {
                ColumnCount = 2, RowCount = 4, Width = Scale(250), Height = Scale(312), BackColor = Color.White,
                Margin = new Padding(0, 0, Scale(14), Scale(16)), Padding = new Padding(0, 0, 0, Scale(10))
            };
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(39)));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(35)));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(46)));

            var image = ProductImage(product);
            image.Cursor = Cursors.Hand;
            image.Click += (sender, e) => ShowProduct(id);
            card.Controls.Add(image, 0, 0);
            card.SetColumnSpan(image, 2);
            var title = ProductLabel(name, StoreNameFont, StoreInk);
            title.Margin = new Padding(Scale(13), Scale(5), Scale(13), 0);
            card.Controls.Add(title, 0, 1);
            card.SetColumnSpan(title, 2);
            var price = ProductLabel(ProductPrice(product), StorePriceFont, StoreGreen);
            price.Margin = new Padding(Scale(13), 0, 0, 0);
            card.Controls.Add(price, 0, 2);
            var availability = AvailabilityLabel(product, compact: true);
            availability.Margin = new Padding(0, Scale(5), Scale(13), Scale(5));
            card.Controls.Add(availability, 1, 2);

            var actions = new TableLayoutPanel
            {
                ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill,
                Margin = new Padding(Scale(13), Scale(8), Scale(13), 0)
            };
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            actions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var more = StoreButton("Chi tiết", () => ShowProduct(id));
            more.Dock = DockStyle.Fill;
            more.Margin = new Padding(0, 0, Scale(4), 0);
            more.Padding = new Padding(0);
            var add = StoreButton("Thêm vào giỏ", () => PutInCart(product), primary: true);
            add.Dock = DockStyle.Fill;
            add.Margin = new Padding(Scale(4), 0, 0, 0);
            add.Padding = new Padding(0);
            add.Enabled = (bool?)product["can_order"] == true;
            actions.Controls.Add(more, 0, 0);
            actions.Controls.Add(add, 1, 0);
            card.Controls.Add(actions, 0, 3);
            card.SetColumnSpan(actions, 2);
            return card;
        }

        private void ShowProduct(int id)
        {
            Run(async () =>
            {
                var response = await RetailApi.Get("products/" + id);
                var product = response["product"];
                var name = (string)product["name"];
                using (var detail = new Form
                {
                    Text = name, ClientSize = new Size(840, 448), MinimumSize = new Size(660, 380),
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
                    var add = StoreButton("Thêm vào giỏ", () => detail.DialogResult = DialogResult.OK, primary: true);
                    add.Enabled = (bool?)product["can_order"] == true;
                    var close = StoreButton("Đóng", detail.Close);
                    close.DialogResult = DialogResult.Cancel;
                    detail.CancelButton = close;
                    actions.Controls.AddRange(new Control[] { add, close });
                    info.Controls.Add(actions, 0, 4);
                    layout.Controls.Add(info, 1, 0);
                    detail.Controls.Add(layout);
                    detail.ActiveControl = close;
                    detail.AutoScaleDimensions = new SizeF(96F, 96F);
                    detail.AutoScaleMode = AutoScaleMode.Dpi;
                    detail.ResumeLayout(true);

                    if (detail.ShowDialog(this) == DialogResult.OK)
                        PutInCart(product);
                }
            });
        }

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
            return string.IsNullOrWhiteSpace((string)product["price"]) ? "Chưa có giá" : Amount(product["price"]);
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
            button.FlatAppearance.BorderColor = primary ? StoreGreen : StoreBorder;
            button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(35, 99, 75) : StoreAvailable;
            button.FlatAppearance.MouseDownBackColor = primary ? StoreForest : StoreImageBackground;
            button.Click += (sender, e) => action();
            button.EnabledChanged += (sender, e) =>
            {
                button.BackColor = button.Enabled ? (primary ? StoreGreen : Color.White) : StoreBackground;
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
                    target.Width = Math.Min(Width, (int)(Height * 2.6f));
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
