using System;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using RetailClient.DTO;
using RetailClient.Services;

namespace RetailClient.GUI.Auth
{
    public partial class FrmRegister : Form
    {
        private readonly AuthService _authService =
            new AuthService();

        public FrmRegister()
        {
            InitializeComponent();
            AuthLayout.Build(this, "Tạo tài khoản", "Đăng ký để mua sắm và theo dõi đơn hàng.", btnRegister, "Đăng ký",
                lnkLogin, null, ("Tên đăng nhập", txtUsername), ("Email", txtEmail),
                ("Mật khẩu", txtPassword), ("Nhập lại mật khẩu", txtConfirmPassword));
        }

        private async void btnRegister_Click(
            object sender,
            EventArgs e)
        {
            // Validate input
            string username = txtUsername.Text.Trim();
            string email = txtEmail.Text.Trim();
            string password = txtPassword.Text;
            string confirm = txtConfirmPassword.Text;

            if (string.IsNullOrWhiteSpace(username) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password) ||
                string.IsNullOrWhiteSpace(confirm))
            {
                AuthLayout.Error(this, "Vui lòng nhập đầy đủ thông tin.");
                return;
            }

            // Validate email format
            if (!Regex.IsMatch(email,
                @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                AuthLayout.Error(this, "Địa chỉ email không hợp lệ.");
                return;
            }

            if (System.Text.Encoding.UTF8.GetByteCount(password) < 8)
            {
                AuthLayout.Error(this, "Mật khẩu phải có ít nhất 8 byte UTF-8.");
                return;
            }

            if (password != confirm)
            {
                AuthLayout.Error(this, "Xác nhận mật khẩu không trùng khớp.");
                return;
            }

            btnRegister.Enabled = false;

            try
            {
                var request = new RegisterRequest
                {
                    Username = username,
                    Email = email,
                    Password = password
                };

                var result = await _authService.RegisterAsync(request);

                MessageBox.Show(
                    "Đăng ký thành công! Vui lòng đăng nhập.",
                    "Thành công",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                this.Close();
            }
            catch (TaskCanceledException)
            {
                MessageBox.Show(
                    "Máy chủ không phản hồi trong thời gian chờ " +
                    RetailApi.Http.Timeout.TotalSeconds.ToString("0") + " giây. " +
                    "Kiểm tra Apache và MySQL trong Laragon.\n\n" +
                    "API: " + RetailApi.Http.BaseAddress + "\n\n" +
                    "Tài khoản có thể đã được tạo. Hãy thử đăng nhập trước khi đăng ký lại.",
                    "Đăng ký quá thời gian chờ",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            catch (HttpRequestException)
            {
                MessageBox.Show(
                    "Không kết nối được máy chủ. Kiểm tra Apache, MySQL trong Laragon " +
                    "và địa chỉ API.\n\nAPI: " + RetailApi.Http.BaseAddress,
                    "Lỗi kết nối",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Đăng ký thất bại",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                btnRegister.Enabled = true;
            }
        }

        private void lnkLogin_LinkClicked(
            object sender,
            LinkLabelLinkClickedEventArgs e)
        {
            this.Close();
        }
    }
}
