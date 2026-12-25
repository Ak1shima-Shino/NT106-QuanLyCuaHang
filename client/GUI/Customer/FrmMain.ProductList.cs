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

        private void BuildStoreTab()
        {
            _storeTab = new TabPage("Cửa hàng") { BackColor = StoreBackground };
            var layout = new TableLayoutPanel
            {
                ColumnCount = 1, RowCount = 5, Dock = DockStyle.Fill,
                Font = StoreFont, ForeColor = StoreInk, Padding = new Padding(24, 12, 24, 8)
            };
            var heroRow = new RowStyle(SizeType.Absolute, 146);
            layout.RowStyles.Add(heroRow);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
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
            _storeSearch.Font = Ui.Heading;
            _storeSearch.BorderStyle = BorderStyle.FixedSingle;
            filters.Controls.Add(_storeSearch, 1, 0);
            filters.Controls.Add(StoreButton("Tìm kiếm", () => OpenStorePage(1), primary: true), 2, 0);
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
                FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 9, 0, 0)
            };
            _storeCards.SizeChanged += (sender, e) => ResizeStoreCards();
            _storeCards.DpiChangedAfterParent += (sender, e) => ResizeStoreCards();
            _chips = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 7, 0, 0) };
            layout.Controls.Add(_chips, 0, 2);
            layout.Controls.Add(_storeCards, 0, 3);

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
            layout.Controls.Add(footer, 0, 4);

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
            var title = ProductLabel("Hôm nay bạn chọn gì?", StoreHeroFont, StoreCream);
            title.TextAlign = ContentAlignment.BottomLeft;
            copy.Controls.Add(title, 0, 0);
            copy.Controls.Add(new Label
            {
                Text = "Chọn món yêu thích và thanh toán khi nhận hàng.", AutoSize = true,
                ForeColor = Color.FromArgb(217, 232, 217), Margin = new Padding(5, 5, 0, 4)
            }, 0, 1);
            hero.Controls.Add(copy, 0, 0);

            using (var stream = typeof(FrmMain).Assembly.GetManifestResourceStream("RetailClient.StoreHero.png"))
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

        private FlowLayoutPanel _chips;

        private void ShowCategories()
        {
            _chips.SuspendLayout();
            while (_chips.Controls.Count > 0) _chips.Controls[0].Dispose();
            foreach (Choice choice in _storeCategories.Items.Cast<Choice>().Take(5))
            {
                var chip = StoreButton(choice.Value == "" ? "Tất cả" : choice.ToString(), () =>
                {
                    _storeCategories.SelectedItem = choice;
                    OpenStorePage(1);
                }, choice == _storeCategories.SelectedItem);
                chip.Padding = new Padding(10, 1, 10, 1);
                chip.Margin = new Padding(0, 2, 8, 2);
                chip.MaximumSize = new Size(_chips.LogicalToDeviceUnits(132), 0);
                chip.AutoEllipsis = true;
                _chips.Controls.Add(chip);
            }
            _chips.ResumeLayout();
        }

        private void OpenStorePage(int page)
        {
            Run(() => LoadStore(page, resetScroll: true));
        }

        private async Task LoadStore(int page, bool resetScroll)
        {
            if (_storeProducts == null && _storeCards.Controls.Count == 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    var skeleton = new StoreSurface { BackColor = Color.White, Margin = new Padding(0, 0, 14, 16) };
                    skeleton.Paint += (s, e) =>
                    {
                        int w = skeleton.Width, h = skeleton.Height;
                        using (var fill = new SolidBrush(StoreImageBackground))
                        {
                            e.Graphics.FillRectangle(fill, 0, 0, w, h * 2 / 3);
                            e.Graphics.FillRectangle(fill, 14, h * 2 / 3 + 18, w * 2 / 3, 16);
                            e.Graphics.FillRectangle(fill, 14, h * 2 / 3 + 48, w / 3, 11);
                        }
                    };
                    _storeCards.Controls.Add(skeleton);
                }
                ResizeStoreCards();
            }
            try { await FetchStore(page, resetScroll); }
            finally
            {
                if (_storeProducts == null && !_storeCards.IsDisposed)
                    while (_storeCards.Controls.Count > 0) _storeCards.Controls[0].Dispose();
            }
        }

        private async Task FetchStore(int page, bool resetScroll)
        {
            var category = Picked(_storeCategories);
            var categories = await RetailApi.Get("categories");
            _storeCategories.Items.Clear();
            _storeCategories.Items.Add(new Choice("", "Tất cả danh mục"));
            foreach (var row in Rows(categories["categories"]))
                _storeCategories.Items.Add(new Choice((string)row["slug"], (string)row["name"]));
            Select(_storeCategories, category);
            ShowCategories();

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
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(39)));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(35)));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(46)));

            var image = ProductImage(product);
            image.Cursor = Cursors.Hand;
            image.Click += (sender, e) => ShowProduct(id);
            image.MouseEnter += (s, e) => card.BackColor = Color.FromArgb(246, 252, 245);
            image.MouseLeave += (s, e) => card.BackColor = Color.White;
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
    }
}
