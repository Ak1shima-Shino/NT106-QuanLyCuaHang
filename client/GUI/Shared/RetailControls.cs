using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal static class RetailControls
    {
        internal static DataGridView Grid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersVisible = false,
                BackgroundColor = Color.White, BorderStyle = BorderStyle.None, Font = Ui.Body,
                EnableHeadersVisualStyles = false, GridColor = Ui.Line,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                AllowUserToResizeRows = false
            };
            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                Font = Ui.Strong, ForeColor = Ui.Muted, BackColor = Ui.Paper,
                SelectionBackColor = Ui.Paper, SelectionForeColor = Ui.Muted, Padding = new Padding(8, 0, 0, 0)
            };
            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                ForeColor = Ui.Ink, BackColor = Color.White, SelectionBackColor = Ui.Mint,
                SelectionForeColor = Ui.Ink, Padding = new Padding(8, 0, 0, 0)
            };
            grid.ColumnHeadersHeight = grid.LogicalToDeviceUnits(43);
            grid.RowTemplate.Height = grid.LogicalToDeviceUnits(52);
            grid.CellPainting += PaintBadge;
            grid.Paint += (s, e) =>
            {
                if (grid.Rows.Count == 0 && grid.Height > 110)
                    Ui.DrawText(e.Graphics, grid.ClientRectangle, "Chưa có dữ liệu", Ui.Body, Ui.Muted, TextFormatFlags.HorizontalCenter);
            };
            return grid;
        }

        private static void PaintBadge(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.Value == null) return;
            var grid = (DataGridView)sender;
            var title = grid.Columns[e.ColumnIndex].HeaderText;
            string text = e.Value.ToString();
            var ink = Ui.Teal;
            var surface = Ui.Mint;
            if (title == "Họ tên" && !string.IsNullOrWhiteSpace(text))
            {
                e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Border);
                int size = grid.LogicalToDeviceUnits(29);
                var avatar = new Rectangle(e.CellBounds.Left + 5, e.CellBounds.Top + (e.CellBounds.Height - size) / 2, size, size);
                using (var brush = new SolidBrush(Color.FromArgb(217, 232, 249))) e.Graphics.FillEllipse(brush, avatar);
                Ui.DrawText(e.Graphics, avatar, text.Trim().Substring(0, 1).ToUpper(), Ui.Strong, Ui.Ink, TextFormatFlags.HorizontalCenter);
                Ui.DrawText(e.Graphics, new Rectangle(avatar.Right + 3, e.CellBounds.Y, e.CellBounds.Width - size - 10,
                    e.CellBounds.Height), text, Ui.Body, Ui.Ink);
                e.Handled = true;
                return;
            }
            if (title == "Tồn kho")
            {
                if (!int.TryParse(text, out int stock)) return;
                if (stock <= 0) text = "Hết hàng";
                else if (stock <= 5) text += "  ·  Sắp hết";
            }
            else if (title != "Trạng thái") return;
            if (text == "Đã khóa" || text == "Ngừng bán" || text == "Đã hủy" || text == "Hết hàng")
            { ink = Ui.Rust; surface = Color.FromArgb(255, 233, 229); }
            else if (text.Contains("Sắp hết") || text == "Chờ xác nhận")
            { ink = Color.FromArgb(143, 82, 8); surface = Color.FromArgb(255, 241, 203); }
            else if (text == "Đang giao" || text == "Đã xác nhận")
            { ink = Color.FromArgb(33, 94, 176); surface = Color.FromArgb(228, 239, 255); }
            e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Border);
            int h = grid.LogicalToDeviceUnits(26);
            int width = Math.Min(e.CellBounds.Width - 10, TextRenderer.MeasureText(text, Ui.Small).Width + 17);
            var rect = new Rectangle(e.CellBounds.X + 6, e.CellBounds.Y + (e.CellBounds.Height - h) / 2, width, h);
            using (var path = Ui.Shape(rect, h / 2))
            using (var fill = new SolidBrush(surface))
            {
                var state = e.Graphics.Save();
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                e.Graphics.FillPath(fill, path);
                e.Graphics.Restore(state);
            }
            Ui.DrawText(e.Graphics, rect, text, Ui.Small, ink, TextFormatFlags.HorizontalCenter);
            e.Handled = true;
        }

        internal static Button Button(Control container, string title, Action action)
        {
            var button = Ui.Action(title, action, title.StartsWith("Thêm") || title.StartsWith("Tạo") ||
                title.StartsWith("Lưu") || title == "Xác nhận" || title == "Cập nhật đơn" ||
                title == "Nhập kho" || title == "Xem thống kê");
            if (title.StartsWith("Xóa") || title.StartsWith("Hủy") || title.StartsWith("Bỏ ")) button.ForeColor = Ui.Rust;
            container.Controls.Add(button);
            return button;
        }

        internal static TextBox TextField(string value = "", bool password = false, bool multiline = false)
        {
            return new TextBox
            {
                Font = Ui.Body, BorderStyle = BorderStyle.FixedSingle, Text = value ?? "", UseSystemPasswordChar = password, Multiline = multiline,
                Height = multiline ? 80 : 24, Width = 300, ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None
            };
        }

        internal static ComboBox Choices()
        {
            return new ComboBox { Font = Ui.Body, Margin = new Padding(4, 7, 6, 4), DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        }

        internal static void Field(TableLayoutPanel table, string title, Control input)
        {
            int row = table.RowCount++;
            input.Margin = new Padding(8, 8, 8, 10);
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(new Label { Text = title, Font = Ui.Strong, ForeColor = Ui.Muted, AutoSize = true, Margin = new Padding(3, 10, 8, 3) }, 0, row);
            table.Controls.Add(input, 1, row);
        }

        internal static bool Ask(IWin32Window owner, string title, params (string Label, Control Field)[] fields)
        {
            using (var dialog = new Form
            {
                Font = Ui.Body, ForeColor = Ui.Ink, BackColor = Color.White, Text = title, StartPosition = FormStartPosition.CenterParent,
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false
            })
            {
                var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(23) };
                var heading = Ui.Label(title, Ui.Title, Ui.Ink);
                heading.Margin = new Padding(0, 0, 0, 15);
                table.Controls.Add(heading, 0, table.RowCount++);
                table.SetColumnSpan(heading, 2);
                foreach (var field in fields)
                    Field(table, field.Label, field.Field);
                var buttons = new FlowLayoutPanel { AutoSize = true };
                var ok = Button(buttons, "Xác nhận", () => { });
                ok.DialogResult = DialogResult.OK;
                var cancel = Button(buttons, "Đóng", () => { });
                cancel.DialogResult = DialogResult.Cancel;
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                table.Controls.Add(buttons, 1, table.RowCount++);
                dialog.Controls.Add(table);
                var result = dialog.ShowDialog(owner);

                // Keep the caller's controls available until it has read the submitted values.
                foreach (var field in fields)
                    table.Controls.Remove(field.Field);
                return result == DialogResult.OK;
            }
        }
    }
}
