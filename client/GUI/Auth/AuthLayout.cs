using RetailClient.GUI.Shared;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RetailClient.GUI.Auth
{
    internal static class AuthLayout
    {
        internal static void Build(Form form, string title, string intro, Button submit, string action,
            Control back, Control other, params (string Label, TextBox Box)[] fields)
        {
            form.SuspendLayout();
            form.AutoScaleMode = AutoScaleMode.None;
            form.Text = "Retail   /   " + title;
            form.BackColor = Color.White;
            form.Font = Ui.Body;
            form.StartPosition = FormStartPosition.CenterScreen;
            form.MinimumSize = new Size(630, 470);
            form.ClientSize = new Size(1000, 640);
            foreach (Control c in form.Controls)
                if (c is Label && !(c is LinkLabel)) c.Hide();

            var art = new Canvas { Dock = DockStyle.Left, BackColor = Color.FromArgb(6, 30, 22) };
            var right = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            form.Controls.Add(right);
            form.Controls.Add(art);
            using (var stream = typeof(AuthLayout).Assembly.GetManifestResourceStream("RetailClient.StoreHero.png"))
            using (var image = Image.FromStream(stream))
            {
                var photo = new Bitmap(image);
                art.Disposed += (s, e) => photo.Dispose();
                art.Paint += (s, e) =>
                {
                    if (art.Width < 2 || art.Height < 2) return;
                    var g = e.Graphics;
                    float scale = Math.Max((float)art.Width / photo.Width, (float)art.Height / photo.Height);
                    float w = art.Width / scale, h = art.Height / scale;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(photo, art.ClientRectangle,
                        new RectangleF((photo.Width - w) * .72f, (photo.Height - h) / 2, w, h), GraphicsUnit.Pixel);
                    int band = art.Height / 3;
                    var rect = new Rectangle(0, art.Height - band, art.Width, band);
                    using (var fade = new LinearGradientBrush(rect, Color.FromArgb(0, 4, 26, 19),
                        Color.FromArgb(245, 4, 26, 19), 90f))
                        g.FillRectangle(fade, rect);
                    Ui.DrawText(g, new Rectangle(30, art.Height - art.LogicalToDeviceUnits(80), art.Width - 50,
                        art.LogicalToDeviceUnits(44)), "R E T A I L     /     N T 1 0 6", Ui.Strong, Color.Honeydew);
                };
            }
            var stack = new Panel { Width = 360, Height = 266 + fields.Length * 79 };
            right.Controls.Add(stack);
            stack.Controls.Add(new Brand { Location = new Point(0, 0), TabStop = false });
            var heading = Ui.Label(title, Ui.Title, Ui.Ink);
            heading.Location = new Point(0, 60);
            var subtitle = Ui.Label(intro, Ui.Body, Ui.Muted);
            subtitle.Location = new Point(1, 100);
            stack.Controls.AddRange(new Control[] { heading, subtitle });
            int y = 142, tab = 0;
            foreach (var field in fields)
            {
                var label = Ui.Label(field.Label, Ui.Strong, Ui.Ink);
                label.Location = new Point(0, y);
                var input = new Canvas { Bounds = new Rectangle(0, y + 26, 360, 43),
                    BackColor = Color.FromArgb(244, 248, 245), TabIndex = tab++ };
                stack.Controls.AddRange(new Control[] { label, input });
                var box = field.Box;
                box.AccessibleName = field.Label;
                box.TabIndex = 0;
                box.BorderStyle = BorderStyle.None;
                box.Font = new Font("Segoe UI", 11);
                box.ForeColor = Ui.Ink;
                box.BackColor = input.BackColor;
                box.Bounds = new Rectangle(40, 10, 265, 26);
                input.Controls.Add(box);
                Ui.Round(input);
                var icon = Ui.Label(box.UseSystemPasswordChar ? "\uE72E" :
                    box.Name == "txtEmail" ? "\uE715" : box.Name == "txtResetKey" ? "\uE8D7" : "\uE77B", Ui.Symbol, Ui.Muted);
                icon.Location = new Point(10, 13);
                input.Controls.Add(icon);
                input.Click += (s, e) => box.Focus();
                box.Enter += (s, e) => input.Invalidate();
                box.Leave += (s, e) => input.Invalidate();
                input.Paint += (s, e) =>
                {
                    var r = input.ClientRectangle;
                    r.Inflate(-1, -1);
                    using (var path = Ui.Shape(r, input.LogicalToDeviceUnits(9)))
                    using (var pen = new Pen(box.Focused ? Ui.Teal : Ui.Line, box.Focused ? 2 : 1))
                    {
                        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        e.Graphics.DrawPath(pen, path);
                    }
                };
                if (box.UseSystemPasswordChar)
                {
                    var eye = Ui.Action("\uE890", () => box.UseSystemPasswordChar = !box.UseSystemPasswordChar);
                    eye.AutoSize = false;
                    eye.Font = Ui.Symbol;
                    eye.Padding = Padding.Empty;
                    eye.BackColor = input.BackColor;
                    eye.Bounds = new Rectangle(315, 4, 38, 35);
                    eye.AccessibleName = "Hiện mật khẩu";
                    eye.Click += (s, e) =>
                    {
                        eye.Text = box.UseSystemPasswordChar ? "\uE890" : "\uED1A";
                        eye.AccessibleName = box.UseSystemPasswordChar ? "Hiện mật khẩu" : "Ẩn mật khẩu";
                    };
                    input.Controls.Add(eye);
                }
                y += 79;
            }
            var error = Ui.Label("", Ui.Small, Ui.Rust);
            error.Name = "inputError";
            error.Location = new Point(0, y - 4);
            stack.Controls.Add(error);
            foreach (var field in fields) field.Box.TextChanged += (s, e) => error.Text = "";
            submit.TabIndex = tab++;
            Ui.Style(submit, true);
            submit.Text = action;
            submit.Bounds = new Rectangle(0, y + 23, 360, 46);
            submit.EnabledChanged += (s, e) => submit.Text = submit.Enabled ? action : "Đang xử lý…";
            stack.Controls.Add(submit);
            form.AcceptButton = submit;
            foreach (var link in new[] { back, other })
            {
                if (link == null) continue;
                link.TabIndex = tab++;
                if (link is LinkLabel l)
                {
                    l.LinkColor = Ui.Teal;
                    l.LinkBehavior = LinkBehavior.HoverUnderline;
                    l.TextAlign = ContentAlignment.MiddleCenter;
                }
                if (link is Button b)
                {
                    Ui.Style(b);
                    b.BackColor = Color.White;
                    b.ForeColor = Ui.Teal;
                }
                link.AutoSize = false;
                link.Font = Ui.Strong;
                link.Bounds = new Rectangle(link == back ? 0 : 185, y + 79, other == null ? 360 : 175, 36);
                stack.Controls.Add(link);
            }
            void Fit(object sender, EventArgs args)
            {
                art.Visible = form.ClientSize.Width >= form.LogicalToDeviceUnits(805);
                art.Width = Math.Max(1, form.ClientSize.Width / 2);
                stack.Location = new Point(Math.Max(0, (right.ClientSize.Width - stack.Width) / 2),
                    Math.Max(0, (right.ClientSize.Height - stack.Height) / 2));
            }
            form.SizeChanged += Fit;
            form.Shown += (s, e) => { Fit(s, e); fields[0].Box.Focus(); };
            form.AutoScaleDimensions = new SizeF(96, 96);
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.ResumeLayout(true);
            Fit(null, EventArgs.Empty);
        }

        internal static void Error(Form form, string text)
        {
            form.Controls.Find("inputError", true)[0].Text = text;
        }
    }
}
