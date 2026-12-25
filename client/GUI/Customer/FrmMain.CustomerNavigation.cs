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
        private readonly Dictionary<TabPage, Button> _customerNavigation = new Dictionary<TabPage, Button>();

        private Control BuildCustomerNavigation(Action logout)
        {
            _tabs.Appearance = TabAppearance.FlatButtons;
            _tabs.SizeMode = TabSizeMode.Fixed;
            _tabs.ItemSize = new Size(0, 1);
            _tabs.TabStop = false;

            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 70, ColumnCount = 2, RowCount = 1,
                BackColor = Color.White, Font = StoreNavFont, Padding = new Padding(18, 6, 18, 6)
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var links = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0)
            };
            var brand = new Brand { Margin = new Padding(0, 5, 16, 0), Width = 135 };
            links.Controls.Add(brand);
            header.SizeChanged += (s, e) => brand.Visible = header.Width > header.LogicalToDeviceUnits(970);
            foreach (TabPage page in _tabs.TabPages)
            {
                var link = StoreButton(page.Text, () =>
                {
                    if (!_busy)
                        _tabs.SelectedTab = page;
                });
                link.Margin = new Padding(2, 9, 6, 2);
                link.Padding = new Padding(9, 5, 9, 5);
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
                entry.Value.BackColor = selected ? StoreGreen : Color.White;
                entry.Value.ForeColor = selected ? Color.White : StoreMuted;
                entry.Value.FlatAppearance.BorderSize = 0;
                entry.Value.FlatAppearance.MouseOverBackColor = selected ? StoreForest : StoreAvailable;
                entry.Value.AccessibleDescription = selected ? "Mục đang mở" : "";
            }

            if (_cartTab != null && _customerNavigation.TryGetValue(_cartTab, out var cartLink))
            {
                int quantity = _cart.Values.Sum(item => item.Quantity);
                cartLink.Text = quantity > 0 ? "Giỏ hàng (" + quantity + ")" : "Giỏ hàng";
            }
        }

        private void BuildCustomerTabs()
        {
            BuildStoreTab();

            BuildCartTab();

            BuildOrderTab();
            BuildProfileTab();
        }
    }
}
