using Newtonsoft.Json.Linq;
using RetailClient.Services;
using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal sealed partial class FrmMain
    {
        private TabPage _profileTab;
        private TextBox _profileName;
        private TextBox _profilePhone;
        private TextBox _profileAddress;
        private Label _profileEmail;
        private void BuildProfileTab()
        {
            _profileTab = new TabPage("Tài khoản") { BackColor = StoreBackground, Padding = new Padding(24), AutoScroll = true };
            var fields = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true,
                ColumnCount = 2, Padding = new Padding(26), BackColor = Color.White };
            var heading = Ui.Label("Thông tin nhận hàng", Ui.Title, StoreForest);
            heading.Margin = new Padding(0, 0, 0, 21);
            fields.Controls.Add(heading, 0, fields.RowCount++);
            fields.SetColumnSpan(heading, 2);
            Ui.Round(fields, 14);
            _profileName = RetailControls.TextField();
            _profilePhone = RetailControls.TextField();
            _profileAddress = RetailControls.TextField();
            _profileEmail = new Label { AutoSize = true };
            RetailControls.Field(fields, "Email", _profileEmail);
            RetailControls.Field(fields, "Họ tên", _profileName);
            RetailControls.Field(fields, "Điện thoại", _profilePhone);
            RetailControls.Field(fields, "Địa chỉ", _profileAddress);
            var actions = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(4, 12, 0, 5) };
            RetailControls.Button(actions, "Lưu hồ sơ", () => Run(SaveProfile));
            RetailControls.Button(actions, "Làm mới", RefreshTab);
            fields.Controls.Add(actions, 1, fields.RowCount++);
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 144));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (var box in new[] { _profileName, _profilePhone, _profileAddress })
            {
                box.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                box.Font = Ui.Heading;
                box.MaximumSize = new Size(540, 52);
            }
            _profileTab.Controls.Add(fields);
            AddTab(_profileTab, LoadProfile);
        }

        private async Task LoadProfile()
        {
            SetProfile((await RetailApi.Get("profile"))["profile"]);
        }

        private async Task SaveProfile()
        {
            var result = await RetailApi.Post("profile", new
            {
                name = _profileName.Text, phone = _profilePhone.Text, address = _profileAddress.Text
            });
            SetProfile(result["profile"]);
            Notify("Đã lưu thông tin nhận hàng");
        }

        private void SetProfile(JToken profile)
        {
            _profileName.Text = (string)profile["name"];
            _profilePhone.Text = (string)profile["phone"];
            _profileAddress.Text = (string)profile["address"];
            _profileEmail.Text = (string)profile["email"];
        }
    }
}
