using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NbtCompanion.UI
{
    /// <summary>Dark theme: same colours everywhere, dark scroll bars and title bar (Windows 10/11).</summary>
    public static class Theme
    {
        public static readonly Color Back = Color.FromArgb(20, 23, 28);
        public static readonly Color Panel = Color.FromArgb(28, 33, 40);
        public static readonly Color Field = Color.FromArgb(36, 42, 51);
        public static readonly Color Border = Color.FromArgb(55, 63, 75);
        public static readonly Color Text = Color.FromArgb(230, 232, 235);
        public static readonly Color Dim = Color.FromArgb(154, 164, 178);
        public static readonly Color Accent = Color.FromArgb(45, 127, 249);
        public static readonly Color AccentHover = Color.FromArgb(70, 145, 255);
        public static readonly Color AccentPressed = Color.FromArgb(30, 100, 210);
        public static readonly Color AccentDisabled = Color.FromArgb(40, 62, 98);
        public static readonly Color Hover = Color.FromArgb(33, 39, 47);
        public static readonly Color Thumb = Color.FromArgb(88, 99, 115);
        public static readonly Color Good = Color.FromArgb(63, 185, 80);
        public static readonly Color Bad = Color.FromArgb(248, 81, 73);
        public static readonly Color Warn = Color.FromArgb(210, 153, 34);

        // Fonts and every size in pixels follow the scale of the screen (100%, 125%, 150%...): designed at 100%
        // (96 dpi) and multiplied by the scale (S()), so text and the room around it grow together. Zoom shrinks
        // both when the screen is too small for the window (laptop at 125-150%, 1366x768), so everything stays
        // visible instead of being cut. Init() sets them before the first window.
        public static Font Body { get; private set; } = new Font("Segoe UI", 9.75f);
        public static Font Small { get; private set; } = new Font("Segoe UI", 9f);
        public static Font Heading { get; private set; } = new Font("Segoe UI Semibold", 14f);
        public static Font Bold { get; private set; } = new Font("Segoe UI Semibold", 9.75f);
        public static Font Mono { get; private set; } = new Font("Consolas", 9.5f);

        /// <summary>Screen scale in dpi (96 = 100%).</summary>
        public static float Dpi { get; private set; } = 96f;

        /// <summary>
        /// Reduction (MinZoom-1) of text and sizes, computed by MainForm.FitToScreen from what every page needs and the
        /// room the window has on the screen.
        /// </summary>
        public static float Zoom { get; private set; } = 1f;

        /// <summary>Smallest zoom: below it the text would be too small to read.</summary>
        public const float MinZoom = 0.60f;

        /// <summary>Size of the window at 100% when the screen has room for it.</summary>
        public const int DesignWidth = 1280;
        public const int DesignHeight = 900;

        private static bool _ready;

        /// <summary>Pixels for a size designed at 100%.</summary>
        public static int S(int value)
        {
            return (int)Math.Round(value * Dpi / 96f * Zoom);
        }

        public static Size S(int width, int height)
        {
            return new Size(S(width), S(height));
        }

        public static Padding P(int all)
        {
            return new Padding(S(all));
        }

        public static Padding P(int left, int top, int right, int bottom)
        {
            return new Padding(S(left), S(top), S(right), S(bottom));
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(Point pt, uint flags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

        /// <summary>
        /// Reads the scale of the primary screen (as it is now, not as it was at sign-in) once, before the first
        /// window. A change of scale while the program is open needs a restart, as for most programs.
        /// </summary>
        public static void Init()
        {
            Init(0f);
        }

        /// <summary>As Init(); a dpi above 0 replaces the one of the screen (pictures of the window at other scales).</summary>
        public static void Init(float dpi)
        {
            if (_ready)
            {
                return;
            }
            _ready = true;
            Dpi = dpi > 0f ? dpi : PrimaryDpi();
            SetZoom(1f);
        }

        /// <summary>Width of the native vertical scroll bar at the scale of the screen (hidden under the themed one).</summary>
        public static int ScrollBarWidth
        {
            get
            {
                try
                {
                    return SystemInformation.GetVerticalScrollBarWidthForDpi((int)Dpi);
                }
                catch (Exception)
                {
                    return SystemInformation.VerticalScrollBarWidth;
                }
            }
        }

        /// <summary>
        /// Zoom of text and sizes. Fonts in pixels, not points: points are turned into pixels with the scale Windows
        /// had at sign-in, which is not the one of the screen after a change of scale.
        /// </summary>
        public static void SetZoom(float zoom)
        {
            Zoom = Math.Max(MinZoom, Math.Min(1f, zoom));
            float px = Dpi / 96f * Zoom;
            Body = new Font("Segoe UI", 13f * px, GraphicsUnit.Pixel);
            Small = new Font("Segoe UI", 12f * px, GraphicsUnit.Pixel);
            Heading = new Font("Segoe UI Semibold", 18.67f * px, GraphicsUnit.Pixel);
            Bold = new Font("Segoe UI Semibold", 13f * px, GraphicsUnit.Pixel);
            Mono = new Font("Consolas", 12.67f * px, GraphicsUnit.Pixel);
        }

        private static float PrimaryDpi()
        {
            try
            {
                // MONITOR_DEFAULTTOPRIMARY = 1, MDT_EFFECTIVE_DPI = 0
                IntPtr mon = MonitorFromPoint(new Point(0, 0), 1);
                if (mon != IntPtr.Zero && GetDpiForMonitor(mon, 0, out uint x, out uint y) == 0 && y >= 96)
                {
                    return y;
                }
            }
            catch (Exception)
            {
                // Windows 7/8: shcore missing
            }
            try
            {
                using Graphics g = Graphics.FromHwnd(IntPtr.Zero);
                return Math.Max(96f, g.DpiY);
            }
            catch (Exception)
            {
                return 96f;
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public static void DarkTitleBar(Form f)
        {
            void apply()
            {
                try
                {
                    int on = 1;
                    if (DwmSetWindowAttribute(f.Handle, 20, ref on, sizeof(int)) != 0)
                    {
                        DwmSetWindowAttribute(f.Handle, 19, ref on, sizeof(int));
                    }
                }
                catch (Exception)
                {
                    // older Windows
                }
            }
            if (f.IsHandleCreated)
            {
                apply();
            }
            else
            {
                f.HandleCreated += (s, e) => apply();
            }
        }

        public static Button Button(string text, bool primary = false)
        {
            return new RoundButton
            {
                Text = text,
                Primary = primary,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = S(120, 36),
                Padding = P(14, 2, 14, 2),
                Margin = P(0, 0, 10, 0),
                Font = Bold,
            };
        }

        public static TextBox TextBox(bool multiline = false, bool mono = false)
        {
            var t = new TextBox
            {
                BackColor = Field,
                ForeColor = Text,
                BorderStyle = BorderStyle.None,
                Font = mono ? Mono : Body,
                Multiline = multiline,
            };
            if (multiline)
            {
                // vertical only (the themed bar replaces it, see Frame); long lines wrap, nothing hidden on the right
                t.ScrollBars = ScrollBars.Vertical;
                t.WordWrap = true;
            }
            return t;
        }

        public static Label Label(string text, Font? font = null, Color? color = null)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                Font = font ?? Body,
                ForeColor = color ?? Text,
                Margin = P(0, 4, 12, 4),
            };
        }

        public static CheckBox Check(string text, bool value)
        {
            return new CheckBox
            {
                Text = text,
                Checked = value,
                AutoSize = true,
                ForeColor = Text,
                Font = Body,
                FlatStyle = FlatStyle.Flat,
                Margin = P(0, 4, 18, 4),
            };
        }

        public static RadioButton Radio(string text, bool value)
        {
            return new RadioButton
            {
                Text = text,
                Checked = value,
                AutoSize = true,
                ForeColor = Text,
                Font = Body,
                FlatStyle = FlatStyle.Flat,
                Margin = P(0, 4, 18, 4),
            };
        }

        public static ComboBox Combo()
        {
            return new ThemedCombo { Width = S(220) };
        }

        /// <summary>ListView with dark header (owner drawn), dark scroll bars and never the native horizontal bar.</summary>
        public static ListView List()
        {
            var lv = new ThemedListView
            {
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                BackColor = Field,
                ForeColor = Text,
                Font = Body,
                BorderStyle = BorderStyle.None,
                OwnerDraw = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
            };
            lv.DrawColumnHeader += (s, e) =>
            {
                using var bg = new SolidBrush(Panel);
                e.Graphics.FillRectangle(bg, e.Bounds);
                using var line = new Pen(Border);
                e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(line, e.Bounds.Right - 1, e.Bounds.Top + S(4), e.Bounds.Right - 1, e.Bounds.Bottom - S(4));
                TextRenderer.DrawText(e.Graphics, e.Header?.Text ?? "", Bold, new Rectangle(e.Bounds.X + S(6), e.Bounds.Y, e.Bounds.Width - S(8), e.Bounds.Height),
                    Dim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            lv.DrawItem += (s, e) =>
            {
                // rows are drawn per subitem
            };
            lv.DrawSubItem += (s, e) =>
            {
                if (e.Item == null || e.SubItem == null)
                {
                    return;
                }
                bool sel = e.Item.Selected;
                using var bg = new SolidBrush(sel ? Accent : Field);
                e.Graphics.FillRectangle(bg, e.Bounds);
                Color fore = sel ? Color.White : (e.Item.ForeColor == Color.Empty ? Text : e.Item.ForeColor);
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Body, new Rectangle(e.Bounds.X + S(6), e.Bounds.Y, e.Bounds.Width - S(8), e.Bounds.Height),
                    fore, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            // Widths start from the designed ones at every layout: the first column gives up room when the window is
            // narrow (no horizontal scroll bar) and gets it back when it widens; the last column fills the rest,
            // so the header has no unpainted part on the right.
            int[]? design = null;
            bool fitting = false;
            void Fit()
            {
                if (fitting || lv.Columns.Count == 0)
                {
                    return;
                }
                fitting = true;
                try
                {
                    FitColumns();
                }
                finally
                {
                    fitting = false;
                }
            }
            // a column dragged wider or narrower by hand keeps its width; the last one takes up the rest again
            lv.ColumnWidthChanged += (s, e) =>
            {
                // only by hand (mouse button down): Windows also reports the widths set by Fit, late, and a column narrowed
                // while the page was still small would stay narrow
                if (fitting || design == null || design.Length != lv.Columns.Count || (Control.MouseButtons & MouseButtons.Left) == 0)
                {
                    return;
                }
                if (e.ColumnIndex < lv.Columns.Count - 1)
                {
                    design[e.ColumnIndex] = lv.Columns[e.ColumnIndex].Width;
                }
                Fit();
            };
            lv.Layout += (s, e) => Fit();
            void FitColumns()
            {
                if (design == null || design.Length != lv.Columns.Count)
                {
                    design = new int[lv.Columns.Count];
                    for (int i = 0; i < lv.Columns.Count; i++)
                    {
                        design[i] = lv.Columns[i].Width;
                    }
                }
                int first = design[0];
                int others = 0;
                for (int i = 1; i < lv.Columns.Count - 1; i++)
                {
                    others += design[i];
                }
                // Room computed as if the vertical scroll bar were always there (inside Frame the list is wider than what is
                // seen by exactly that bar, which stays hidden): when the bar appears no horizontal one follows.
                int fill = lv.Width - ScrollBarWidth - first - others;
                if (fill < S(80) && lv.Columns.Count > 1)
                {
                    int newFirst = Math.Max(S(120), first - (S(80) - fill));
                    fill += first - newFirst;
                    first = newFirst;
                }
                if (lv.Columns.Count > 1 && lv.Columns[0].Width != first)
                {
                    lv.Columns[0].Width = first;
                }
                ColumnHeader last = lv.Columns[lv.Columns.Count - 1];
                int lastWidth = lv.Columns.Count > 1 ? Math.Max(S(40), fill) : Math.Max(S(40), lv.Width - ScrollBarWidth);
                if (last.Width != lastWidth)
                {
                    last.Width = lastWidth;
                }
            }
            return lv;
        }
    }
}
