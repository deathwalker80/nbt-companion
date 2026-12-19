using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NbtCompanion.Core;

namespace NbtCompanion.UI
{
    /// <summary>Thumbnails of a list row, by column index, plus what the row stands for.</summary>
    public sealed class ThumbTag
    {
        public Dictionary<int, Image> Images { get; } = new Dictionary<int, Image>();
        public object? Data { get; set; }
    }

    /// <summary>PNG thumbnails in the themed lists: rows as tall as the thumbnail, images drawn in their columns.</summary>
    public static class Thumbs
    {
        /// <summary>Thumbnail that fits in size x size keeping the proportions; null if the bytes are not an image.</summary>
        public static Image? Make(byte[]? png, int size)
        {
            if (png == null || png.Length == 0)
            {
                return null;
            }
            try
            {
                using var ms = new MemoryStream(png);
                using var src = Image.FromStream(ms);
                double k = Math.Min(1.0, Math.Min((double)size / src.Width, (double)size / src.Height));
                int w = Math.Max(1, (int)Math.Round(src.Width * k));
                int h = Math.Max(1, (int)Math.Round(src.Height * k));
                var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(src, new Rectangle(0, 0, w, h));
                }
                return bmp;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Themed list whose rows are tall enough for thumbnails of that size.</summary>
        public static ListView List(int size)
        {
            ListView lv = Theme.List();
            lv.SmallImageList = new ImageList { ImageSize = new Size(1, Math.Min(256, Theme.S(size + 8))) };
            // drawn after the theme's text: the image sits on the cell, on a slightly lighter square
            lv.DrawSubItem += (s, e) =>
            {
                if (e.Item?.Tag is not ThumbTag t || !t.Images.TryGetValue(e.ColumnIndex, out Image? img))
                {
                    return;
                }
                Rectangle cell = e.Bounds;
                int box = Math.Min(Theme.S(size), Math.Min(cell.Width - Theme.S(8), cell.Height - Theme.S(6)));
                if (box <= Theme.S(4))
                {
                    return;
                }
                var square = new Rectangle(cell.X + (cell.Width - box) / 2, cell.Y + (cell.Height - box) / 2, box, box);
                using (var bg = new SolidBrush(Theme.Panel))
                {
                    e.Graphics.FillRectangle(bg, square);
                }
                double k = Math.Min(1.0, Math.Min((double)box / img.Width, (double)box / img.Height));
                int w = (int)(img.Width * k);
                int h = (int)(img.Height * k);
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(img, new Rectangle(square.X + (box - w) / 2, square.Y + (box - h) / 2, w, h));
            };
            lv.Disposed += (s, e) => Clear(lv);
            return lv;
        }

        /// <summary>Removes every row and frees its thumbnails.</summary>
        public static void Clear(ListView lv)
        {
            foreach (ListViewItem it in lv.Items)
            {
                if (it.Tag is ThumbTag t)
                {
                    foreach (Image i in t.Images.Values)
                    {
                        i.Dispose();
                    }
                    t.Images.Clear();
                }
            }
            lv.Items.Clear();
        }

        /// <summary>
        /// Dialog with a table of images side by side. columns: (title, width, isImage). rows: texts by column (the image
        /// columns take bytes instead). With cancel text: true when the first button is pressed; without: an OK only.
        /// </summary>
        /// <summary>Working area of the primary screen: a dialog is never larger than it.</summary>
        private static Rectangle Work()
        {
            return Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1366, 728);
        }

        public static bool Dialog(IWin32Window owner, string title, string intro, (string Title, int Width, bool Image)[] columns,
            List<(string[] Texts, byte[]?[] Images, Color? Color)> rows, int size, string okText, string? cancelText)
        {
            using var f = new Form
            {
                Text = "NBT Companion - " + title,
                BackColor = Theme.Back,
                ForeColor = Theme.Text,
                Font = Theme.Body,
                FormBorderStyle = FormBorderStyle.Sizable,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                ShowIcon = false,
                ShowInTaskbar = false,
                ClientSize = new Size(Math.Min(Math.Min(Theme.S(1180), Work().Width - Theme.S(40)), Theme.S(columns.Sum(c => c.Width) + 60)),
                    Math.Min(Math.Min(Theme.S(760), Work().Height - Theme.S(60)), Theme.S(170 + rows.Count * (size + 8)))),
                MinimumSize = Theme.S(560, 320),
            };
            Theme.DarkTitleBar(f);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = Theme.P(16), BackColor = Theme.Back };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(52)));
            var text = Theme.Label(intro);
            text.MaximumSize = Theme.S(1100, 0);
            text.Margin = Theme.P(0, 0, 0, 10);
            layout.Controls.Add(text, 0, 0);
            ListView lv = List(size);
            foreach ((string Title, int Width, bool Image) c in columns)
            {
                lv.Columns.Add(c.Title, Theme.S(c.Width));
            }
            lv.BeginUpdate();
            foreach ((string[] Texts, byte[]?[] Images, Color? Color) r in rows)
            {
                var cells = new string[columns.Length];
                var tag = new ThumbTag();
                for (int i = 0; i < columns.Length; i++)
                {
                    if (columns[i].Image)
                    {
                        cells[i] = i < r.Images.Length && r.Images[i] == null ? "-" : "";
                        Image? img = i < r.Images.Length ? Make(r.Images[i], Theme.S(size)) : null;
                        if (img != null)
                        {
                            tag.Images[i] = img;
                        }
                    }
                    else
                    {
                        cells[i] = i < r.Texts.Length ? r.Texts[i] : "";
                    }
                }
                var it = new ListViewItem(cells) { Tag = tag };
                if (r.Color.HasValue)
                {
                    it.ForeColor = r.Color.Value;
                }
                lv.Items.Add(it);
            }
            lv.EndUpdate();
            layout.Controls.Add(new Frame(lv) { Dock = DockStyle.Fill, Margin = new Padding(0) }, 0, 1);
            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = Theme.P(0, 12, 0, 0), BackColor = Theme.Back };
            Button ok = Theme.Button(okText, true);
            ok.DialogResult = DialogResult.OK;
            bar.Controls.Add(ok);
            f.AcceptButton = ok;
            if (cancelText != null)
            {
                Button no = Theme.Button(cancelText);
                no.DialogResult = DialogResult.Cancel;
                bar.Controls.Add(no);
                f.CancelButton = no;
            }
            else
            {
                f.CancelButton = ok;
            }
            layout.Controls.Add(bar, 0, 2);
            f.Controls.Add(layout);
            return f.ShowDialog(owner) == DialogResult.OK;
        }
    }
}
