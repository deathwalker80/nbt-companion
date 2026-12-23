using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using NbtCompanion.Core;

namespace NbtCompanion.UI
{
    /// <summary>
    /// Window: header, state bar, page list on the left, page in the middle, complete log at the bottom.
    /// Every page has the same layout: title, description, content, action buttons at the bottom left in a fixed order.
    /// </summary>
    public sealed partial class MainForm : Form
    {
        private readonly Settings _settings;
        private HeadUnit? _hu;
        private DiscoveryResult? _disc;
        private string _password = "";
        private bool _sshOpen;
        private List<GhRelease> _releases = new List<GhRelease>();
        private InstalledAad? _installed;
        private UnitInfo? _unit;
        private bool _busy;

        private readonly List<Button> _actions = new List<Button>();
        private readonly Dictionary<string, Panel> _pages = new Dictionary<string, Panel>();
        private readonly List<NavItem> _navButtons = new List<NavItem>();
        private string _currentPage = "connect";

        private Panel _host = null!;
        private LogView _log = null!;
        private Chip _stNet = null!;
        private Chip _stUnit = null!;
        private Chip _stSsh = null!;
        private Chip _stAad = null!;
        private Chip _stLatest = null!;
        private Chip _stBusy = null!;
        private BusyBar _busyBar = null!;

