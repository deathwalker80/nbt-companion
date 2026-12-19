using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace NbtCompanion.Core
{
    /// <summary>
    /// Preset of this build: the look of DeathWalkeR's MINI F60, embedded as preset-f60.zip (only when the file
    /// Preset\preset-f60.zip is there at build time; it is not in the repository). Contents: images/ with the same layout
    /// as the images/ of aa-menu-look, NbtAad_ALL_Images.zip with the colour icons of NBT-AAD, SHA256SUMS of both.
    /// At the first start of this version the app takes it as its settings: brand mini, label "Android Auto", these
    /// images for page 6, these colour icons for page 3, entries in MINI Connected, tile in follow mode.
    /// </summary>
    public static class Preset
    {
        public const string Name = "F60 DeathWalkeR 1";
        private const string Resource = "preset-f60.zip";
        private const string IconsEntry = "NbtAad_ALL_Images.zip";

        private static byte[]? _zip;
        private static bool _read;

        public static bool Available
        {
            get { return Zip() != null; }
        }

        public static string Folder
        {
            get { return AppPaths.Sub("preset-f60"); }
        }

        public static string ImagesFolder
        {
            get { return Path.Combine(Folder, "images"); }
        }

        private static byte[]? Zip()
        {
            if (!_read)
            {
                _read = true;
                using Stream? s = typeof(Preset).Assembly.GetManifestResourceStream(Resource);
                if (s != null)
                {
                    using var m = new MemoryStream();
                    s.CopyTo(m);
                    _zip = m.ToArray();
                }
            }
            return _zip;
        }

        /// <summary>Entries of the embedded zip, checked against its SHA256SUMS. Throws if anything does not match.</summary>
        private static Dictionary<string, byte[]> Entries()
        {
            byte[] zip = Zip() ?? throw new StepException(L.T("Questa build non contiene il preset della F60.", "This build has no F60 preset."));
            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            using (var z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry e in z.Entries)
                {
                    if (e.FullName.EndsWith("/", StringComparison.Ordinal) || e.Length == 0)
                    {
                        continue;
                    }
                    using Stream s = e.Open();
                    using var m = new MemoryStream();
                    s.CopyTo(m);
                    files[e.FullName.Replace('\\', '/')] = m.ToArray();
                }
            }
            if (!files.TryGetValue("SHA256SUMS", out byte[]? sums))
            {
                throw new StepException(L.T("Preset della F60 senza SHA256SUMS: non lo uso.", "F60 preset without SHA256SUMS: not used."));
            }
            var listed = new HashSet<string>(StringComparer.Ordinal);
            foreach (string line in Encoding.ASCII.GetString(sums).Split('\n'))
            {
                string t = line.Trim();
                if (t.Length == 0)
                {
                    continue;
                }
                int sp = t.IndexOf(' ');
                if (sp != 64)
                {
                    throw new StepException(L.T("SHA256SUMS del preset non leggibile: non lo uso.", "Preset SHA256SUMS not readable: not used."));
                }
                string sha = t.Substring(0, 64);
                string name = t.Substring(sp).TrimStart(' ', '*');
                if (!files.TryGetValue(name, out byte[]? data) || !string.Equals(Hash.Sha256(data), sha, StringComparison.OrdinalIgnoreCase))
                {
                    throw new StepException(L.T("Preset della F60 rovinato (" + name + "): non lo uso.", "F60 preset damaged (" + name + "): not used."));
                }
                listed.Add(name);
            }
            foreach (string name in files.Keys)
            {
                if (name != "SHA256SUMS" && !listed.Contains(name))
                {
                    throw new StepException(L.T("Preset della F60 con un file fuori elenco (" + name + "): non lo uso.", "F60 preset with an unlisted file (" + name + "): not used."));
                }
            }
            return files;
        }

        /// <summary>Writes the preset images to the PC (folder preset-f60) and reads them back; returns the folder for page 6.</summary>
        public static string ExtractImages()
        {
            Dictionary<string, byte[]> files = Entries();
            string root = Folder;
            int n = 0;
            foreach (KeyValuePair<string, byte[]> f in files.Where(x => x.Key.StartsWith("images/", StringComparison.Ordinal)))
            {
                string path = Path.Combine(root, f.Key.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(f.Value))
                {
                    File.WriteAllBytes(path, f.Value);
                }
                if (!File.ReadAllBytes(path).SequenceEqual(f.Value))
                {
                    throw new StepException(L.T("Immagine del preset scritta male sul PC: ", "Preset image written wrong on the PC: ") + path);
                }
                n++;
            }
            // nothing else may sit in the preset folder: page 6 installs every PNG it finds there
            foreach (string extra in Directory.GetFiles(ImagesFolder, "*", SearchOption.AllDirectories))
            {
                string rel = "images/" + Path.GetRelativePath(ImagesFolder, extra).Replace('\\', '/');
                if (!files.ContainsKey(rel))
                {
                    File.Delete(extra);
                    Log.Write("Preset F60: tolto dalla cartella un file che non e' del preset: " + rel);
                }
            }
            Log.Write("Preset F60 (" + Name + "): " + n + " immagini in " + ImagesFolder);
            return ImagesFolder;
        }

        /// <summary>The colour icons of NBT-AAD in the preset.</summary>
        public static byte[] ColorIcons()
        {
            Dictionary<string, byte[]> files = Entries();
            if (!files.TryGetValue(IconsEntry, out byte[]? icons))
            {
                throw new StepException(L.T("Il preset della F60 non ha le icone a colori.", "The F60 preset has no colour icons."));
            }
            return icons;
        }

        /// <summary>
        /// Puts the preset colour icons where page 3 looks for them (the colour copy kept on the PC). A different copy
        /// already there is kept aside as NbtAad_ALL_Images.zip.prima-preset.
        /// </summary>
        public static void InstallColorIcons()
        {
            byte[] icons = ColorIcons();
            string f = AppPaths.ColorIconsFile;
            if (File.Exists(f))
            {
                byte[] old = File.ReadAllBytes(f);
                if (old.SequenceEqual(icons))
                {
                    return;
                }
                File.WriteAllBytes(f + ".prima-preset", old);
                Log.Write("Icone a colori sul PC diverse da quelle del preset: copia in " + f + ".prima-preset (" + Hash.Sha256(old) + ")");
            }
            File.WriteAllBytes(f, icons);
            if (!File.ReadAllBytes(f).SequenceEqual(icons))
            {
                throw new StepException(L.T("Icone a colori del preset scritte male sul PC: ", "Preset colour icons written wrong on the PC: ") + f);
            }
            Log.Write("Icone a colori del preset (" + Hash.Sha256(icons) + ") in " + f);
        }

        /// <summary>
        /// First start of a build with this preset: settings as on the F60. Done once per preset name, so later changes
        /// made by the user stay. Errors are logged and leave the settings as they were.
        /// </summary>
        public static void ApplyFirstRun(Settings s)
        {
            if (!Available || s.PresetApplied == Name)
            {
                return;
            }
            try
            {
                string images = ExtractImages();
                InstallColorIcons();
                s.Brand = "mini";
                s.MenuLookLabel = "Android Auto";
                s.MenuLookImages = images;
                s.ColorIcons = true;
                s.MenuInConnected = true;
                s.TileMode = "follow";
                s.PresetApplied = Name;
                s.Save();
                Log.Write("Preset " + Name + " applicato: marca mini, testo \"Android Auto\", immagini " + images
                    + ", icone a colori, voci in MINI Connected, casella follow");
            }
            catch (Exception ex) when (ex is StepException || ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
            {
                Log.Write("ERRORE preset F60 non applicato: " + ex.Message);
            }
        }
    }
}
