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
            Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Padding = new Padding(0, 2, 0, 11)
        };
        internal readonly DataGridView Grid = RetailControls.Grid();
        internal TextBox SearchBox;
        internal int Page = 1;
        internal int TotalPages = 1;
        internal readonly TableLayoutPanel Layout;
        internal readonly FlowLayoutPanel Footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true,
            Padding = new Padding(0, 8, 0, 0), WrapContents = false };
        private Button _previous;
        private Button _next;
        private Label _pageNumber;

        internal RetailList(string title, params string[] columns)
        {
            Tab = new TabPage(title) { BackColor = Ui.Paper, Padding = new Padding(16, 4, 16, 12), Font = Ui.Body, ForeColor = Ui.Ink };
            foreach (var name in columns)
                Grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = name, MinimumWidth = name == "Mã" ? 50 : name == "Trạng thái" ? 125 : 90,
                    FillWeight = name == "Mã" ? 42 : (name == "Tên" || name == "Email" || name == "Sản phẩm") ? 155 : 100, SortMode = DataGridViewColumnSortMode.NotSortable });

            var layout = Layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(Footer, 0, 2);
            layout.Controls.Add(Actions, 0, 0);
            Ui.Round(Grid, 10);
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
            SearchBox = new TextBox { Width = 190, AccessibleName = "Tìm kiếm", BorderStyle = BorderStyle.FixedSingle, Font = Ui.Heading, Margin = new Padding(4, 6, 6, 4) };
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
            _previous = RetailControls.Button(Footer, "‹   Trước", () =>
            {
                if (Page > 1) { Page--; load(); }
            });
            _pageNumber = new Label { AutoSize = true, Padding = new Padding(2, 7, 2, 0) };
            Footer.Controls.Add(_pageNumber);
            _next = RetailControls.Button(Footer, "Sau   ›", () =>
            {
                if (Page < TotalPages) { Page++; load(); }
            });
            SetPageCount(1);
        }

        internal void SetPageCount(int total)
        {
            TotalPages = Math.Max(1, total);
            _pageNumber.Text = "Trang  " + Page + "  /  " + TotalPages;
            _previous.Enabled = Page > 1;
            _next.Enabled = Page < TotalPages;
        }
    }
}
