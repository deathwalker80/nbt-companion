using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NbtCompanion.Core;

namespace NbtCompanion.UI
{
    /// <summary>Rows of a Grid as placed (fields inside their Frame) with their share: 0 = as tall as the content.</summary>
    internal sealed class GridRows : List<(Control control, float share)>
    {
    }

    /// <summary>Room a page needs: height at a given width, least width.</summary>
    internal sealed class PageNeed
    {
        public PageNeed(Func<int, int> height, Func<int> width)
        {
            Height = height;
            Width = width;
        }

        public Func<int, int> Height { get; }

        public Func<int> Width { get; }
    }

    /// <summary>
    /// Fit to the screen, by computation and not by eye (as Entry Plus 1.0.6): every page says how high it must be at a
    /// given width (title, description wrapped at that width, its fields at their least room, buttons wrapped; at most BodyMin for description and card, which
    /// scroll inside the page when they need more) and how
    /// wide it must be at least; the window adds header, state chips, the page list and the least log. If the window has
    /// not that room, it is maximized; if a maximized window has not it either, text and sizes are reduced by the exact
    /// ratio and measured again, until everything fits (down to Theme.MinZoom). The window can then not be made smaller
    /// than what fits.
    /// </summary>
    public sealed partial class MainForm
    {
        /// <summary>Width of the page list at 100%.</summary>
        private const int NavWidth = 262;

        /// <summary>Least height of a page entry at 100% (the entries share the list's height, 34-44).</summary>
        private const int NavItemMin = 34;

        /// <summary>Widest description at 100%: longer lines are hard to read.</summary>
        private const int DescWidth = 920;

        /// <summary>Least rows of a list and lines of an output field that a page must show.</summary>
        private const int MinListRows = 5;
        private const int MinOutputLines = 4;

        /// <summary>Room at 100% that description and card of a page must have; what needs more scrolls inside the page.</summary>
        private const int BodyMin = 380;

        /// <summary>
        /// Width a label was designed with (0 = none). Its MaximumSize cannot tell: WrapToWidth changes it, and on a page
        /// not shown yet it holds the width of a table never laid out.
        /// </summary>
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Label, object> DesignWidth =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Label, object>();

        /// <summary>Least and starting height of the log at 100%.</summary>
        private const int LogMin = 100;
        private const int LogStart = 190;

        private SplitContainer _split = null!;
        private FlowLayoutPanel _state = null!;
        private FlowLayoutPanel _nav = null!;
        private int _pageAreaMin;

        /// <summary>
        /// Only for pictures of the window (tools/Shots): the room of a given screen, used instead of the real one;
        /// the window keeps the size it was given.
        /// </summary>
        internal static Size? FitClient { get; set; }

        private static int TextHeight(string text, Font font, int width)
        {
            return TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height;
        }

        /// <summary>Width the page description wraps at: the page width, at most DescWidth.</summary>
        private static int DescMax(int pageWidth)
        {
            return Math.Max(Theme.S(200), Math.Min(Theme.S(DescWidth), pageWidth - Theme.S(10)));
        }

        /// <summary>
        /// A label in a Grid wraps at the width of the card (at most the width it was designed with), so on a narrow
        /// window its text goes on more lines instead of being cut on the right.
        /// </summary>
        private static void WrapToWidth(TableLayoutPanel t, Control c)
        {
            if (c is not Label l || !l.AutoSize)
            {
                return;
            }
            int design = l.MaximumSize.Width;
            DesignWidth.AddOrUpdate(l, design);
            t.SizeChanged += (s, e) =>
            {
                int room = Math.Max(Theme.S(120), t.ClientSize.Width - t.Padding.Horizontal - l.Margin.Horizontal);
                int w = design > 0 ? Math.Min(design, room) : room;
                if (l.MaximumSize.Width != w)
                {
                    l.MaximumSize = new Size(w, 0);
                }
            };
        }

        /// <summary>Least height of a control of a page at a given width.</summary>
        private static int MinHeight(Control c, int width)
        {
            if (c.Tag is GridRows rows)
            {
                int h = c.Padding.Vertical;
                foreach ((Control control, float share) in rows)
                {
                    int w = width - c.Padding.Horizontal - control.Margin.Horizontal;
                    h += control.Margin.Vertical + (share <= 0 ? RowHeight(control, w) : FillMin(control, w));
                }
                return h;
            }
            return FillMin(c, width);
        }

