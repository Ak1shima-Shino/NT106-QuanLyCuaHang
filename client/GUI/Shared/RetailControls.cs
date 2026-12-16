using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal sealed class RetailList
    {
        internal readonly TabPage Tab;
        internal readonly FlowLayoutPanel Actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Padding = new Padding(5)
        };
        internal readonly DataGridView Grid = RetailControls.Grid();
        internal TextBox SearchBox;
        internal int Page = 1;
        internal int TotalPages = 1;
        private Button _previous;
        private Button _next;
        private Label _pageNumber;

        internal RetailList(string title, params string[] columns)
        {
            Tab = new TabPage(title);
            foreach (var name in columns)
                Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = name, SortMode = DataGridViewColumnSortMode.NotSortable });

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(Actions, 0, 0);
            layout.Controls.Add(Grid, 0, 1);
            Tab.Controls.Add(layout);
        }

        internal JToken Selected => Grid.CurrentRow?.Tag as JToken;

        internal void SetRows(IEnumerable<JToken> rows, Func<JToken, object[]> values)
        {
            var selectedId = (string)Selected?["id"];
            Grid.Rows.Clear();
            foreach (var row in rows)
            {
                int index = Grid.Rows.Add(values(row));
                Grid.Rows[index].Tag = row;
                if (selectedId != null && (string)row["id"] == selectedId)
                    Grid.CurrentCell = Grid.Rows[index].Cells[0];
            }
        }

        internal void AddSearch(Action load)
        {
            SearchBox = new TextBox { Width = 170 };
            Actions.Controls.Add(SearchBox);
            RetailControls.Button(Actions, "Tìm / làm mới", () => { Page = 1; load(); });
            SearchBox.KeyDown += (sender, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                    return;
                e.SuppressKeyPress = true;
                Page = 1;
                load();
            };
        }

        internal void AddPager(Action load)
        {
            _previous = RetailControls.Button(Actions, "Trang trước", () =>
            {
                if (Page > 1) { Page--; load(); }
            });
            _pageNumber = new Label { AutoSize = true, Padding = new Padding(2, 7, 2, 0) };
            Actions.Controls.Add(_pageNumber);
            _next = RetailControls.Button(Actions, "Trang sau", () =>
            {
                if (Page < TotalPages) { Page++; load(); }
            });
            SetPageCount(1);
        }

        internal void SetPageCount(int total)
        {
            TotalPages = Math.Max(1, total);
            _pageNumber.Text = Page + "/" + TotalPages;
            _previous.Enabled = Page > 1;
            _next.Enabled = Page < TotalPages;
        }
    }

    internal static class RetailControls
    {
        internal static DataGridView Grid()
        {
            return new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersVisible = false
            };
        }

        internal static Button Button(Control container, string title, Action action)
        {
            var button = new Button { Text = title, AutoSize = true };
            button.Click += (sender, e) => action();
            container.Controls.Add(button);
            return button;
        }

        internal static TextBox TextField(string value = "", bool password = false, bool multiline = false)
        {
            return new TextBox
            {
                Text = value ?? "", UseSystemPasswordChar = password, Multiline = multiline,
                Height = multiline ? 80 : 24, Width = 300, ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None
            };
        }

        internal static ComboBox Choices()
        {
            return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        }

        internal static void Field(TableLayoutPanel table, string title, Control input)
        {
            int row = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(new Label { Text = title, AutoSize = true, Margin = new Padding(3, 7, 8, 3) }, 0, row);
            table.Controls.Add(input, 1, row);
        }

        internal static bool Ask(IWin32Window owner, string title, params (string Label, Control Field)[] fields)
        {
            using (var dialog = new Form
            {
                Text = title, StartPosition = FormStartPosition.CenterParent,
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false
            })
            {
                var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(12) };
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