        public MainForm()
        {
            Theme.Init();
            _settings = Settings.Load();
            L.English = _settings.Language == "en";
            Preset.ApplyFirstRun(_settings);
            Text = "NBT Companion " + AppInfo.Version + " by DeathWalkeR";
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            // sizes at the screen scale (Theme.S), window never larger than the working area; whether everything
            // fits is computed once the window is shown (FitToScreen)
            Rectangle work = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1366, 728);
            MinimumSize = new Size(Math.Min(Theme.S(1060), work.Width), Math.Min(Theme.S(680), work.Height));
            Size = new Size(Math.Min(work.Width, Math.Max(Theme.S(Theme.DesignWidth), Math.Min(Theme.S(1560), work.Width * 9 / 10))),
                Math.Min(work.Height, Math.Max(Theme.S(Theme.DesignHeight) + SystemInformation.CaptionHeight, Math.Min(Theme.S(1040), work.Height * 9 / 10))));
            StartPosition = FormStartPosition.CenterScreen;
            if (Size.Width >= work.Width || Size.Height >= work.Height)
            {
                WindowState = FormWindowState.Maximized;
            }
            Theme.DarkTitleBar(this);
            try
            {
                if (Environment.ProcessPath != null)
                {
                    Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath);
                }
            }
            catch (Exception)
            {
                // default icon
            }
            Log.Line += OnLogLine;
            BuildUi();
            // the window has its real size only once shown: then every page is measured and, if needed, the
            // window is maximized and text and sizes reduced until all of it fits (before the online check below)
            Shown += (s, e) => FitToScreen();
            Log.Write("NBT Companion " + AppInfo.Version + " avviato. Log completo: " + Log.FilePath);
            StartAutoConnect();
            Shown += (s, e) => RunTask(L.T("Controllo online di NBT-AAD e di NBT Companion", "Online check of NBT-AAD and NBT Companion"), () =>
            {
                try
                {
                    LoadReleases();
                }
                catch (StepException ex)
                {
                    Log.Write("Elenco di NBT-AAD non disponibile: " + ex.Message.Split('\n')[0]);
                }
                try
                {
                    LoadPlusReleases();
                }
                catch (StepException ex)
                {
                    Log.Write("Elenco di iDrive Plus / NBT Plus non disponibile: " + ex.Message.Split('\n')[0]);
                }
                CheckSelfUpdate(false);
            }, false, false);
            FormClosing += (s, e) =>
            {
                _settings.Save();
                if (_hu != null)
                {
                    try
                    {
                        _hu.CleanStage();
                    }
                    catch (Exception)
                    {
                        // unit gone
                    }
                    _hu.Dispose();
                }
                Log.ClearSecrets();
            };
        }

        // ------------------------------------------------------------------ layout

        private void BuildUi()
        {
            SuspendLayout();
            Controls.Clear();
            _actions.Clear();
            _pages.Clear();
            _navButtons.Clear();

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = Theme.Back,
                Padding = new Padding(0),
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(64)));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.S(3)));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // header: icon, name, version, author, subtitle, buttons on the right
            var header = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Margin = new Padding(0) };
            var logo = new PictureBox
            {
                Size = Theme.S(46, 46),
                Location = new Point(Theme.S(14), Theme.S(9)),
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = AppIconImage(),
            };
            header.Controls.Add(logo);
            var title = Theme.Label("NBT Companion", Theme.Heading);
            title.Location = new Point(Theme.S(68), Theme.S(9));
            header.Controls.Add(title);
            var version = Theme.Label(AppInfo.Version + "  by DeathWalkeR", Theme.Small, Theme.Dim);
            version.Location = new Point(Theme.S(70), Theme.S(37));
            header.Controls.Add(version);
            var sub = Theme.Label(L.T("BMW / MINI / Toyota Supra NBT EVO (ID5/ID6) - NBT-AAD via cavo ENET",
                "BMW / MINI / Toyota Supra NBT EVO (ID5/ID6) - NBT-AAD over the ENET cable"), Theme.Small, Theme.Dim);
            sub.Location = new Point(Theme.S(68) + Math.Max(title.PreferredWidth, version.PreferredWidth) + Theme.S(34), Theme.S(23));
            header.Controls.Add(sub);
            var lang = Theme.Button(L.English ? "Italiano" : "English");
            lang.MinimumSize = Theme.S(100, 34);
            lang.Click += (s, e) =>
            {
                if (_busy)
                {
                    return;
                }
                L.English = !L.English;
                _settings.Language = L.English ? "en" : "it";
                _settings.Save();
                var logLines = new List<(string text, Color color)>(_log.Lines);
                BuildUi();
                _log.SetLines(logLines);
                FitToScreen();
            };
            header.Controls.Add(lang);
            var upd = Theme.Button(L.T("Aggiornamenti", "Updates"));
            upd.MinimumSize = Theme.S(130, 34);
            upd.Click += (s, e) =>
            {
                ShowPage("upd");
                RunTask(L.T("Controllo degli aggiornamenti", "Update check"), CheckAllUpdates, false);
            };
            header.Controls.Add(upd);
            _actions.Add(upd);
            header.Resize += (s, e) =>
            {
                lang.Location = new Point(header.Width - lang.Width - Theme.S(18), (header.Height - lang.Height) / 2);
                upd.Location = new Point(lang.Left - upd.Width - Theme.S(10), (header.Height - upd.Height) / 2);
                // on a narrow window the subtitle gives way to the buttons instead of running under them
                sub.Visible = sub.Right + Theme.S(12) <= upd.Left;
            };
            root.Controls.Add(header, 0, 0);

            _busyBar = new BusyBar { Dock = DockStyle.Fill, Margin = new Padding(0) };
            root.Controls.Add(_busyBar, 0, 1);

            // state chips: they go to a second line on a narrow window instead of leaving the right edge
            var state = _state = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Theme.Back,
                Padding = Theme.P(16, 10, 16, 4),
                WrapContents = true,
                Margin = new Padding(0),
            };
            _stNet = new Chip();
            _stUnit = new Chip();
            _stSsh = new Chip();
            _stAad = new Chip();
            _stLatest = new Chip();
            _stBusy = new Chip { Visible = false, ForeColor = Theme.Accent };
            foreach (Chip c in new[] { _stNet, _stUnit, _stSsh, _stAad, _stLatest, _stBusy })
            {
                c.Margin = Theme.P(0, 0, 8, 6);
            }
            state.Controls.AddRange(new Control[] { _stNet, _stUnit, _stSsh, _stAad, _stLatest, _stBusy });
            root.Controls.Add(state, 0, 2);

            // body: page list and page above, complete log below; the divider can be dragged
            var split = _split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                FixedPanel = FixedPanel.Panel2,
                BackColor = Theme.Back,
                SplitterWidth = Theme.S(6),
                Margin = new Padding(0),
            };
            split.Panel1.BackColor = Theme.Back;
            split.Panel2.BackColor = Theme.Back;
            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Theme.Back,
                Margin = new Padding(0),
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Theme.S(NavWidth)));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // page list
            var nav = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Theme.Panel,
                Padding = Theme.P(10, 12, 10, 10),
                Margin = new Padding(0),
            };
            AddNav(nav, "connect", "1", L.T("Collegamento", "Connection"));
            AddNav(nav, "ssh", "2", L.T("SSH: apri / chiudi", "SSH: open / close"));
            AddNav(nav, "aad", "3", "Android Auto (NBT-AAD)");
            AddNav(nav, "menu", "4", L.T("Posizione nel menu", "Menu position"));
            AddNav(nav, "tile", "5", L.T("Casella nella home", "Home screen tile"));
            AddNav(nav, "look", "6", L.T("Grafica ex CarLife", "Former CarLife look"));
            AddNav(nav, "env", "7", L.T("Impostazioni NBT-AAD", "NBT-AAD settings"));
            AddNav(nav, "diag", "8", L.T("Diagnostica", "Diagnostics"));
            AddNav(nav, "plus", "9", L.T("App NBT Plus", "NBT Plus apps"));
            AddNav(nav, "evo", "10", L.T("App NBT EVO", "NBT EVO apps"));
            AddNav(nav, "upd", "11", L.T("Aggiornamenti", "Updates"));
            AddNav(nav, "cpw", "12", L.T("CarPlay via cavo", "Wired CarPlay"));
            AddNav(nav, "third", "13", L.T("App di altri autori", "Apps by other authors"));
            // 13 entries: at the default window size they do not all fit at 44 px, so they share the height (34-44 px)
            nav.Resize += (s, e) => FitNav(nav);
            _nav = nav;
            body.Controls.Add(nav, 0, 0);

            // page host
            _host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back, Padding = Theme.P(20, 6, 20, 4), Margin = new Padding(0) };
            body.Controls.Add(_host, 1, 0);
            split.Panel1.Controls.Add(body);

            // log
            var logOuter = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back, Padding = Theme.P(16, 0, 16, 10), Margin = new Padding(0) };
            var logCard = new Card { Dock = DockStyle.Fill, Padding = Theme.P(14, 6, 14, 10) };
            _log = new LogView { Dock = DockStyle.Fill };
            var logBar = new TableLayoutPanel { Dock = DockStyle.Top, Height = Theme.S(44), ColumnCount = 2, BackColor = Theme.Panel };
            logBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            logBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var logTitle = Theme.Label(L.T("Log completo", "Complete log"), Theme.Bold, Theme.Dim);
            logTitle.Anchor = AnchorStyles.Left;
            logBar.Controls.Add(logTitle, 0, 0);
            var openLog = Theme.Button(L.T("Apri cartella dei log", "Open log folder"));
            openLog.Click += (s, e) => OpenFolder(AppPaths.Logs);
            var clear = Theme.Button(L.T("Pulisci finestra", "Clear window"));
            clear.Click += (s, e) => _log.ClearLines();
            var logButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Panel, Margin = Theme.P(0, 2, 0, 0) };
            logButtons.Controls.Add(openLog);
            logButtons.Controls.Add(clear);
            logBar.Controls.Add(logButtons, 1, 0);
            var logFrame = new Frame(_log) { Dock = DockStyle.Fill };
            logCard.Controls.Add(logFrame);
            logCard.Controls.Add(logBar);
            logOuter.Controls.Add(logCard);
            split.Panel2.Controls.Add(logOuter);
            root.Controls.Add(split, 0, 3);
            // the log takes what the pages leave (between LogMin and LogStart), the pages never less than they need:
            // see PlaceSplit, called again whenever the window changes size
            split.SizeChanged += (s, e) => PlaceSplit();

            Controls.Add(root);

            _pages["connect"] = PageConnect();
            _pages["ssh"] = PageSsh();
            _pages["aad"] = PageAad();
            _pages["menu"] = PageMenu();
            _pages["tile"] = PageTile();
            _pages["look"] = PageLook();
            _pages["env"] = PageEnv();
            _pages["diag"] = PageDiag();
            _pages["plus"] = PagePlus();
            _pages["evo"] = PageEvo();
            _pages["upd"] = PageUpdates();
            _pages["cpw"] = PageWiredCarPlay();
            _pages["third"] = PageThird();
            ShowPage(_currentPage);
            RefreshState();
            ResumeLayout(true);
        }

        /// <summary>Logo for the header, from the PNG embedded at build time (Assets/NbtCompanion.png).</summary>
        private static Image? AppIconImage()
        {
            using System.IO.Stream? s = typeof(MainForm).Assembly.GetManifestResourceStream("NbtCompanion.png");
            if (s == null)
            {
                return null;
            }
            using var src = Image.FromStream(s);
            return new Bitmap(src);
        }

        private void AddNav(FlowLayoutPanel nav, string key, string number, string text)
        {
            var b = new NavItem
            {
                Text = text,
                Number = number,
                Tag = key,
                Width = Theme.S(NavWidth - 20),
                Margin = Theme.P(0, 0, 0, 4),
            };
            b.Click += (s, e) => ShowPage(key);
            nav.Controls.Add(b);
            _navButtons.Add(b);
        }

        /// <summary>Gives the page entries the height the list has, between 34 and 44 px each (at 100%).</summary>
        private void FitNav(FlowLayoutPanel nav)
        {
            if (_navButtons.Count == 0)
            {
                return;
            }
            int free = nav.ClientSize.Height - nav.Padding.Vertical;
            int h = Math.Max(Theme.S(NavItemMin), Math.Min(Theme.S(44), free / _navButtons.Count - Theme.S(4)));
            foreach (NavItem b in _navButtons)
            {
                if (b.Height != h)
                {
                    b.Height = h;
                }
            }
        }

        private void ShowPage(string key)
        {
            _currentPage = key;
            _host.Controls.Clear();
            _host.Controls.Add(_pages[key]);
            foreach (NavItem b in _navButtons)
            {
                b.Selected = (string?)b.Tag == key;
            }
        }

        /// <summary>Page frame: title, description, content in a card (fills), action bar.</summary>
        private Panel Page(string title, string description, Control content, params Button[] actions)
        {
            return Page(null, Theme.Text, title, description, content, actions);
        }

        /// <summary>Status of DeathWalkeR's programs next to the page title: tested (NBT Plus) or under development.</summary>
        private static string Tested => L.T("Testato", "Tested");

        private static string UnderDevelopment => L.T("In sviluppo", "Under development");

        private Panel Page(string? status, Color statusColor, string title, string description, Control content, params Button[] actions)
        {
            var t = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Theme.Back,
            };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var head = Theme.Label(title, Theme.Heading);
            head.Margin = Theme.P(0, 0, 0, 2);
            Control top = head;
            if (status == null)
            {
                t.Controls.Add(head, 0, 0);
            }
            else
            {
                var line = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), BackColor = Theme.Back };
                head.Margin = Theme.P(0, 0, 12, 2);
                line.Controls.Add(head);
                line.Controls.Add(new Chip { Text = status, ForeColor = statusColor, Margin = Theme.P(0, 2, 0, 0) });
                t.Controls.Add(line, 0, 0);
                top = line;
            }
            var desc = Theme.Label(description, Theme.Body, Theme.Dim);
            desc.Margin = Theme.P(0, 0, 0, 10);
            var body = new TableLayoutPanel { ColumnCount = 1, RowCount = 2, Margin = new Padding(0), BackColor = Theme.Back };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.Controls.Add(desc, 0, 0);
            // the description wraps at the width of the page (at most DescWidth), never cut on the right
            body.SizeChanged += (s, e) => desc.MaximumSize = new Size(DescMax(body.ClientSize.Width), 0);
            var card = new Card { Dock = DockStyle.Fill, Margin = new Padding(0) };
            Control inner = content is TextBox || content is ListView ? new Frame(content) : content;
            inner.Dock = DockStyle.Fill;
            card.Controls.Add(inner);
            body.Controls.Add(card, 0, 1);
            // height of description and card at a given width: below it they scroll inside the page
            int BodyNeed(int w) => TextHeight(description, Theme.Body, DescMax(w)) + desc.Margin.Vertical
                + card.Padding.Vertical + MinHeight(inner, w - card.Padding.Horizontal);
            t.Controls.Add(new ScrollPane(body, BodyNeed) { Dock = DockStyle.Fill }, 0, 1);
            // buttons always in the same order; on a narrow window they go to a second line instead of being cut
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Padding = Theme.P(0, 10, 0, 2),
                Margin = new Padding(0),
                BackColor = Theme.Back,
            };
            foreach (Button b in actions)
            {
                b.Margin = Theme.P(0, 0, 10, 6);
                bar.Controls.Add(b);
                _actions.Add(b);
            }
            t.Controls.Add(bar, 0, 2);
            var p = new Panel { Dock = DockStyle.Fill };
            p.Controls.Add(t);
            // height the page needs at a given width: title, description and card (at most BodyMin, the rest scrolls),
            // the buttons (wrapped too); used by FitToScreen
            p.Tag = new PageNeed(
                w => top.GetPreferredSize(Size.Empty).Height + top.Margin.Vertical
                    + Math.Min(Theme.S(BodyMin), BodyNeed(w))
                    + bar.GetPreferredSize(new Size(w, 0)).Height,
                () => Math.Max(top.GetPreferredSize(Size.Empty).Width, MinWidth(inner) + card.Padding.Horizontal));
            return p;
        }

        private static FlowLayoutPanel Row(params Control[] controls)
        {
            var f = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Theme.P(0, 2, 0, 8), Dock = DockStyle.Top };
            foreach (Control c in controls)
            {
                f.Controls.Add(c is TextBox ? new Frame(c) { Margin = Theme.P(0, 0, 12, 0) } : c);
            }
            return f;
        }

        // ------------------------------------------------------------------ state and log

        private void OnLogLine(string block)
        {
            if (IsDisposed)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(OnLogLine), block);
                return;
            }
            if (_log == null || _log.IsDisposed)
            {
                return;
            }
            bool bad = block.Contains("ERRORE") || block.Contains("ERROR") || block.Contains("NBTC-ERROR") || block.Contains("FALLIT") || block.Contains("FAILED");
            bool good = block.Contains("  OK") || block.Contains("NBTC-RESULT: OK") || block.Contains(" OK:") || block.Contains("ALL PASS");
            Color color = bad ? Theme.Bad : good ? Theme.Good : Theme.Text;
            _log.BeginUpdate();
            foreach (string line in block.Replace("\r\n", "\n").TrimEnd('\n').Split('\n'))
            {
                _log.AddLine(line, color);
            }
            _log.EndUpdate();
        }

        private void RefreshState()
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(RefreshState));
                return;
            }
            List<System.Net.IPAddress> ll = DiagNet.LinkLocalAddresses();
            _stNet.Text = L.T("Rete: ", "Network: ") + (ll.Count > 0 ? string.Join(", ", ll) : L.T("nessun 169.254.x.x", "no 169.254.x.x"));
            _stNet.ForeColor = ll.Count > 0 ? Theme.Good : Theme.Warn;
            bool linked = _hu != null && _hu.Connected;
            string unitText = linked && _unit != null ? _unit.Summary() : "";
            if (_disc != null && _disc.Vin.Length > 0)
            {
                unitText += (unitText.Length > 0 ? "  |  " : "") + L.T("telaio ", "VIN ") + _disc.Vin;
            }
            _stUnit.Text = L.T("Testata: ", "Head unit: ") + (unitText.Length > 0 ? unitText : _disc != null ? "? @ " + _disc.Gateway : L.T("non trovata", "not found"));
            _stUnit.ForeColor = linked && _unit != null && _unit.SwVersion.Length > 0 && !_unit.IsNbtEvo ? Theme.Warn
                : linked || _disc != null ? Theme.Good : Theme.Dim;
            if (_hu != null && _hu.Connected)
            {
                _stSsh.Text = "SSH: " + L.T("collegato a ", "connected to ") + _hu.Host;
                _stSsh.ForeColor = Theme.Good;
            }
            else
            {
                _stSsh.Text = "SSH: " + (_sshOpen ? L.T("aperto, non collegato", "open, not connected") : L.T("chiuso o non verificato", "closed or not checked"));
                _stSsh.ForeColor = _sshOpen ? Theme.Warn : Theme.Dim;
            }
            _stAad.Text = "NBT-AAD: " + (_installed != null ? _installed.Summary() : L.T("non letto", "not read"));
            _stAad.ForeColor = _installed != null && _installed.DaemonPresent ? Theme.Good : Theme.Dim;
            GhRelease? latest = _releases.FirstOrDefault();
            GhRelease? latestRel = _releases.FirstOrDefault(r => !r.Prerelease);
            _stLatest.Text = L.T("Online: ", "Online: ") + (latest == null ? L.T("non controllato", "not checked")
                : latest.Name + (latest.Prerelease ? " (pre-release)" : "") + (latestRel != null && latestRel != latest ? "  |  release: " + latestRel.Name : ""));
            _stLatest.ForeColor = latest == null ? Theme.Dim : Theme.Text;
            UpdatePageState();
        }

        /// <summary>Runs work off the UI thread; buttons are disabled until it ends; errors are written in clear.</summary>
        private Action? _afterTask;

        private void RunTask(string title, Action work, bool needsUnit = true, bool popupOnError = true)
        {
            if (_busy)
            {
                return;
            }
            if (needsUnit && (_hu == null || !_hu.Connected))
            {
                Warn(L.T("Prima collega la testata (pagina 1).", "Connect the head unit first (page 1)."));
                return;
            }
            // follow-up requested by the caller (the update page re-checks after an update), only once and only if all went well
            Action? after = _afterTask;
            _afterTask = null;
            _busy = true;
            foreach (Button b in _actions)
            {
                b.Enabled = false;
            }
            _busyBar.Running = true;
            _stBusy.Text = L.T("In corso: ", "Running: ") + title;
            _stBusy.Visible = true;
            UseWaitCursor = true;
            Log.Section(title);
            Task.Run(() =>
            {
                string? error = null;
                try
                {
                    work();
                    Log.Write("ESITO: " + title + " - " + L.T("completato", "done"));
                }
                catch (StepException ex)
                {
                    error = ex.Message;
                    Log.Write("ERRORE: " + ex.Message);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    Log.Write("ERRORE imprevisto: " + ex);
                }
                BeginInvoke(new Action(() =>
                {
                    _busy = false;
                    foreach (Button b in _actions)
                    {
                        b.Enabled = true;
                    }
                    _busyBar.Running = false;
                    _stBusy.Visible = false;
                    UseWaitCursor = false;
                    RefreshState();
                    if (error != null && popupOnError)
                    {
                        MessageBox.Show(this, error, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    if (error == null && after != null)
                    {
                        after();
                    }
                }));
            });
        }

        private void Warn(string text)
        {
            MessageBox.Show(this, text, "NBT Companion", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private bool Confirm(string text)
        {
            return MessageBox.Show(this, text, "NBT Companion", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        /// <summary>Asks to type a word, for the steps that write to the car without SSH (unlock/revert).</summary>
        private bool ConfirmWord(string text, string word)
        {
            using var f = new Form
            {
                Text = "NBT Companion",
                BackColor = Theme.Back,
                ForeColor = Theme.Text,
                Font = Theme.Body,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                MaximizeBox = false,
                ClientSize = Theme.S(760, 300),
            };
            Theme.DarkTitleBar(f);
            var msg = Theme.Label(text + "\n\n" + L.T("Per confermare scrivi: ", "To confirm type: ") + word);
            msg.MaximumSize = new Size(f.ClientSize.Width - Theme.S(40), 0);
            msg.Location = new Point(Theme.S(20), Theme.S(18));
            // the field and the buttons go under the text, however long it is (the SSH warnings are several lines)
            int textBottom = Theme.S(18) + msg.GetPreferredSize(new Size(f.ClientSize.Width - Theme.S(40), 0)).Height;
            var box = Theme.TextBox();
            box.Width = Theme.S(220);
            var boxFrame = new Frame(box) { Location = new Point(Theme.S(20), Math.Max(Theme.S(196), textBottom + Theme.S(16))) };
            var ok = Theme.Button(L.T("Conferma", "Confirm"), true);
            ok.Location = new Point(Theme.S(20), boxFrame.Bottom + Theme.S(15));
            ok.DialogResult = DialogResult.OK;
            var no = Theme.Button(L.T("Annulla", "Cancel"));
            no.Location = new Point(ok.Right + Theme.S(12), boxFrame.Bottom + Theme.S(15));
            f.ClientSize = new Size(f.ClientSize.Width, ok.Bottom + Theme.S(20));
            no.DialogResult = DialogResult.Cancel;
            f.Controls.AddRange(new Control[] { msg, boxFrame, ok, no });
            f.AcceptButton = ok;
            f.CancelButton = no;
            return f.ShowDialog(this) == DialogResult.OK && box.Text.Trim() == word;
        }

        private static void OpenFolder(string path)
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
        }

        private T Ui<T>(Func<T> f)
        {
            return InvokeRequired ? (T)Invoke(f) : f();
        }

        /// <summary>
        /// Looks for a newer NBT Companion; asks before installing it. Never while an operation on the head unit runs:
        /// RunTask allows one task at a time and the update is offered only at the end of this one.
        /// </summary>
        private void CheckSelfUpdate(bool userAsked)
        {
            SelfUpdate.Available? up;
            try
            {
                up = SelfUpdate.Check();
            }
            catch (StepException ex)
            {
                Log.Write("Controllo aggiornamenti di NBT Companion non riuscito: " + ex.Message.Split('\n')[0]);
                if (userAsked)
                {
                    throw new StepException(L.T("Controllo aggiornamenti non riuscito (repository " + SelfUpdate.Repo + " non raggiungibile o privato).",
                        "Update check failed (repository " + SelfUpdate.Repo + " not reachable or private)."));
                }
                return;
            }
            if (up == null)
            {
                Log.Write("NBT Companion " + AppInfo.Version + ": nessuna versione piu' nuova pubblicata");
                return;
            }
            Log.Write("NBT Companion " + up.Version + " disponibile (" + up.Release.Published.ToString("yyyy-MM-dd") + ")");
            bool yes = Ui(() => MessageBox.Show(this,
                L.T("E' disponibile NBT Companion ", "NBT Companion ") + up.Version + L.T(" (in uso: ", " is available (running: ") + AppInfo.Version + ").\n\n"
                + (up.Release.Body.Length > 0 ? up.Release.Body + "\n\n" : "")
                + L.T("Scarico, controllo lo SHA-256 e riavvio il programma aggiornato?", "Download, check the SHA-256 and restart the updated program?"),
                "NBT Companion", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1) == DialogResult.Yes);
            if (!yes)
            {
                Log.Write("Aggiornamento rimandato dall'utente");
                return;
            }
            SelfUpdate.Apply(up);
            BeginInvoke(new Action(Close));
        }

        private void LoadReleases()
        {
            _releases = GitHub.Releases("Sq00ky/Supra-iDrive6-Android-Auto");
            GhRelease? latest = _releases.FirstOrDefault();
            GhRelease? latestRel = _releases.FirstOrDefault(r => !r.Prerelease);
            Log.Write("NBT-AAD online: " + _releases.Count + " pubblicazioni. Ultima uscita: " + (latest != null ? latest.Name + (latest.Prerelease ? " (pre-release)" : "") + ", " + latest.Published.ToString("yyyy-MM-dd HH:mm") + " UTC" : "-")
                + (latestRel != null && latestRel != latest ? "; ultima release: " + latestRel.Name + ", " + latestRel.Published.ToString("yyyy-MM-dd HH:mm") + " UTC" : ""));
            BeginInvoke(new Action(FillReleaseList));
        }

        private Dictionary<string, string> ShaToRelease()
        {
            var map = new Dictionary<string, string>();
            foreach (GhRelease r in _releases)
            {
                GhAsset? a = r.Asset("nbt-aad");
                if (a != null && a.Sha256.Length == 64 && !map.ContainsKey(a.Sha256))
                {
                    map[a.Sha256] = r.Name;
                }
            }
            return map;
        }
    }
}