        /// <summary>Height of a row as tall as its content: a label wrapped at the width it will have.</summary>
        private static int RowHeight(Control c, int width)
        {
            if (c is Label l && l.AutoSize)
            {
                int design = DesignWidth.TryGetValue(l, out object? d) ? (int)d : l.MaximumSize.Width;
                int w = design > 0 ? Math.Min(design, width) : width;
                return TextHeight(l.Text, l.Font, w) + l.Padding.Vertical;
            }
            return c.GetPreferredSize(new Size(width, 0)).Height;
        }

        /// <summary>The list or text field inside a Frame (single line, or inside the Frame's clipping panel).</summary>
        private static Control? Inner(Frame f)
        {
            foreach (Control c in f.Controls)
            {
                if (c is ListView || c is TextBox)
                {
                    return c;
                }
                if (c is Panel clip)
                {
                    foreach (Control i in clip.Controls)
                    {
                        if (i is ListView || i is TextBox)
                        {
                            return i;
                        }
                    }
                }
            }
            return null;
        }

        /// <summary>Least height of a row that takes a share of the free room.</summary>
        private static int FillMin(Control c, int width)
        {
            if (c.Tag is GridRows)
            {
                return MinHeight(c, width);
            }
            if (c is Frame f)
            {
                Control? inner = Inner(f);
                if (inner is ListView lv)
                {
                    int row = Math.Max(lv.Font.Height + Theme.S(6), lv.SmallImageList?.ImageSize.Height ?? 0);
                    return Theme.S(28) + row * MinListRows + f.Padding.Vertical;
                }
                if (inner is TextBox tb && tb.Multiline)
                {
                    return tb.Font.Height * MinOutputLines + Theme.S(8) + f.Padding.Vertical;
                }
                return f.GetPreferredSize(new Size(width, 0)).Height;
            }
            return 0;
        }

        /// <summary>Least width of a control of a page: rows that do not wrap, lists with all their middle columns.</summary>
        private static int MinWidth(Control c)
        {
            if (c.Tag is GridRows rows)
            {
                int w = 0;
                foreach ((Control control, float share) in rows)
                {
                    w = Math.Max(w, control.Margin.Horizontal + (share <= 0 ? RowMinWidth(control) : FillMinWidth(control)));
                }
                return w + c.Padding.Horizontal;
            }
            return FillMinWidth(c);
        }

        private static int RowMinWidth(Control c)
        {
            if (c is Label l && l.AutoSize)
            {
                // wraps: as wide as its longest word, at least a readable column
                return Theme.S(300);
            }
            if (c.Tag is GridRows)
            {
                return MinWidth(c);
            }
            return c.GetPreferredSize(Size.Empty).Width;
        }

        private static int FillMinWidth(Control c)
        {
            if (c.Tag is GridRows)
            {
                return MinWidth(c);
            }
            if (c is Frame f && Inner(f) is ListView lv && lv.Columns.Count > 1)
            {
                int middle = 0;
                for (int i = 1; i < lv.Columns.Count - 1; i++)
                {
                    middle += lv.Columns[i].Width;
                }
                // the first column gives up room down to 120, the last one keeps at least 80 (Theme.List)
                return Theme.S(120) + middle + Theme.S(80) + Theme.ScrollBarWidth + f.Padding.Horizontal;
            }
            return Theme.S(300);
        }

        private IEnumerable<PageNeed> Needs()
        {
            return _pages.Values.Select(p => p.Tag).OfType<PageNeed>();
        }

        /// <summary>Least width of the page area: the widest page plus the margins of the page host.</summary>
        private int PageAreaMinWidth()
        {
            int need = 0;
            foreach (PageNeed n in Needs())
            {
                need = Math.Max(need, n.Width());
            }
            return need + _host.Padding.Horizontal;
        }

        /// <summary>Height of the page area (pages and their margins) that every page needs at the current width.</summary>
        private int PageAreaMinHeight()
        {
            int w = Math.Max(Theme.S(300), _host.ClientSize.Width > 0
                ? _host.ClientSize.Width - _host.Padding.Horizontal
                : ClientSize.Width - Theme.S(NavWidth) - _host.Padding.Horizontal);
            int need = 0;
            foreach (PageNeed n in Needs())
            {
                need = Math.Max(need, n.Height(w));
            }
            return need + _host.Padding.Vertical;
        }

