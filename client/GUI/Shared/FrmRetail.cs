using Newtonsoft.Json.Linq;
using RetailClient.Helpers;
using RetailClient.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal sealed partial class FrmRetail : Form
    {
        private readonly TabControl _tabs = new TabControl { Dock = DockStyle.Fill };
        private readonly ToolStripStatusLabel _status = new ToolStripStatusLabel();
        private readonly ToolStripStatusLabel _notice = new ToolStripStatusLabel();
        private readonly ToolStripStatusLabel _socketStatus = new ToolStripStatusLabel("Đang kết nối Socket");
        private readonly Dictionary<TabPage, Func<Task>> _loads = new Dictionary<TabPage, Func<Task>>();
        private readonly CancellationTokenSource _closing = new CancellationTokenSource();
        private readonly string _token = SessionManager.AccessToken;
        private bool _busy;
        private bool _refreshPending;
        private bool _realtimeConnected;
        private bool _allowClose;
        private bool _sessionEnding;
        private bool _staff;
        private bool _manager;

        internal FrmRetail()
        {
            var roles = SessionManager.CurrentUser.Roles ?? new List<string>();
            _manager = roles.Contains("retail_manager");
            _staff = _manager || roles.Contains("retail_staff");
            if (!_staff && !roles.Contains("retail_customer"))
                throw new InvalidOperationException("Tài khoản chưa được cấp vai trò cho cửa hàng.");

            SuspendLayout();
            Text = "Quản lý cửa hàng – " + SessionManager.CurrentUser.Username;
            Width = 1080;
            Height = 675;
            MinimumSize = new System.Drawing.Size(750, 450);
            StartPosition = FormStartPosition.CenterScreen;
            void Logout() => Run(async () =>
            {
                if (!ConfirmLeaving())
                    return;
                await new AuthService().LogoutAsync(_token);
                _allowClose = true;
                Close();
            });
            var statusBar = new StatusStrip();
            statusBar.Items.AddRange(new ToolStripItem[] { _status, _socketStatus, _notice });

            Control top;
            if (_staff)
            {
                var staffBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36 };
                RetailControls.Button(staffBar, "Đăng xuất", Logout);
                top = staffBar;
                BuildStaffTabs();
            }
            else
            {
                BuildCustomerTabs();
                top = BuildCustomerNavigation(Logout);
                statusBar.BackColor = StoreBackground;
                statusBar.ForeColor = StoreMuted;
            }
            Controls.AddRange(new Control[] { _tabs, top, statusBar });

            _tabs.SelectedIndexChanged += (sender, e) =>
            {
                if (!_staff)
                    UpdateCustomerNavigation();
                RefreshTab();
            };
            FormClosing += (sender, e) => e.Cancel = !_allowClose && !ConfirmLeaving();
            FormClosed += (sender, e) => _closing.Cancel();
            Shown += async (sender, e) =>
            {
                RefreshTab();
                var stopping = _closing.Token;
                await StoreSocket.WatchAsync(_token, SocketConnected, SocketChanged, SessionExpired, stopping);
                _closing.Dispose();
            };
            AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(true);
        }

        private void AddTab(TabPage tab, Func<Task> load)
        {
            _loads.Add(tab, load);
            _tabs.TabPages.Add(tab);
        }

        private void RefreshTab()
        {
            if (!_busy && _tabs.SelectedTab != null && _loads.TryGetValue(_tabs.SelectedTab, out var load))
                Run(load);
        }

        private async void Run(Func<Task> action)
        {
            if (_busy || IsDisposed || Disposing)
                return;
            _busy = true;
            _refreshPending = false;
            _tabs.Enabled = false;
            _status.Text = "Đang xử lý…";
            try
            {
                await action();
                if (!IsDisposed && _status.Text == "Đang xử lý…")
                    _status.Text = "Sẵn sàng";
            }
            catch (UnauthorizedAccessException)
            {
                SessionExpired();
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                {
                    _status.Text = "Thao tác chưa hoàn tất";
                    MessageBox.Show(this, ex.Message, "Cửa hàng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                _busy = false;
                if (!IsDisposed && !Disposing)
                {
                    _tabs.Enabled = true;
                    if (_refreshPending)
                    {
                        _refreshPending = false;
                        RefreshTab();
                    }
                }
            }
        }

        private void SocketConnected(bool connected)
        {
            if (IsDisposed || Disposing)
                return;
            _socketStatus.Text = connected ? "Socket đã kết nối" : "Socket gián đoạn, đang thử nối lại";
            if (connected && !_realtimeConnected && _tabs.SelectedTab != _profileTab)
                QueueRefresh();
            _realtimeConnected = connected;
        }

        private void SocketChanged(string types)
        {
            if (IsDisposed || Disposing)
                return;
            if (types.Contains("order_created") && _staff)
                _notice.Text = "Có đơn mới lúc " + DateTime.Now.ToString("HH:mm:ss");
            else if (types.Contains("order_updated"))
                _notice.Text = "Đơn hàng vừa cập nhật lúc " + DateTime.Now.ToString("HH:mm:ss");
            var tab = _tabs.SelectedTab;
            if (tab == _storeTab || tab == _products?.Tab || tab == _stock?.Tab ||
                tab == _dashboardTab || ((tab == _orders?.Tab) && types.Contains("order_")))
                QueueRefresh();
        }

        private void QueueRefresh()
        {
            if (_busy)
                _refreshPending = true;
            else
                RefreshTab();
        }

        private void SessionExpired()
        {
            if (IsDisposed || Disposing || _sessionEnding)
                return;
            _sessionEnding = true;
            _allowClose = true;
            MessageBox.Show(this, "Phiên đăng nhập đã hết hạn hoặc đã bị thu hồi.");
            Close();
        }

        private bool ConfirmLeaving()
        {
            return _pendingOrder == null || MessageBox.Show(this,
                "Kết quả đặt hàng chưa rõ. Sau khi thoát, hãy kiểm tra mục Đơn của tôi trước khi đặt lại.",
                "Thoát", MessageBoxButtons.YesNo) == DialogResult.Yes;
        }

        private static IEnumerable<JToken> Rows(JToken rows)
        {
            return rows as JArray ?? new JArray();
        }

        private static string Amount(JToken value)
        {
            return RetailApi.Money(value).ToString("#,0.##");
        }

        private static string DisplayDate(JToken value)
        {
            if (value?.Type == JTokenType.Date)
                return ((DateTimeOffset)value).ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm");
            DateTimeOffset time;
            return DateTimeOffset.TryParse((string)value, out time)
                ? time.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm")
                : "";
        }

        private static string StatusName(string status)
        {
            switch (status)
            {
                case "pending": return "Chờ xác nhận";
                case "on-hold": return "Đã xác nhận";
                case "processing": return "Đang giao";
                case "completed": return "Hoàn thành";
                case "cancelled": return "Đã hủy";
                default: return status;
            }
        }

        private sealed class Choice
        {
            internal readonly string Value;
            private readonly string _text;
            internal Choice(string value, string text) { Value = value; _text = text; }
            public override string ToString() { return _text; }
        }

        private static string Picked(ComboBox combo)
        {
            return (combo.SelectedItem as Choice)?.Value ?? "";
        }

        private static void Select(ComboBox combo, string value)
        {
            foreach (Choice choice in combo.Items)
            {
                if (choice.Value != value)
                    continue;
                combo.SelectedItem = choice;
                return;
            }
            if (combo.Items.Count > 0)
                combo.SelectedIndex = 0;
        }
    }
}
