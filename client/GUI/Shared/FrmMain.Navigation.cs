using RetailClient.Helpers;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal sealed partial class FrmMain
    {
        private readonly Dictionary<TabPage, Button> _links = new Dictionary<TabPage, Button>();
        private readonly Label _pageTitle = Ui.Label("", Ui.Title, Ui.Ink);
        private readonly Timer _toastTimer = new Timer { Interval = 3800 };
        private Label _toast;

        private void Notify(string message)
        {
            _notice.Text = message;
            if (_toast == null)
            {
                _toast = Ui.Label("", Ui.Strong, Color.White);
                _toast.BackColor = Ui.Teal;
                _toast.Padding = new Padding(18, 13, 18, 13);
                _toast.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
                _toast.Click += (s, e) => _toast.Hide();
                _toastTimer.Tick += (s, e) => { _toastTimer.Stop(); _toast.Hide(); };
                Disposed += (s, e) => _toastTimer.Dispose();
                Controls.Add(_toast);
                Ui.Round(_toast);
            }
            _toast.Text = message;
            _toast.Location = new Point(ClientSize.Width - _toast.Width - 28, ClientSize.Height - _toast.Height - 48);
            _toast.BringToFront();
            _toast.Show();
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private Control StaffHeader()
        {
            var header = new Panel { Dock = DockStyle.Top, Height = 76 };
            _pageTitle.Location = new Point(21, 21);
            var user = Ui.Label(SessionManager.CurrentUser.Username + "     /     " + (_manager ? "Quản lý" : "Nhân viên"),
                Ui.Strong, Ui.Muted);
            user.Dock = DockStyle.Right;
            user.AutoSize = false;
            user.Width = 240;
            user.AutoEllipsis = true;
            user.TextAlign = ContentAlignment.MiddleRight;
            user.Padding = new Padding(0, 0, 24, 0);
            header.Controls.AddRange(new Control[] { user, _pageTitle });
            return header;
        }

        private Control StaffSidebar(Action logout)
        {
            var rail = new Panel { Dock = DockStyle.Left, Width = 216, BackColor = Ui.Navy };
            var menu = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var home = new Panel { Dock = DockStyle.Top, Height = 92 };
            var logo = new Brand { Location = new Point(21, 22), ForeColor = Color.FromArgb(125, 235, 201) };
            var collapse = Ui.Action("\uE700", () => { });
            collapse.AutoSize = false;
            collapse.Font = Ui.Symbol;
            collapse.Padding = Padding.Empty;
            collapse.Bounds = new Rectangle(165, 30, 34, 34);
            collapse.AccessibleName = "Thu gọn hoặc mở rộng menu";
            home.Controls.AddRange(new Control[] { logo, collapse });
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 72 };
            var hint = new ToolTip();
            rail.Disposed += (s, e) => hint.Dispose();
            var entries = new List<Button>();
            Button Item(Control parent, string text, string glyph, Action action)
            {
                var button = Ui.Action(text, action);
                button.AutoSize = false;
                button.AccessibleName = text;
                button.ForeColor = Color.FromArgb(206, 221, 232);
                button.FlatAppearance.MouseOverBackColor = Color.FromArgb(38, 65, 83);
                button.FlatAppearance.MouseDownBackColor = Ui.Teal;
                button.BackColor = Ui.Navy;
                button.TextAlign = ContentAlignment.MiddleLeft;
                button.Padding = new Padding(45, 0, 0, 0);
                button.Bounds = new Rectangle(12, parent == menu ? 4 + 52 * entries.Count : 7, 192, 44);
                button.Paint += (s, e) => Ui.DrawText(e.Graphics, new Rectangle(0, 0, button.LogicalToDeviceUnits(46), button.Height),
                    glyph, Ui.Symbol, button.ForeColor, TextFormatFlags.HorizontalCenter);
                hint.SetToolTip(button, text);
                parent.Controls.Add(button);
                entries.Add(button);
                return button;
            }
            void Add(TabPage page, string name, string glyph)
            {
                _links[page] = Item(menu, name, glyph, () => { if (!_busy) _tabs.SelectedTab = page; });
            }
            if (_manager) Add(_dashboardTab, "Tổng quan", "\uE80F");
            Add(_orders.Tab, "Đơn hàng", "\uE7BF");
            Add(_products.Tab, "Sản phẩm", "\uE719");
            Add(_categories.Tab, "Danh mục", "\uE8FD");
            Add(_stock.Tab, "Kho hàng", "\uE7B8");
            Add(_customers.Tab, "Khách hàng", "\uE716");
            if (_manager) Add(_employees.Tab, "Nhân viên", "\uE77B");
            Item(bottom, "Đăng xuất", "\uE8AC", logout);
            collapse.BackColor = Ui.Navy;
            collapse.ForeColor = Color.White;
            collapse.FlatAppearance.MouseOverBackColor = Color.FromArgb(38, 65, 83);
            rail.Controls.AddRange(new Control[] { menu, home, bottom });
            bool compact = false;
            void SetCompact(bool value)
            {
                compact = value;
                rail.Width = rail.LogicalToDeviceUnits(value ? 72 : 216);
                logo.Visible = !value;
                collapse.Left = rail.LogicalToDeviceUnits(value ? 18 : 165);
                foreach (var b in entries)
                {
                    b.Text = value ? "" : b.AccessibleName;
                    b.Width = rail.LogicalToDeviceUnits(value ? 46 : 192);
                }
            }
            collapse.Click += (s, e) => SetCompact(!compact);
            SizeChanged += (s, e) =>
            {
                if (WindowState != FormWindowState.Minimized && Width < LogicalToDeviceUnits(1020) && !compact)
                    SetCompact(true);
            };
            UpdateSidebar();
            return rail;
        }

        private void UpdateSidebar()
        {
            foreach (var entry in _links)
            {
                bool selected = entry.Key == _tabs.SelectedTab;
                entry.Value.BackColor = selected ? Ui.Teal : Ui.Navy;
                entry.Value.ForeColor = selected ? Color.White : Color.FromArgb(197, 214, 226);
                if (selected) _pageTitle.Text = entry.Value.AccessibleName;
            }
        }
    }
}