        /// <summary>Height of the page list with every entry at its least height.</summary>
        private int NavMinHeight()
        {
            return _navButtons.Count * (Theme.S(NavItemMin) + Theme.S(4)) + (_nav?.Padding.Vertical ?? 0);
        }

        /// <summary>Height of everything above the pages: header, busy bar, state chips (on as many lines as they take).</summary>
        private int TopHeight()
        {
            int chips = _state != null ? _state.GetPreferredSize(new Size(Math.Max(1, ClientSize.Width), 0)).Height : Theme.S(46);
            return Theme.S(64) + Theme.S(3) + chips;
        }

        private int NeedHeight()
        {
            return TopHeight() + Math.Max(PageAreaMinHeight(), NavMinHeight()) + _split.SplitterWidth + Theme.S(LogMin);
        }

        private int NeedWidth()
        {
            return Theme.S(NavWidth) + PageAreaMinWidth();
        }

        private void FitToScreen()
        {
            Rectangle work = Screen.FromControl(this).WorkingArea;
            for (int round = 0; round < 8; round++)
            {
                PerformLayout();
                int needH = NeedHeight();
                int needW = NeedWidth();
                if (needH <= ClientSize.Height && needW <= ClientSize.Width)
                {
                    break;
                }
                if (WindowState != FormWindowState.Maximized && FitClient == null)
                {
                    // first the whole screen, then smaller text
                    int frameW = Width - ClientSize.Width;
                    int frameH = Height - ClientSize.Height;
                    if (needW + frameW <= work.Width && needH + frameH <= work.Height)
                    {
                        Size = new Size(Math.Max(Width, needW + frameW), Math.Max(Height, needH + frameH));
                        Location = new Point(work.Left + (work.Width - Width) / 2, work.Top + (work.Height - Height) / 2);
                        continue;
                    }
                    WindowState = FormWindowState.Maximized;
                    continue;
                }
                float ratio = Math.Min((float)ClientSize.Height / needH, (float)ClientSize.Width / needW);
                float zoom = Theme.Zoom * ratio * 0.99f;
                if (Theme.Zoom <= Theme.MinZoom || zoom >= Theme.Zoom || _busy)
                {
                    break;
                }
                var logLines = new List<(string text, Color color)>(_log.Lines);
                Theme.SetZoom(zoom);
                Font = Theme.Body;
                BuildUi();
                _log.SetLines(logLines);
            }
            PerformLayout();
            _pageAreaMin = Math.Max(PageAreaMinHeight(), NavMinHeight());
            int minH = TopHeight() + _pageAreaMin + _split.SplitterWidth + Theme.S(LogMin) + (Height - ClientSize.Height);
            int minW = NeedWidth() + (Width - ClientSize.Width);
            if (FitClient == null)
            {
                MinimumSize = new Size(Math.Min(minW, work.Width), Math.Min(minH, work.Height));
            }
            PlaceSplit();
            Log.Write("Schermo: scala " + Math.Round(Theme.Dpi / 96f * 100) + "%, riduzione " + Math.Round(Theme.Zoom * 100)
                + "%, finestra " + ClientSize.Width + "x" + ClientSize.Height + ", necessario " + minW + "x" + minH + ".");
        }

        /// <summary>Divider between pages and log: the pages get what they need, the log the rest (LogMin-LogStart).</summary>
        private void PlaceSplit()
        {
            if (_split == null || _split.Height <= 0)
            {
                return;
            }
            int logMin = Theme.S(LogMin);
            int pageMin = Math.Max(Theme.S(200), _pageAreaMin);
            int free = _split.Height - _split.SplitterWidth;
            if (free < logMin + Theme.S(200))
            {
                return;
            }
            int log = Math.Max(logMin, Math.Min(Theme.S(LogStart), free - pageMin));
            try
            {
                _split.Panel1MinSize = Math.Min(pageMin, free - logMin);
                _split.Panel2MinSize = logMin;
                if (_split.SplitterDistance != free - log && _split.Panel2.Height < log)
                {
                    _split.SplitterDistance = free - log;
                }
                else if (_split.Panel1.Height < _split.Panel1MinSize)
                {
                    _split.SplitterDistance = Math.Min(free - logMin, _split.Panel1MinSize);
                }
            }
            catch (InvalidOperationException)
            {
                // sizes not valid yet (window being built)
            }
        }
    }
}
