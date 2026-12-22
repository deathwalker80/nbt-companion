using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using NbtCompanion.Core;
using NbtCompanion.UI;

namespace NbtCompanion.Shots
{
    /// <summary>
    /// Without arguments: reads the release lists once (NBT-AAD and the apps of page 13, saved in shots\data), then one
    /// run per screen below, each in its own process (the scale is read once per process).
    /// With "dpi width height name": the window with that scale and that room (maximized window, title bar excluded),
    /// every page drawn to shots\name-pN.png, the zoom computed by NBT Companion in shots\name.txt.
    /// </summary>
    internal static class Program
    {
        private static readonly (string name, int dpi, int w, int h)[] Screens =
        {
            // room of a maximized window: screen minus taskbar (48 points) minus title bar (32 points)
            ("14in-1920x1080-150", 144, 1920, 1080 - 72 - 48),
            ("1920x1080-125", 120, 1920, 1080 - 60 - 40),
            ("1920x1080-175", 168, 1920, 1080 - 84 - 56),
            ("1366x768-100", 96, 1366, 768 - 48 - 32),
            ("1280x800-100", 96, 1280, 800 - 48 - 32),
            ("2560x1440-150", 144, 2560, 1440 - 72 - 48),
            // not maximized: the window NBT Companion opens on a 1920x1080 screen at 100%
            ("1920x1080-100", 96, 1560, 931),
        };

        private static readonly string[] Pages = { "connect", "ssh", "aad", "menu", "tile", "look", "env", "diag", "plus", "evo", "upd", "cpw", "third" };

        private const string AadRepo = "Sq00ky/Supra-iDrive6-Android-Auto";

