using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal static class Ui
    {
        internal static readonly Color Ink = Color.FromArgb(23, 41, 59);
        internal static readonly Color Muted = Color.FromArgb(85, 105, 120);
        internal static readonly Color Paper = Color.FromArgb(242, 246, 249);
        internal static readonly Color Line = Color.FromArgb(222, 231, 235);
        internal static readonly Color Navy = Color.FromArgb(17, 36, 54);
        internal static readonly Color Teal = Color.FromArgb(0, 115, 97);
        internal static readonly Color Mint = Color.FromArgb(222, 245, 237);
        internal static readonly Color Rust = Color.FromArgb(176, 60, 47);
        internal static readonly Font Body = new Font("Segoe UI", 10);
        internal static readonly Font Strong = new Font("Segoe UI Semibold", 10);
        internal static readonly Font Small = new Font("Segoe UI", 9);
        internal static readonly Font Title = new Font("Segoe UI Semibold", 18);
        internal static readonly Font Heading = new Font("Segoe UI Semibold", 12);
        internal static readonly Font Symbol = new Font("Segoe MDL2 Assets", 12);

        internal static GraphicsPath Shape(Rectangle r, int radius)
        {
            int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            var path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static void Round(Control c, int radius = 9)
        {
            void Resize(object sender, EventArgs args)
            {
                if (c.Width < 2 || c.Height < 2) return;
                using (var path = Shape(c.ClientRectangle, c.LogicalToDeviceUnits(radius)))
                    c.Region = new Region(path);
            }
            c.SizeChanged += Resize;
            Resize(c, EventArgs.Empty);
        }

        internal static Label Label(string text, Font font, Color color)
        {
            return new Label { Text = text, Font = font, ForeColor = color, AutoSize = true,
                Anchor = AnchorStyles.Left, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
        }

        internal static void Style(Button b, bool primary = false)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.Font = Strong;
            b.FlatAppearance.BorderSize = 0;
            b.Cursor = Cursors.Hand;
            b.BackColor = primary ? Teal : Color.FromArgb(232, 240, 244);
            b.ForeColor = primary ? Color.White : Ink;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(0, 93, 80) : Color.FromArgb(203, 225, 225);
            b.FlatAppearance.MouseDownBackColor = primary ? Navy : Color.FromArgb(191, 216, 216);
            Round(b);
        }

        internal static Button Action(string text, Action click, bool primary = false)
        {
            var b = new Button { Text = text, AutoSize = true, Padding = new Padding(10, 4, 10, 4),
                Margin = new Padding(3, 2, 5, 2), UseMnemonic = false };
            Style(b, primary);
            b.Click += (s, e) => click();
            return b;
        }

        internal static Panel Card(int padding = 16)
        {
            var card = new Panel { BackColor = Color.White, Padding = new Padding(padding), Dock = DockStyle.Fill };
            Round(card, 14);
            return card;
        }

        internal static void DrawText(Graphics g, Rectangle rect, string text, Font font, Color color,
            TextFormatFlags alignment = TextFormatFlags.Left)
        {
            TextRenderer.DrawText(g, text, font, rect, color, alignment | TextFormatFlags.NoPrefix |
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class Brand : Control
    {
        internal Brand()
        {
            Size = new Size(155, 46);
            DoubleBuffered = true;
            ForeColor = Ui.Teal;
            AccessibleName = "Retail";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var state = g.Save();
            g.TranslateTransform(1, Height / 2f);
            g.ScaleTransform(Height / 46f, Height / 46f);
            using (var brush = new SolidBrush(ForeColor))
            {
                g.TranslateTransform(19, 0);
                for (int i = 0; i < 8; i++)
                {
                    g.FillEllipse(brush, -3.2f, -18, 6.4f, 13);
                    g.RotateTransform(45);
                }
            }
            g.Restore(state);
            Ui.DrawText(g, new Rectangle(Height, 0, Width - Height, Height), "Retail", Ui.Title, ForeColor);
        }
    }

    internal sealed class Canvas : Panel
    {
        internal Canvas() { DoubleBuffered = true; ResizeRedraw = true; }
    }
}
