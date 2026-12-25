using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RetailClient.GUI.Shared
{
    internal sealed partial class FrmMain
    {
        private readonly List<PictureBox> _photos = new List<PictureBox>();

        private void ClearThumbnails()
        {
            foreach (var photo in _photos) photo?.Dispose();
            _photos.Clear();
        }

        private void AttachThumbnails(DataGridView grid)
        {
            if (grid.IsDisposed) return;
            ClearThumbnails();
            grid.CellPainting -= PaintProduct;
            grid.CellPainting += PaintProduct;
            grid.Disposed -= DisposeThumbnails;
            grid.Disposed += DisposeThumbnails;
            foreach (DataGridViewRow row in grid.Rows)
            {
                var uri = (string)((JToken)row.Tag)["image_url"];
                var photo = new PictureBox();
                _photos.Add(photo);
                int index = row.Index;
                if (Uri.TryCreate(uri, UriKind.Absolute, out var url) &&
                    (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps))
                    _ = FetchThumbnail(photo, url, grid, index);
            }
        }

        private void DisposeThumbnails(object sender, EventArgs e) => ClearThumbnails();

        private static async System.Threading.Tasks.Task FetchThumbnail(PictureBox photo, Uri url, DataGridView grid, int index)
        {
            await LoadProductImage(photo, url);
            if (!photo.IsDisposed && !grid.IsDisposed && index < grid.Rows.Count) grid.InvalidateCell(1, index);
        }

        private void PaintProduct(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 1 || e.RowIndex >= _photos.Count) return;
            var image = _photos[e.RowIndex].Image;
            if (image == null) return;
            e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Border);
            int d = e.CellBounds.Height - 14;
            var box = new Rectangle(e.CellBounds.Left + 7, e.CellBounds.Top + 7, d, d);
            int side = Math.Min(image.Width, image.Height);
            var state = e.Graphics.Save();
            using (var shape = Ui.Shape(box, 7)) e.Graphics.SetClip(shape, System.Drawing.Drawing2D.CombineMode.Intersect);
            e.Graphics.DrawImage(image, box, new Rectangle((image.Width - side) / 2, (image.Height - side) / 2, side, side), GraphicsUnit.Pixel);
            e.Graphics.Restore(state);
            Ui.DrawText(e.Graphics, new Rectangle(box.Right + 6, e.CellBounds.Top, e.CellBounds.Width - d - 14,
                e.CellBounds.Height), Convert.ToString(e.Value), Ui.Strong, Ui.Ink);
            e.Handled = true;
        }
    }
}
