using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace NbtCompanion.Core
{
    /// <summary>A kit folder from a release zip of deathwalker80/nbt-aa-tile, checked with GitHub's digest and its SHA256SUMS.</summary>
    public sealed class Kit
    {
        public string Folder { get; set; } = "";
        public string ReleaseName { get; set; } = "";
        /// <summary>aa-menu-look only: version written in the header of install.sh ("2", "2.2", "2.3"); empty if not found.</summary>
        public string Version { get; set; } = "";
        public Dictionary<string, byte[]> Files { get; } = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        public string OmapDir
        {
            get { return HeadUnit.Stage + "/" + Folder; }
        }
    }

    public sealed class PngInfo
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public int ColorType { get; set; }
    }

    /// <summary>nbt-aa-tile (Android Auto tile in the home screen) and its extra aa-menu-look (CarLife labels/images).</summary>
    public static class TileKits
    {
        public const string Repo = "deathwalker80/nbt-aa-tile";
        public static readonly string[] Brands = { "mini", "bmw", "bmwm", "bmwi" };

        // The kit scripts look for the folder on a USB stick; here the folder is in omap's RAM.
        // Exactly this line is replaced, in the copy sent to the head unit only: if it is not there the kit is refused.
        private const string StickLoopTile = "for d in /mnt/umass*; do if [ -d \"$d/nbt-aa-tile\" ]; then U=$d; fi; done";
        private const string StickLoopLook = "for d in /mnt/umass*; do if [ -d \"$d/aa-menu-look\" ]; then U=$d; fi; done";

        public static Kit FetchTile()
        {
            byte[] zip = FetchZip(new Regex(@"^nbt-aa-tile-\d+\.zip$"), "nbt-aa-tile", out string label);
            return TileFromZip(zip, label);
        }

        /// <summary>Asset name of the aa-menu-look kit: aa-menu-look-2.zip, aa-menu-look-2.2.zip, ...</summary>
        public static readonly Regex LookAsset = new Regex(@"^aa-menu-look-\d+(\.\d+)*\.zip$");

        public static Kit FetchLook()
        {
            // the kit has its own releases since 2.1 (aa-menu-look-2.1.zip ... aa-menu-look-2.3.zip); v5 carries aa-menu-look-2.zip
            (GhRelease Rel, GhAsset Asset)? pick = PickLook(GitHub.Releases(Repo));
            if (pick == null)
            {
                throw new StepException(L.T("Nessuna release di " + Repo + " contiene il kit aa-menu-look", "No release of " + Repo + " has the kit aa-menu-look"));
            }
            byte[] zip = GitHub.DownloadAsset(pick.Value.Rel, pick.Value.Asset, false);
            return LookFromZip(zip, pick.Value.Rel.Name + " / " + pick.Value.Asset.Name);
        }

        /// <summary>Version in an asset name: aa-menu-look-2.3.zip -> "2.3".</summary>
        public static string LookAssetVersion(string assetName)
        {
            return LookAsset.IsMatch(assetName) ? assetName.Substring("aa-menu-look-".Length, assetName.Length - "aa-menu-look-".Length - ".zip".Length) : "";
        }

        /// <summary>
        /// aa-menu-look kit with the highest version among the non-pre-releases (not the newest by date: a later release
        /// could still carry an older aa-menu-look-2.zip); same version twice: the first in GitHub's order, the newest.
        /// </summary>
        public static (GhRelease Rel, GhAsset Asset)? PickLook(IEnumerable<GhRelease> releases)
        {
            (GhRelease Rel, GhAsset Asset)? best = null;
            string bestVersion = "";
            foreach (GhRelease rel in releases.Where(r => !r.Prerelease))
            {
                foreach (GhAsset a in rel.Assets.Where(x => LookAsset.IsMatch(x.Name)))
                {
                    string v = LookAssetVersion(a.Name);
                    if (best == null || (VersionAtLeast(v, bestVersion) && !VersionAtLeast(bestVersion, v)))
                    {
                        best = (rel, a);
                        bestVersion = v;
                    }
                }
            }
            return best;
        }

        /// <summary>Newest non-pre-release of the repository with that zip; checked with GitHub's SHA-256.</summary>
        private static byte[] FetchZip(Regex assetName, string folder, out string label)
        {
            foreach (GhRelease rel in GitHub.Releases(Repo).Where(r => !r.Prerelease))
            {
                GhAsset? a = rel.Assets.FirstOrDefault(x => assetName.IsMatch(x.Name));
                if (a == null)
                {
                    continue;
                }
                label = rel.Name + " / " + a.Name;
                return GitHub.DownloadAsset(rel, a, false);
            }
            throw new StepException(L.T("Nessuna release di " + Repo + " contiene il kit ", "No release of " + Repo + " has the kit ") + folder);
        }

        public static Kit TileFromZip(byte[] zip, string label)
        {
            return FromZip(zip, label, "nbt-aa-tile",
                new[] { "aa-tile", "aa-tile.size", "aa-tile-launcher.sh", "hook.txt", "install-boot.sh", "remove-boot.sh", "status.sh", "test-ram.sh" },
                new[] { "install-boot.sh", "test-ram.sh" }, StickLoopTile);
        }

        public static Kit LookFromZip(byte[] zip, string label)
        {
            Kit kit = FromZip(zip, label, "aa-menu-look",
                new[] { "aa-look", "aa-look.size", "install.sh", "restore.sh", "list-images.sh" },
                new[] { "install.sh", "list-images.sh" }, StickLoopLook);
            kit.Version = LookVersion(Encoding.UTF8.GetString(kit.Files["install.sh"]));
            Log.Write("Kit " + kit.ReleaseName + ": aa-menu-look " + (kit.Version.Length > 0 ? kit.Version : L.T("versione non trovata in install.sh", "version not found in install.sh")));
            return kit;
        }

        /// <summary>Version from the first line of install.sh: "# install.sh (aa-menu-look 2.3) - ...". Empty if not there.</summary>
        public static string LookVersion(string installSh)
        {
            Match m = Regex.Match(installSh, @"^# install\.sh \(aa-menu-look (\d+(?:\.\d+)*)\)", RegexOptions.Multiline);
            return m.Success ? m.Groups[1].Value : "";
        }

        /// <summary>True if version v (dotted numbers, e.g. "2.3") is at least min; an empty or odd v is never enough.</summary>
        public static bool VersionAtLeast(string v, string min)
        {
            if (!Regex.IsMatch(v ?? "", @"^\d{1,6}(\.\d{1,6})*$"))
            {
                return false;
            }
            int[] a = v!.Split('.').Select(int.Parse).ToArray();
            int[] b = min.Split('.').Select(int.Parse).ToArray();
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                int x = i < a.Length ? a[i] : 0;
                int y = i < b.Length ? b[i] : 0;
                if (x != y)
                {
                    return x > y;
                }
            }
            return true;
        }

        private static Kit FromZip(byte[] zip, string label, string folder, string[] required, string[] patch, string stickLoop)
        {
            var kit = new Kit { Folder = folder, ReleaseName = label };
            using (var z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry e in z.Entries)
                {
                    if (e.FullName.EndsWith("/") || !e.FullName.StartsWith(folder + "/", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    using var ms = new MemoryStream();
                    using (Stream s = e.Open())
                    {
                        s.CopyTo(ms);
                    }
                    kit.Files[e.FullName.Substring(folder.Length + 1)] = ms.ToArray();
                }
            }
            foreach (string f in required)
            {
                if (!kit.Files.ContainsKey(f))
                {
                    throw new StepException(label + L.T(": manca ", ": missing ") + f);
                }
            }
            CheckSums(kit, label);
            foreach (string f in patch)
            {
                string text = Encoding.UTF8.GetString(kit.Files[f]);
                int count = Regex.Matches(text, Regex.Escape(stickLoop)).Count;
                if (count != 1)
                {
                    throw new StepException(label + ": " + f + L.T(" e' diverso da quello previsto (ricerca della chiavetta): non lo uso.",
                        " differs from the expected one (USB stick lookup): not used."));
                }
                kit.Files[f] = Encoding.UTF8.GetBytes(text.Replace(stickLoop, "U=" + HeadUnit.StageToken));
            }
            Log.Write("Kit " + kit.ReleaseName + ": " + kit.Files.Count + " file, SHA256SUMS verificato");
            return kit;
        }

        private static void CheckSums(Kit kit, string zipName)
        {
            if (!kit.Files.TryGetValue("SHA256SUMS", out byte[]? sums))
            {
                throw new StepException(zipName + L.T(": manca SHA256SUMS", ": SHA256SUMS missing"));
            }
            int n = 0;
            foreach (string line in Encoding.UTF8.GetString(sums).Split('\n'))
            {
                Match m = Regex.Match(line.Trim(), @"^([0-9a-fA-F]{64})\s+\*?(.+)$");
                if (!m.Success)
                {
                    continue;
                }
                string name = m.Groups[2].Value.Trim();
                if (!kit.Files.TryGetValue(name, out byte[]? data))
                {
                    throw new StepException(zipName + ": " + name + L.T(" elencato in SHA256SUMS ma assente", " listed in SHA256SUMS but missing"));
                }
                if (Hash.Sha256(data) != m.Groups[1].Value.ToLowerInvariant())
                {
                    throw new StepException(zipName + ": " + name + L.T(" non corrisponde a SHA256SUMS", " does not match SHA256SUMS"));
                }
                n++;
            }
            if (n == 0)
            {
                throw new StepException(zipName + L.T(": SHA256SUMS vuoto", ": SHA256SUMS empty"));
            }
        }

        /// <summary>Copies the kit into omap's RAM (each file read back and compared). Extra files can be added (images).</summary>
        public static void Upload(HeadUnit hu, Kit kit, Dictionary<string, byte[]>? extra = null)
        {
            var all = new Dictionary<string, byte[]>(kit.Files);
            if (extra != null)
            {
                foreach (KeyValuePair<string, byte[]> kv in extra)
                {
                    all[kv.Key] = kv.Value;
                }
            }
            byte[] token = Encoding.ASCII.GetBytes(HeadUnit.StageToken);
            foreach (string name in all.Keys.Where(k => k.EndsWith(".sh", StringComparison.Ordinal)).ToList())
            {
                // the staging folder is known only after the transfer self-test of the session
                if (all[name].AsSpan().IndexOf(token) >= 0)
                {
                    all[name] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(all[name]).Replace(HeadUnit.StageToken, HeadUnit.Stage));
                }
            }
            var dirs = new SortedSet<string>(StringComparer.Ordinal) { kit.OmapDir };
            foreach (string rel in all.Keys)
            {
                int i = rel.LastIndexOf('/');
                if (i > 0)
                {
                    dirs.Add(kit.OmapDir + "/" + rel.Substring(0, i));
                }
            }
            hu.OmapShell("rm -rf " + kit.OmapDir + " && mkdir -p " + string.Join(" ", dirs), 60);
            foreach (KeyValuePair<string, byte[]> kv in all.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                if (kv.Key.Contains(' ') || kv.Key.Contains('\''))
                {
                    throw new StepException(L.T("Nome di file non ammesso: ", "File name not allowed: ") + kv.Key);
                }
                hu.Upload(kv.Value, kit.OmapDir + "/" + kv.Key);
            }
        }

        public static string RunKitScript(HeadUnit hu, Kit kit, string script, string args, int timeoutSec)
        {
            CmdResult r = hu.Run("on -f " + HeadUnit.Omap + " /bin/sh " + kit.OmapDir + "/" + script + (args.Length > 0 ? " " + args : "") + " 2>&1", timeoutSec);
            return r.Text;
        }

        // ------------------------------------------------------------------ nbt-aa-tile

        public static string TileStatus(HeadUnit hu, Kit kit)
        {
            Upload(hu, kit);
            return RunKitScript(hu, kit, "status.sh", "", 60);
        }

        /// <summary>
        /// Same check as nbt-aa-tile main (commit 55b5fe7, 13/11, not yet in a release): the tile replaces the CarLife
        /// entry, so a software without common/widget/CarLife.pbw (e.g. BMW F30 NBTevo_L17193I) cannot show it.
        /// </summary>
        public static void RequireCarLifeEntry(HeadUnit hu)
        {
            CmdResult r = hu.OmapShell("test -f " + HeadUnit.HmiRo + "/common/widget/CarLife.pbw && echo YES", 20);
            if (!r.Text.Contains("YES"))
            {
                throw new StepException(L.T("Questo software della testata non ha la voce CarLife (common/widget/CarLife.pbw): la casella qui non puo' funzionare.",
                    "This head unit software has no CarLife entry (common/widget/CarLife.pbw): the tile cannot work here."));
            }
        }

        public static string TileTestRam(HeadUnit hu, Kit kit, string mode)
        {
            Log.Section("nbt-aa-tile: prova in RAM (" + mode + ", 120 s)");
            RequireCarLifeEntry(hu);
            Upload(hu, kit);
            return RunKitScript(hu, kit, "test-ram.sh", mode, 240);
        }

        public static string TileInstallBoot(HeadUnit hu, Kit kit, string mode)
        {
            Log.Section("nbt-aa-tile: installazione all'avvio (" + mode + ")");
            RequireCarLifeEntry(hu);
            Upload(hu, kit);
            hu.RemountRw();
            string o = RunKitScript(hu, kit, "install-boot.sh", mode, 120);
            if (!o.Contains("DONE.") && !o.Contains("OK: updated."))
            {
                throw new StepException(L.T("Installazione della casella non completata (vedi log).", "Tile install not completed (see the log)."));
            }
            return o;
        }

        public static string TileRemove(HeadUnit hu, Kit kit)
        {
            Log.Section("nbt-aa-tile: rimozione");
            Upload(hu, kit);
            hu.RemountRw();
            string o = RunKitScript(hu, kit, "remove-boot.sh", "", 120);
            if (!o.Contains("DONE."))
            {
                throw new StepException(L.T("Rimozione della casella non completata (vedi log).", "Tile removal not completed (see the log)."));
            }
            return o;
        }

        // ------------------------------------------------------------------ aa-menu-look

        public static List<string> DetectBrands(HeadUnit hu)
        {
            CmdResult r = hu.OmapShell("ls -d " + HeadUnit.HmiRo + "/*/db/text.db", 30);
            var found = new List<string>();
            foreach (string b in Brands)
            {
                if (r.Text.Contains(HeadUnit.HmiRo + "/" + b + "/db/text.db"))
                {
                    found.Add(b);
                }
            }
            Log.Write("Marche presenti nell'HMI: " + (found.Count > 0 ? string.Join(", ", found) : "nessuna riconosciuta"));
            return found;
        }

        public static PngInfo? ReadPng(byte[] b)
        {
            byte[] sig = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            if (b.Length < 33 || !b.AsSpan(0, 8).SequenceEqual(sig) || Encoding.ASCII.GetString(b, 12, 4) != "IHDR")
            {
                return null;
            }
            int w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
            int h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
            return new PngInfo { Width = w, Height = h, ColorType = b[25] };
        }

        /// <summary>Big picture beside the former CarLife entry in Media/Radio: every brand, MINI included, reads it from bmw/.</summary>
        public const string MediaPicture = "bmw/id6l/assetDB/Domains/content_preview/cp_baidu_mono/cp_baidu_mono.png";

        /// <summary>Images whose size is known (factory file): checked on the PC, before anything is sent to the head unit.</summary>
        private static readonly Dictionary<string, (int W, int H)> KnownSizes = new Dictionary<string, (int W, int H)>(StringComparer.Ordinal)
        {
            { MediaPicture, (540, 477) },
        };

        /// <summary>
        /// PNGs from a PC folder that mirrors images/ of the kit (a folder "images" inside it is also accepted):
        /// only the folders of ImageTops (the ones install.sh uses: on BMW M the tile images are only in
        /// bmw/id6l/widgetasset/CarLifePad/resources/, the Media/Radio picture of every brand is in bmw/), only .png in
        /// lower case. kitVersion: version of the kit that will install them; null = the newest kit known (2.3).
        /// Keys are "images/&lt;path&gt;".
        /// </summary>
        public static Dictionary<string, byte[]> CollectImages(string folder, string brand, string? kitVersion = null)
        {
            var map = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            {
                return map;
            }
            string root = Directory.Exists(Path.Combine(folder, "images")) ? Path.Combine(folder, "images") : folder;
            foreach (string top in ImageTops(brand, kitVersion))
            {
                string d = Path.Combine(root, top);
                if (!Directory.Exists(d))
                {
                    continue;
                }
                foreach (string f in Directory.GetFiles(d, "*.png", SearchOption.AllDirectories))
                {
                    if (!f.EndsWith(".png", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    string rel = Path.GetRelativePath(root, f).Replace('\\', '/');
                    byte[] data = File.ReadAllBytes(f);
                    PngInfo? info = ReadPng(data);
                    if (info == null)
                    {
                        throw new StepException(rel + L.T(": non e' un PNG.", ": not a PNG."));
                    }
                    Log.Write("immagine " + rel + ": " + info.Width + " x " + info.Height + ", tipo colore " + info.ColorType);
                    if (KnownSizes.TryGetValue(rel, out (int W, int H) want) && (info.Width != want.W || info.Height != want.H))
                    {
                        throw new StepException(rel + L.T(" e' " + info.Width + " x " + info.Height + ": deve essere " + want.W + " x " + want.H
                            + " come l'originale. Non ho inviato nulla alla testata.",
                            " is " + info.Width + " x " + info.Height + ": it must be " + want.W + " x " + want.H
                            + " like the original. Nothing was sent to the head unit."));
                    }
                    map["images/" + rel] = data;
                }
            }
            return map;
        }

        /// <summary>
        /// Top folders of images/ used for a brand, in install.sh order: bmwm and bmwi also bmw/ (since 2.2), mini also
        /// bmw/ only with kit 2.3 or newer (install.sh 2.2 ignores images/bmw/ for mini). kitVersion null = newest kit (2.3).
        /// </summary>
        public static string[] ImageTops(string brand, string? kitVersion = null)
        {
            if (brand == "bmwm" || brand == "bmwi")
            {
                return new[] { brand, "bmw", "common" };
            }
            if (brand == "mini" && (kitVersion == null || VersionAtLeast(kitVersion, "2.3")))
            {
                return new[] { brand, "bmw", "common" };
            }
            return new[] { brand, "common" };
        }

        /// <summary>
        /// PNGs of the folder that the newest kit would install for this brand but the given kit ignores (mini with a
        /// kit before 2.3: everything under images/bmw/, the Media/Radio picture included). Paths relative to images/.
        /// </summary>
        public static List<string> ImagesIgnoredByKit(string folder, string brand, string kitVersion)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            {
                return list;
            }
            string root = Directory.Exists(Path.Combine(folder, "images")) ? Path.Combine(folder, "images") : folder;
            foreach (string top in ImageTops(brand).Except(ImageTops(brand, kitVersion)))
            {
                string d = Path.Combine(root, top);
                if (!Directory.Exists(d))
                {
                    continue;
                }
                foreach (string f in Directory.GetFiles(d, "*.png", SearchOption.AllDirectories))
                {
                    if (f.EndsWith(".png", StringComparison.Ordinal))
                    {
                        list.Add(Path.GetRelativePath(root, f).Replace('\\', '/'));
                    }
                }
            }
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        public static string CheckLabel(string label)
        {
            string l = (label ?? "").Trim();
            if (l.Length < 1 || l.Length > 40 || !Regex.IsMatch(l, @"^[A-Za-z0-9 .,()+_-]+$"))
            {
                throw new StepException(L.T("Testo della voce non valido: 1-40 caratteri, solo lettere, cifre, spazi e . , ( ) + _ -",
                    "Invalid entry text: 1-40 characters, only letters, digits, spaces and . , ( ) + _ -"));
            }
            return l;
        }

        /// <summary>
        /// READ ONLY. Whether the CarLife entry is brought up on this head unit: the tile's boot hook in
        /// start_webserver.sh (nbt-aa-tile, or the older casella-aa) or the tile program running now. aa-menu-look only
        /// renames that entry; without the tile the entry is not shown (19/11, BMW: texts changed, nothing visible).
        /// An nbt-aad build that brings up the tile by itself cannot be recognised here. Empty string: nothing found.
        /// </summary>
        public static string TilePresence(HeadUnit hu)
        {
            CmdResult r = hu.OmapShell("W=/opt/conn/bin/start_webserver.sh; "
                + "if grep \"nbt-aa-tile hook\" $W >/dev/null 2>&1; then echo HOOK-TILE; fi; "
                + "if grep \"casella-aa hook\" $W >/dev/null 2>&1; then echo HOOK-OLD; fi; "
                + "if pidin 2>/dev/null | grep aa-tile/aa-tile | grep -v grep >/dev/null; then echo RUN-TILE; fi; echo CHECK-DONE", 30);
            if (!r.Text.Contains("CHECK-DONE"))
            {
                throw new StepException(L.T("Controllo della casella non riuscito (vedi log): non cambio nulla.", "Tile check failed (see the log): nothing changed."));
            }
            var found = new List<string>();
            if (r.Text.Contains("HOOK-TILE"))
            {
                found.Add(L.T("nbt-aa-tile installata all'avvio", "nbt-aa-tile installed at boot"));
            }
            if (r.Text.Contains("HOOK-OLD"))
            {
                found.Add(L.T("casella-aa (vecchia) installata all'avvio", "casella-aa (old) installed at boot"));
            }
            if (r.Text.Contains("RUN-TILE"))
            {
                found.Add(L.T("casella in funzione adesso", "tile running now"));
            }
            string s = string.Join(", ", found);
            Log.Write(L.T("Casella Android Auto: ", "Android Auto tile: ") + (s.Length > 0 ? s : L.T("non installata e non in funzione", "not installed and not running")));
            return s;
        }

        /// <summary>
        /// READ ONLY. Logs /dev/shmem/version_textdb.txt, the head unit's own note about its text database, to find
        /// out which brand texts (bmw / bmwm / mini) the menu uses. Not used to choose: its format is not verified yet.
        /// </summary>
        public static void TextDbInfo(HeadUnit hu)
        {
            CmdResult r = hu.OmapShell("if [ -f /dev/shmem/version_textdb.txt ]; then cat /dev/shmem/version_textdb.txt; else echo NO-FILE; fi", 20, null, true);
            string t = r.Text.Trim();
            Log.Write("/dev/shmem/version_textdb.txt: " + (t == "NO-FILE" || t.Length == 0 ? L.T("non presente", "not present")
                : t.Replace("\r", "").Replace("\n", " | ")) + L.T(" (solo informativo: dice quali testi usa il menu, da confermare)", " (information only: which texts the menu uses, to be confirmed)"));
        }

        public static string LookInstall(HeadUnit hu, Kit kit, string brand, string label, string imagesFolder, string tilePresence)
        {
            Log.Section("aa-menu-look: testi e immagini (" + brand + ")");
            string l = CheckLabel(label);
            TextDbInfo(hu);
            Dictionary<string, byte[]> images = CollectImages(imagesFolder, brand, kit.Version);
            List<string> ignored = ImagesIgnoredByKit(imagesFolder, brand, kit.Version);
            Log.Write("Immagini da inviare: " + images.Count + (images.Count == 0 ? " (cambiano solo i testi)" : ""));
            if (ignored.Count > 0)
            {
                Log.Write("Immagini NON installate dal kit " + kit.Version + " (serve il kit 2.3 o successivo): " + string.Join(", ", ignored));
            }
            Upload(hu, kit, images);
            hu.RemountRw();
            string o = RunKitScript(hu, kit, "install.sh", brand + " \"" + l + "\"", 600);
            if (!o.Contains("DONE.") && !o.Contains("Nothing to do."))
            {
                throw new StepException(L.T("aa-menu-look non completato (vedi log).", "aa-menu-look not completed (see the log)."));
            }
            string summary = LookSummary(o, l, tilePresence, ignored, kit.Version);
            Log.Write(summary);
            return o.TrimEnd() + "\n\n" + summary;
        }

        /// <summary>The outcome of install.sh in plain words: what changed, where the originals are, what to do next.</summary>
        public static string LookSummary(string output, string label, string tilePresence, List<string>? ignored = null, string kitVersion = "")
        {
            var changed = new List<string>();
            var same = new List<string>();
            foreach (string raw in output.Split('\n'))
            {
                string line = raw.Trim();
                // install.sh prints "OK: <path>" for every file put in place; aa-look's "OK: 522 lines ..." has spaces
                if (line.StartsWith("OK: ", StringComparison.Ordinal) && line.Length > 4 && line.IndexOf(' ', 4) < 0)
                {
                    changed.Add(line.Substring(4));
                }
                else if (line.StartsWith("already in place: ", StringComparison.Ordinal))
                {
                    same.Add(line.Substring(18));
                }
            }
            var sb = new StringBuilder();
            sb.Append(L.T("ESITO: ", "OUTCOME: "));
            if (changed.Count == 0)
            {
                sb.Append(L.T("nessun file cambiato sulla testata", "no file changed on the head unit"));
                sb.Append(same.Count > 0 ? L.T(" (gia' a posto: ", " (already in place: ") + string.Join(", ", same) + ")." : ".");
                return sb.ToString() + IgnoredNote(ignored, kitVersion);
            }
            sb.Append(L.T("cambiati sulla testata ", "changed on the head unit ") + changed.Count + L.T(" file: ", " file(s): ") + string.Join(", ", changed.Distinct()) + ". ");
            sb.Append(L.T("Gli originali di fabbrica sono in /opt/aa/menu-look-backup (elenco in files.txt); \"Ripristina originali\" li rimette. ",
                "The factory originals are in /opt/aa/menu-look-backup (listed in files.txt); \"Restore originals\" puts them back. "));
            sb.Append(L.T("Serve il riavvio: tasto di accensione tenuto premuto 30 secondi. ", "A reboot is needed: hold the power button for 30 seconds. "));
            sb.Append(L.T("Poi la scritta \"", "Then the text \"") + label + L.T("\" compare sulla voce CarLife che fa comparire la casella Android Auto",
                "\" shows on the CarLife entry that the Android Auto tile brings up"));
            sb.Append(tilePresence.Length > 0
                ? " (" + tilePresence + ")."
                : L.T(": su questa testata la casella non risulta installata ne' in funzione, quindi dopo il riavvio non vedrai nessun cambiamento.",
                    ": on this head unit the tile is neither installed nor running, so after the reboot you will see no change."));
            return sb.ToString() + IgnoredNote(ignored, kitVersion);
        }

        private static string IgnoredNote(List<string>? ignored, string kitVersion)
        {
            if (ignored == null || ignored.Count == 0)
            {
                return "";
            }
            string v = kitVersion.Length > 0 ? kitVersion : "?";
            return L.T(" NON INSTALLATE (con la marca mini il kit " + v + " non legge images/bmw/, queste immagini richiedono il kit 2.3 o successivo): ",
                " NOT INSTALLED (with brand mini kit " + v + " does not read images/bmw/, these images need kit 2.3 or newer): ") + string.Join(", ", ignored) + ".";
        }

        public static string LookRestore(HeadUnit hu, Kit kit)
        {
            Log.Section("aa-menu-look: ripristino dei file originali");
            hu.RemountRw();
            CmdResult has = hu.OmapShell("test -f /opt/aa/menu-look-backup/restore.sh && echo YES", 20, null, true);
            string o;
            if (has.Text.Contains("YES"))
            {
                o = hu.Run("on -f " + HeadUnit.Omap + " /bin/sh /opt/aa/menu-look-backup/restore.sh 2>&1", 300).Text;
            }
            else
            {
                Upload(hu, kit);
                o = RunKitScript(hu, kit, "restore.sh", "", 300);
            }
            if (!o.Contains("DONE") && !o.Contains("Nothing to restore"))
            {
                throw new StepException(L.T("Ripristino non completato (vedi log).", "Restore not completed (see the log)."));
            }
            return o;
        }
    }
}
