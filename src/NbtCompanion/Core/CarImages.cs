using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace NbtCompanion.Core
{
    /// <summary>A factory copy of one HMI image kept on the head unit by a kit (aa-menu-look, icone-aa, solo-c).</summary>
    public sealed class KitCopy
    {
        public string Kit { get; set; } = "";
        public string OmapPath { get; set; } = "";
        public byte[] Data { get; set; } = Array.Empty<byte>();
    }

    public enum CarImageState
    {
        /// <summary>No kit keeps a copy of it: no kit known to the app has changed it.</summary>
        NoKitCopy,
        /// <summary>Same bytes as the factory copy kept by the kit(s).</summary>
        Original,
        /// <summary>Different from the factory copy kept by the kit(s).</summary>
        Changed,
        /// <summary>The kits keep different copies of it: which one is the factory file cannot be told here.</summary>
        CopiesDiffer,
    }

    /// <summary>One CarLife / Baidu image of the head unit, as read now.</summary>
    public sealed class CarImage
    {
        public string Rel { get; set; } = "";
        public byte[] Current { get; set; } = Array.Empty<byte>();
        public PngInfo? Info { get; set; }
        public List<KitCopy> Copies { get; set; } = new List<KitCopy>();
        public CarImageState State { get; set; }

        /// <summary>Factory copy to show next to the current file (the first one kept by a kit), or null.</summary>
        public byte[]? Factory
        {
            get { return Copies.Count > 0 ? Copies[0].Data : null; }
        }

        public string StateText
        {
            get
            {
                string kits = string.Join(", ", Copies.Select(c => c.Kit).Distinct());
                switch (State)
                {
                    case CarImageState.Original:
                        return L.T("originale (uguale alla copia di fabbrica di " + kits + ")", "original (same as the factory copy of " + kits + ")");
                    case CarImageState.Changed:
                        return L.T("CAMBIATA (originale salvato da " + kits + ")", "CHANGED (original saved by " + kits + ")");
                    case CarImageState.CopiesDiffer:
                        return L.T("copie di fabbrica diverse tra i kit (" + kits + "): da controllare a mano", "factory copies differ between the kits (" + kits + "): check by hand");
                    default:
                        return L.T("nessun kit ne tiene una copia: nessun kit l'ha cambiata", "no kit keeps a copy: no kit has changed it");
                }
            }
        }
    }

    /// <summary>What was read from the head unit for one brand (read only).</summary>
    public sealed class CarRead
    {
        public string Brand { get; set; } = "";
        public string SwVersion { get; set; } = "";
        public string Tile { get; set; } = "";
        public List<string> KitsFound { get; set; } = new List<string>();
        public List<CarImage> Images { get; set; } = new List<CarImage>();
        public DateTime When { get; set; }

        public string Key
        {
            get { return CarImages.Key(Brand, SwVersion); }
        }

        public string Summary()
        {
            int orig = Images.Count(i => i.State == CarImageState.Original);
            int changed = Images.Count(i => i.State == CarImageState.Changed);
            int differ = Images.Count(i => i.State == CarImageState.CopiesDiffer);
            int none = Images.Count(i => i.State == CarImageState.NoKitCopy);
            return L.T("Testata ", "Head unit ") + (SwVersion.Length > 0 ? SwVersion : L.T("(versione non letta)", "(version not read)"))
                + L.T(", marca ", ", brand ") + Brand
                + L.T(" - casella: ", " - tile: ") + (Tile.Length > 0 ? Tile : L.T("NON installata e non in funzione", "NOT installed and not running"))
                + L.T(" - kit con copie di fabbrica: ", " - kits with factory copies: ") + (KitsFound.Count > 0 ? string.Join(", ", KitsFound) : L.T("nessuno", "none"))
                + "\n" + Images.Count + L.T(" immagini: ", " images: ") + changed + L.T(" cambiate, ", " changed, ") + orig + L.T(" originali, ", " original, ")
                + none + L.T(" senza copie di kit", " without kit copies") + (differ > 0 ? ", " + differ + L.T(" con copie diverse", " with copies that differ") : "");
        }
    }

    /// <summary>One row of the page-6 table: an image of the head unit and/or one of the folder to install.</summary>
    public sealed class LookRow
    {
        public string Rel { get; set; } = "";
        public CarImage? Car { get; set; }
        public byte[]? New { get; set; }
        public PngInfo? NewInfo { get; set; }
        public string Note { get; set; } = "";
        /// <summary>The new image cannot be installed as it is (size different from the head unit's file).</summary>
        public bool Blocking { get; set; }
    }

    /// <summary>
    /// READ ONLY on the head unit: the CarLife / Baidu images (the same folders and names as aa-menu-look's install.sh and
    /// list-images.sh), the factory copies the kits keep in /opt/aa, and whether the tile is there. On the PC: the copies
    /// read (folder "vetture") and the images saved as default for a brand + software version ("immagini-predefinite").
    /// </summary>
    public static class CarImages
    {
        public const string LookBackup = "/opt/aa/menu-look-backup";
        public const string IconBackup = "/opt/aa/icone-aa-backup";
        public const string SoloCBackup = "/opt/aa/solo-c-backup";
        /// <summary>Older menu kits: install.sh refuses to run while one is there.</summary>
        public static readonly string[] OldMenuKits = { "/opt/aa/menu-prima", "/opt/aa/menu-prima-bmw" };

        /// <summary>Folder name for a brand + head-unit software version, e.g. mini_NBTevo_Y21432J.</summary>
        public static string Key(string brand, string swVersion)
        {
            string raw = brand + "_" + (swVersion.Length > 0 ? swVersion : "unknown");
            var sb = new StringBuilder();
            foreach (char c in raw)
            {
                sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.' ? c : '_');
            }
            return sb.ToString();
        }

        /// <summary>One omap shell line that lists the CarLife / Baidu files of the brand's folders (as list-images.sh).</summary>
        public static string FindLine(string brand)
        {
            var sb = new StringBuilder();
            foreach (string top in TileKits.ImageTops(brand))
            {
                string d = HeadUnit.HmiRo + "/" + top;
                sb.Append("if [ -d " + d + " ]; then find " + d + " -type f \\( -iname \"*carlife*\" -o -iname \"*baidu*\" -o -iname \"*batterie_error*\" \\) 2>/dev/null; fi; ");
            }
            sb.Append("echo FIND-DONE");
            return sb.ToString();
        }

        /// <summary>PNG paths (relative to /opt/hmi/ID5/data/ro) from the output of FindLine, sorted, no duplicates.</summary>
        public static List<string> ParseFound(string output)
        {
            string prefix = HeadUnit.HmiRo + "/";
            return output.Replace("\r", "").Split('\n')
                .Select(l => l.Trim())
                .Where(l => l.StartsWith(prefix, StringComparison.Ordinal) && l.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                .Select(l => l.Substring(prefix.Length))
                .Distinct()
                .OrderBy(l => l, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>One omap shell line that lists the copies the kits keep and the older menu kits.</summary>
        public static string BackupLine()
        {
            var sb = new StringBuilder();
            foreach (string d in new[] { LookBackup + "/ro", IconBackup, SoloCBackup })
            {
                sb.Append("if [ -d " + d + " ]; then find " + d + " -type f 2>/dev/null; fi; ");
            }
            foreach (string o in OldMenuKits)
            {
                sb.Append("if [ -d " + o + " ]; then echo OLDKIT " + o + "; fi; ");
            }
            sb.Append("echo BK-DONE");
            return sb.ToString();
        }

        /// <summary>
        /// Copies kept by the kits, by image path: aa-menu-look keeps /opt/aa/menu-look-backup/ro/&lt;path&gt;; icone-aa keeps
        /// /opt/aa/icone-aa-backup/&lt;path with / turned into _&gt; listed in its elenco.txt ("copy path"); solo-c keeps
        /// /opt/aa/solo-c-backup/cp_baidu_mono.png for the Media/Radio picture only.
        /// </summary>
        public static Dictionary<string, List<KitCopy>> ParseBackups(string findOutput, string iconeElenco)
        {
            var map = new Dictionary<string, List<KitCopy>>(StringComparer.Ordinal);
            void Add(string rel, string kit, string path)
            {
                if (!map.TryGetValue(rel, out List<KitCopy>? l))
                {
                    l = new List<KitCopy>();
                    map[rel] = l;
                }
                l.Add(new KitCopy { Kit = kit, OmapPath = path });
            }
            var files = new HashSet<string>(findOutput.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("/", StringComparison.Ordinal)), StringComparer.Ordinal);
            string lookRo = LookBackup + "/ro/";
            foreach (string f in files.Where(f => f.StartsWith(lookRo, StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal))
            {
                Add(f.Substring(lookRo.Length), "aa-menu-look", f);
            }
            foreach (string line in iconeElenco.Replace("\r", "").Split('\n'))
            {
                string[] p = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length != 2)
                {
                    continue;
                }
                string path = IconBackup + "/" + p[0];
                if (files.Contains(path))
                {
                    Add(p[1], "icone-aa", path);
                }
            }
            string solo = SoloCBackup + "/cp_baidu_mono.png";
            if (files.Contains(solo))
            {
                Add(TileKits.MediaPicture, "solo-c", solo);
            }
            return map;
        }

        public static List<string> OldKitsFound(string findOutput)
        {
            return findOutput.Replace("\r", "").Split('\n').Select(l => l.Trim())
                .Where(l => l.StartsWith("OLDKIT ", StringComparison.Ordinal)).Select(l => l.Substring(7)).ToList();
        }

        /// <summary>State of an image from its bytes and the copies the kits keep (all bytes compared, nothing assumed).</summary>
        public static CarImageState Evaluate(byte[] current, IReadOnlyList<byte[]> copies)
        {
            if (copies.Count == 0)
            {
                return CarImageState.NoKitCopy;
            }
            List<string> distinct = copies.Select(Hash.Sha256).Distinct().ToList();
            if (distinct.Count > 1)
            {
                return CarImageState.CopiesDiffer;
            }
            return Hash.Sha256(current) == distinct[0] ? CarImageState.Original : CarImageState.Changed;
        }

        /// <summary>
        /// READ ONLY. Lists, downloads and checks the CarLife / Baidu images of the brand's folders and the copies the
        /// kits keep; nothing is written on the head unit. A copy of what was read is kept on the PC.
        /// </summary>
        public static CarRead Read(HeadUnit hu, string brand, string swVersion)
        {
            Log.Section(L.T("Immagini della testata (sola lettura, marca ", "Head unit images (read only, brand ") + brand + ")");
            var car = new CarRead { Brand = brand, SwVersion = swVersion, When = DateTime.Now };
            car.Tile = TileKits.TilePresence(hu);
            CmdResult found = hu.OmapShell(FindLine(brand), 60, null, true);
            if (!found.Text.Contains("FIND-DONE"))
            {
                throw new StepException(L.T("Elenco delle immagini della testata non riuscito (vedi log).", "Listing the head unit images failed (see the log)."));
            }
            List<string> rels = ParseFound(found.Text);
            Log.Write(L.T("Immagini CarLife/Baidu trovate: ", "CarLife/Baidu images found: ") + rels.Count);
            CmdResult bk = hu.OmapShell(BackupLine(), 60, null, true);
            if (!bk.Text.Contains("BK-DONE"))
            {
                throw new StepException(L.T("Elenco delle copie dei kit non riuscito (vedi log).", "Listing the kit copies failed (see the log)."));
            }
            byte[]? elenco = hu.Download(IconBackup + "/elenco.txt");
            Dictionary<string, List<KitCopy>> copies = ParseBackups(bk.Text, elenco != null ? Encoding.UTF8.GetString(elenco) : "");
            car.KitsFound = copies.Values.SelectMany(v => v).Select(c => c.Kit).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToList();
            foreach (string o in OldKitsFound(bk.Text))
            {
                car.KitsFound.Add(L.T("vecchio kit del menu ", "old menu kit ") + o);
            }
            int n = 0;
            foreach (string rel in rels)
            {
                n++;
                byte[]? cur = hu.Download(HeadUnit.HmiRo + "/" + rel);
                if (cur == null)
                {
                    Log.Write(L.T("sparita durante la lettura: ", "gone while reading: ") + rel);
                    continue;
                }
                var img = new CarImage { Rel = rel, Current = cur, Info = TileKits.ReadPng(cur) };
                if (copies.TryGetValue(rel, out List<KitCopy>? kc))
                {
                    foreach (KitCopy c in kc)
                    {
                        byte[]? d = hu.Download(c.OmapPath);
                        if (d != null)
                        {
                            img.Copies.Add(new KitCopy { Kit = c.Kit, OmapPath = c.OmapPath, Data = d });
                        }
                    }
                }
                img.State = Evaluate(cur, img.Copies.Select(c => c.Data).ToList());
                Log.Write(n + "/" + rels.Count + " " + rel + ": " + (img.Info != null ? img.Info.Width + " x " + img.Info.Height : "non PNG") + ", " + img.StateText);
                car.Images.Add(img);
            }
            SaveRead(car);
            Log.Write(car.Summary());
            return car;
        }

        /// <summary>Folder on the PC with the last read of a brand + software version (current files and kit copies).</summary>
        public static string ReadFolder(string key)
        {
            return Path.Combine(AppPaths.Sub("vetture"), key);
        }

        private static void SaveRead(CarRead car)
        {
            try
            {
                string root = ReadFolder(car.Key);
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
                foreach (CarImage i in car.Images)
                {
                    Write(Path.Combine(root, "in-vettura", "images"), i.Rel, i.Current);
                    foreach (KitCopy c in i.Copies)
                    {
                        Write(Path.Combine(root, "copie-di-fabbrica", c.Kit, "images"), i.Rel, c.Data);
                    }
                }
                File.WriteAllText(Path.Combine(root, "lettura.txt"), car.When.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + car.Summary().Replace("\n", "\r\n") + "\r\n\r\n"
                    + string.Join("\r\n", car.Images.Select(i => i.Rel + "  " + (i.Info != null ? i.Info.Width + "x" + i.Info.Height : "-") + "  " + Hash.Sha256(i.Current) + "  " + i.StateText)) + "\r\n");
                Log.Write(L.T("Copia della lettura sul PC: ", "Copy of the read on the PC: ") + root);
            }
            catch (Exception ex)
            {
                Log.Write(L.T("Copia della lettura sul PC non riuscita: ", "Copy of the read on the PC failed: ") + ex.Message);
            }
        }

        private static void Write(string root, string rel, byte[] data)
        {
            string path = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, data);
        }

        // ------------------------------------------------------------------ default images per brand + software version

        public static string DefaultsRoot
        {
            get { return AppPaths.Sub("immagini-predefinite"); }
        }

        /// <summary>Folder of the default images of a brand + software version (it holds images/...); may not exist.</summary>
        public static string DefaultFolder(string key)
        {
            return Path.Combine(DefaultsRoot, key);
        }

        /// <summary>Number of PNGs saved as default for that key (0: none).</summary>
        public static int DefaultCount(string key)
        {
            string d = Path.Combine(DefaultFolder(key), "images");
            return Directory.Exists(d) ? Directory.GetFiles(d, "*.png", SearchOption.AllDirectories).Length : 0;
        }

        /// <summary>When the default images of that key were saved (from info.txt), or "".</summary>
        public static string DefaultDate(string key)
        {
            string f = Path.Combine(DefaultFolder(key), "info.txt");
            if (!File.Exists(f))
            {
                return "";
            }
            string first = File.ReadLines(f).FirstOrDefault() ?? "";
            return first.StartsWith("saved ", StringComparison.Ordinal) ? first.Substring(6) : "";
        }

        /// <summary>
        /// Saves the images (keys "images/&lt;path&gt;", as CollectImages gives them) as the default of a brand + software
        /// version, replacing the previous ones. Written in a new folder, read back and compared, then swapped in.
        /// </summary>
        public static int SaveDefault(string brand, string swVersion, Dictionary<string, byte[]> images)
        {
            if (swVersion.Length == 0)
            {
                throw new StepException(L.T("Versione software della testata non letta: non so a che vettura associare le immagini.",
                    "Head unit software version not read: no car to file the images under."));
            }
            if (images.Count == 0)
            {
                throw new StepException(L.T("Nessuna immagine da salvare.", "No images to save."));
            }
            string key = Key(brand, swVersion);
            string dest = DefaultFolder(key);
            string tmp = dest + ".new";
            if (Directory.Exists(tmp))
            {
                Directory.Delete(tmp, true);
            }
            var info = new StringBuilder();
            info.Append("saved " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\r\n");
            info.Append("brand " + brand + "\r\n");
            info.Append("software " + swVersion + "\r\n");
            foreach (KeyValuePair<string, byte[]> kv in images.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                string rel = kv.Key.StartsWith("images/", StringComparison.Ordinal) ? kv.Key.Substring(7) : kv.Key;
                Write(Path.Combine(tmp, "images"), rel, kv.Value);
                byte[] back = File.ReadAllBytes(Path.Combine(tmp, "images", rel.Replace('/', Path.DirectorySeparatorChar)));
                if (!back.SequenceEqual(kv.Value))
                {
                    Directory.Delete(tmp, true);
                    throw new StepException(L.T("Salvataggio di ", "Saving ") + rel + L.T(" non riuscito: nulla cambiato.", " failed: nothing changed."));
                }
                info.Append(Hash.Sha256(kv.Value) + "  " + rel + "\r\n");
            }
            File.WriteAllText(Path.Combine(tmp, "info.txt"), info.ToString());
            if (Directory.Exists(dest))
            {
                Directory.Delete(dest, true);
            }
            Directory.Move(tmp, dest);
            Log.Write(L.T("Immagini predefinite per ", "Default images for ") + brand + " / " + swVersion + ": " + images.Count + " -> " + dest);
            return images.Count;
        }

        // ------------------------------------------------------------------ NBT-AAD icons (NbtAad_ALL_Images.zip)

        /// <summary>PNG entries of an images zip by name (folders kept, "/" separators); empty for null or a bad zip.</summary>
        public static Dictionary<string, byte[]> ZipPngs(byte[]? zip)
        {
            var map = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            if (zip == null)
            {
                return map;
            }
            try
            {
                using var z = new System.IO.Compression.ZipArchive(new MemoryStream(zip), System.IO.Compression.ZipArchiveMode.Read);
                foreach (System.IO.Compression.ZipArchiveEntry e in z.Entries)
                {
                    if (!e.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    using var ms = new MemoryStream();
                    using (Stream st = e.Open())
                    {
                        st.CopyTo(ms);
                    }
                    map[e.FullName.Replace('\\', '/')] = ms.ToArray();
                }
            }
            catch (InvalidDataException)
            {
                map.Clear();
            }
            return map;
        }

        /// <summary>NbtAad_ALL_Images.zip of the last install with changed icons on that car (brand + software version).</summary>
        public static string AadIconsFile(string key)
        {
            return Path.Combine(DefaultFolder(key), "NbtAad_ALL_Images.zip");
        }

        public static byte[]? SavedAadIcons(string key)
        {
            string f = AadIconsFile(key);
            return key.Length > 0 && File.Exists(f) ? File.ReadAllBytes(f) : null;
        }

        /// <summary>When the NBT-AAD icons of that car were saved, or "".</summary>
        public static string SavedAadIconsDate(string key)
        {
            string f = AadIconsFile(key);
            return key.Length > 0 && File.Exists(f) ? File.GetLastWriteTime(f).ToString("yyyy-MM-dd HH:mm") : "";
        }

        /// <summary>Keeps the icons just installed on that car as its last change: written, read back, compared.</summary>
        public static void SaveAadIcons(string key, byte[] zip)
        {
            if (key.Length == 0)
            {
                return;
            }
            string f = AadIconsFile(key);
            Directory.CreateDirectory(Path.GetDirectoryName(f)!);
            string tmp = f + ".new";
            File.WriteAllBytes(tmp, zip);
            if (!File.ReadAllBytes(tmp).SequenceEqual(zip))
            {
                File.Delete(tmp);
                throw new StepException(L.T("Salvataggio delle icone sul PC non riuscito.", "Saving the icons on the PC failed."));
            }
            File.Move(tmp, f, true);
            Log.Write(L.T("Icone di NBT-AAD di questa vettura salvate sul PC (ultima modifica): ", "NBT-AAD icons of this car saved on the PC (last change): ") + f + " (" + Hash.Sha256(zip) + ")");
        }

        /// <summary>
        /// Rows for the NBT-AAD icon check: every PNG of the zip on the head unit, of the zip to install and of the one
        /// saved for that car, by name, with what the install changes for each.
        /// </summary>
        public static List<(string Name, byte[]? Car, byte[]? Insert, byte[]? Saved, string Note)> IconRows(byte[]? carZip, byte[] insertZip, byte[]? savedZip)
        {
            Dictionary<string, byte[]> car = ZipPngs(carZip);
            Dictionary<string, byte[]> ins = ZipPngs(insertZip);
            Dictionary<string, byte[]> sav = ZipPngs(savedZip);
            var rows = new List<(string, byte[]?, byte[]?, byte[]?, string)>();
            foreach (string n in car.Keys.Concat(ins.Keys).Concat(sav.Keys).Distinct().OrderBy(x => x, StringComparer.Ordinal))
            {
                car.TryGetValue(n, out byte[]? c);
                ins.TryGetValue(n, out byte[]? i);
                sav.TryGetValue(n, out byte[]? s);
                string note;
                if (i == null)
                {
                    note = L.T("non c'e' tra quelle da inserire: sparisce dalla testata", "not among the ones to install: it goes from the head unit");
                }
                else if (c == null)
                {
                    note = carZip == null ? L.T("nuova (sulla testata non c'e' il plugin)", "new (no plugin on the head unit)") : L.T("nuova: sulla testata non c'e'", "new: not on the head unit");
                }
                else if (c.SequenceEqual(i))
                {
                    note = L.T("uguale a quella in vettura", "same as in the car");
                }
                else
                {
                    note = L.T("CAMBIA rispetto a quella in vettura", "CHANGES from the one in the car");
                }
                if (savedZip != null && i != null)
                {
                    note += s != null && s.SequenceEqual(i) ? L.T("; uguale all'ultima modifica salvata", "; same as the last change saved")
                        : L.T("; DIVERSA dall'ultima modifica salvata", "; DIFFERENT from the last change saved");
                }
                rows.Add((n, c, i, s, note));
            }
            return rows;
        }

        // ------------------------------------------------------------------ table of page 6

        /// <summary>
        /// Rows of the page-6 table: every image of the head unit read (when car is given) and every image of the folder
        /// to install (keys "images/&lt;path&gt;"), joined by path, with a note when the new one cannot go as it is.
        /// </summary>
        public static List<LookRow> BuildRows(CarRead? car, Dictionary<string, byte[]> newImages)
        {
            var rows = new Dictionary<string, LookRow>(StringComparer.Ordinal);
            if (car != null)
            {
                foreach (CarImage i in car.Images)
                {
                    rows[i.Rel] = new LookRow { Rel = i.Rel, Car = i };
                }
            }
            foreach (KeyValuePair<string, byte[]> kv in newImages)
            {
                string rel = kv.Key.StartsWith("images/", StringComparison.Ordinal) ? kv.Key.Substring(7) : kv.Key;
                if (!rows.TryGetValue(rel, out LookRow? r))
                {
                    r = new LookRow { Rel = rel };
                    rows[rel] = r;
                }
                r.New = kv.Value;
                r.NewInfo = TileKits.ReadPng(kv.Value);
            }
            foreach (LookRow r in rows.Values)
            {
                if (r.New == null || car == null)
                {
                    continue;
                }
                if (r.Car == null)
                {
                    r.Note = L.T("non c'e' sulla testata: verra' saltata", "not on the head unit: it will be skipped");
                }
                else if (r.Car.Info != null && r.NewInfo != null && (r.Car.Info.Width != r.NewInfo.Width || r.Car.Info.Height != r.NewInfo.Height))
                {
                    r.Note = L.T("MISURA DIVERSA: la nuova e' " + r.NewInfo.Width + " x " + r.NewInfo.Height + ", sulla testata " + r.Car.Info.Width + " x " + r.Car.Info.Height,
                        "SIZE DIFFERS: the new one is " + r.NewInfo.Width + " x " + r.NewInfo.Height + ", on the head unit " + r.Car.Info.Width + " x " + r.Car.Info.Height);
                    r.Blocking = true;
                }
                else if (r.New.SequenceEqual(r.Car.Current))
                {
                    r.Note = L.T("gia' in vettura", "already in the car");
                }
            }
            return rows.Values.OrderBy(r => r.Rel, StringComparer.Ordinal).ToList();
        }
    }
}