        [STAThread]
        private static int Main(string[] args)
        {
            string dir = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? ".", "shots");
            string data = Path.Combine(dir, "data");
            Directory.CreateDirectory(data);
            if (args.Length == 0)
            {
                Snapshot(data);
                foreach ((string name, int dpi, int w, int h) in Screens)
                {
                    using Process? p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, dpi + " " + w + " " + h + " " + name) { UseShellExecute = false });
                    p?.WaitForExit(180000);
                }
                return 0;
            }
            int sdpi = int.Parse(args[0]);
            var room = new Size(int.Parse(args[1]), int.Parse(args[2]));
            string label = args[3];
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Theme.Init(sdpi);
            MainForm.FitClient = room;
            var f = new MainForm
            {
                StartPosition = FormStartPosition.Manual,
                WindowState = FormWindowState.Normal,
                ShowInTaskbar = false,
                FormBorderStyle = FormBorderStyle.None,
            };
            f.MinimumSize = Size.Empty;
            // out of every screen: nothing appears and nothing takes the mouse
            f.Location = new Point(SystemInformation.VirtualScreen.Right + 200, SystemInformation.VirtualScreen.Top);
            f.ClientSize = room;
            f.Show();
            Pump(12000);
            // the same lists for every screen, from the snapshot, and a log with only the line of the computation
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic;
            string aad = Path.Combine(data, "aad.json");
            if (File.Exists(aad))
            {
                typeof(MainForm).GetField("_releases", Any)!.SetValue(f, GitHub.ParseReleases(File.ReadAllText(aad)).OrderByDescending(r => r.Published).ToList());
                typeof(MainForm).GetMethod("FillReleaseList", Any)!.Invoke(f, null);
            }
            var third = (Dictionary<string, List<GhRelease>>)typeof(MainForm).GetField("_thirdReleases", Any)!.GetValue(f)!;
            foreach (ThirdApp a in ThirdParty.Catalogue)
            {
                string file = Path.Combine(data, a.Id + ".json");
                if (File.Exists(file))
                {
                    third[a.Id] = ThirdParty.Offered(a, GitHub.ParseReleases(File.ReadAllText(file))).OrderByDescending(r => r.Published).ToList();
                }
            }
            // page 13 with a head unit as the preview needs it (simulated, nothing is read): MINI, CarPlay Advanced installed
            // without the author's install record and NBT-AAD present, so the warnings of 1.3.3 show
            var sim = new ThirdState { Car = "mini", Read = true, NbtAad = true };
            sim.Present.Add("cpadvanced");
            typeof(MainForm).GetField("_thirdState", Any)!.SetValue(f, sim);
            typeof(MainForm).GetField("_thirdCar", Any)!.SetValue(f, "mini");
            typeof(MainForm).GetMethod("SelectThirdCar", Any)!.Invoke(f, new object[] { "mini" });
            typeof(MainForm).GetMethod("FillThirdList", Any)!.Invoke(f, null);
            typeof(MainForm).GetMethod("RefreshState", Any)!.Invoke(f, null);
            ((LogView)typeof(MainForm).GetField("_log", Any)!.GetValue(f)!).ClearLines();
            Log.Write("Schermo: scala " + Math.Round(sdpi / 96f * 100) + "%, riduzione " + Math.Round(Theme.Zoom * 100) + "%, spazio " + room.Width + "x" + room.Height + " px.");
            Pump(1000);
            MethodInfo show = typeof(MainForm).GetMethod("ShowPage", Any)!;
            File.WriteAllText(Path.Combine(dir, label + ".txt"),
                "scala " + Math.Round(sdpi / 96f * 100) + "%, spazio " + room.Width + "x" + room.Height + " px, riduzione calcolata "
                + Math.Round(Theme.Zoom * 100) + "%, testo come al " + Math.Round(sdpi / 96f * Theme.Zoom * 100) + "%, minimo richiesto "
                + f.MinimumSize.Width + "x" + f.MinimumSize.Height + "\r\n");
            for (int i = 0; i < Pages.Length; i++)
            {
                show.Invoke(f, new object[] { Pages[i] });
                if (Pages[i] == "third")
                {
                    // CarPlay Advanced chosen, so its details (warnings of 1.3.3 included) show as on the screen
                    var list = (ListView)typeof(MainForm).GetField("_thirdList", Any)!.GetValue(f)!;
                    foreach (ListViewItem it in list.Items)
                    {
                        it.Selected = (string)it.Tag! == "cpadvanced";
                    }
                }
                Pump(1500);
                Capture(f, Path.Combine(dir, label + "-p" + (i + 1) + ".png"));
            }
            f.Close();
            return 0;
        }

        /// <summary>The release lists as GitHub gives them, read once for every screen (GitHub limits anonymous requests).</summary>
        private static void Snapshot(string data)
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("NBT-Companion-Shots/1.3.3");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            var repos = new List<(string file, string repo)> { ("aad", AadRepo) };
            repos.AddRange(ThirdParty.Catalogue.Select(a => (a.Id, a.Repo)));
            foreach ((string file, string repo) in repos)
            {
                try
                {
                    string json = http.GetStringAsync("https://api.github.com/repos/" + repo + "/releases?per_page=100").GetAwaiter().GetResult();
                    File.WriteAllText(Path.Combine(data, file + ".json"), json);
                }
                catch (Exception ex)
                {
                    File.AppendAllText(Path.Combine(data, "errors.txt"), repo + ": " + ex.Message + "\r\n");
                }
            }
        }

        /// <summary>The window as the screen shows it (DrawToBitmap misplaces nested controls and native scroll bars).</summary>
        private static void Capture(Form f, string path)
        {
            using var bmp = new Bitmap(f.ClientSize.Width, f.ClientSize.Height);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                IntPtr hdc = g.GetHdc();
                PrintWindow(f.Handle, hdc, 2);
                g.ReleaseHdc(hdc);
            }
            bmp.Save(path, ImageFormat.Png);
        }

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        private static void Pump(int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                Application.DoEvents();
                Thread.Sleep(20);
            }
        }
    }
}
