using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace NbtCompanion.Core
{
    /// <summary>
    /// Read-only copy, on this PC, of the two files where the head unit keeps its activation codes (FSC). The paths are the ones
    /// in st1ng/nbtevo-carplay-advanced issue #122. The codes belong to the car: they never go in the diagnostics ZIP, and the
    /// app does not write them back (nobody has shown on a car that this restores them).
    /// </summary>
    public static class FscCopy
    {
        /// <summary>Main file, on hu-omap.</summary>
        public const string Main = "/var/opt/sys/persistence/early/pers_NBTCarHUSwt";

        /// <summary>Second copy, on hu-jacinto.</summary>
        public const string Second = "/var/opt/sys/persistence/kiss/SWT";

        public sealed class Result
        {
            public string Folder { get; set; } = "";
            public List<string> Saved { get; } = new List<string>();
            public List<string> Missing { get; } = new List<string>();

            public bool Complete
            {
                get { return Saved.Count == 2; }
            }

            public string Text()
            {
                if (Saved.Count == 0)
                {
                    return L.T("Codici FSC NON copiati: ", "FSC codes NOT copied: ") + string.Join("; ", Missing) + ".";
                }
                return L.T("Codici FSC copiati sul PC (", "FSC codes copied to the PC (") + string.Join(", ", Saved) + "): " + Folder
                    + (Missing.Count > 0 ? "\n" + L.T("Copia incompleta: ", "Incomplete copy: ") + string.Join("; ", Missing) + "." : "")
                    + "\n" + L.T("Sono i codici della tua auto: non pubblicarli. NBT Companion non li riscrive sulla testata.",
                        "They are your car's codes: do not post them. NBT Companion does not write them back to the head unit.");
            }
        }

        public static Result Save(HeadUnit hu, string vin)
        {
            var r = new Result();
            Log.Section(L.T("Copia dei codici FSC (sola lettura)", "Copy of the FSC codes (read only)"));
            byte[]? main = Read(hu, Main, true, r);
            byte[]? second = Read(hu, Second, false, r);
            if (main == null && second == null)
            {
                Log.Write(r.Text());
                return r;
            }
            r.Folder = Path.Combine(AppPaths.PcBackup, "FSC-" + (vin.Length > 0 ? vin + "-" : "") + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(r.Folder);
            var note = new StringBuilder();
            note.AppendLine("NBT Companion " + AppInfo.Version + " - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + (vin.Length > 0 ? " - VIN " + vin : ""));
            note.AppendLine(L.T("Copia dei file dove la testata tiene i codici FSC. Privati: valgono per questa auto, non pubblicarli.",
                "Copy of the files where the head unit keeps its FSC codes. Private: they belong to this car, do not post them."));
            note.AppendLine(L.T("Che rimetterli sulla testata ripristini i codici non e' provato su un'auto.",
                "It is not proven on a car that putting them back restores the codes."));
            note.AppendLine("https://github.com/st1ng/nbtevo-carplay-advanced/issues/122");
            foreach ((string path, byte[]? data) in new[] { (Main, main), (Second, second) })
            {
                if (data == null)
                {
                    continue;
                }
                string name = path.Substring(path.LastIndexOf('/') + 1);
                string file = Path.Combine(r.Folder, name);
                File.WriteAllBytes(file, data);
                if (!File.ReadAllBytes(file).SequenceEqual(data))
                {
                    throw new StepException(L.T("La copia sul PC non e' uguale al file letto: ", "The copy on the PC differs from the file read: ") + file);
                }
                r.Saved.Add(name);
                note.AppendLine(name + "  <-  " + (path == Main ? "hu-omap:" : "hu-jacinto:") + path + "  (" + data.Length + " byte, sha256 " + Hash.Sha256(data) + ")");
            }
            File.WriteAllText(Path.Combine(r.Folder, "README.txt"), note.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n"));
            Log.Write(r.Text());
            return r;
        }

        /// <summary>One file read twice: it is kept only when both readings are the same and not empty.</summary>
        private static byte[]? Read(HeadUnit hu, string path, bool omap, Result r)
        {
            string name = path.Substring(path.LastIndexOf('/') + 1);
            CmdResult there = On(hu, "test -f " + path + " && echo YES", omap, 20);
            if (there.TimedOut || !there.Text.Contains("YES"))
            {
                r.Missing.Add(name + (there.TimedOut ? L.T(": nessuna risposta", ": no answer") : L.T(": non presente sulla testata", ": not on the head unit")));
                return null;
            }
            CmdResult a = On(hu, "cat " + path, omap, 60);
            CmdResult b = On(hu, "cat " + path, omap, 60);
            if (a.TimedOut || b.TimedOut || a.Exit != 0 || b.Exit != 0 || !a.Output.SequenceEqual(b.Output))
            {
                r.Missing.Add(name + L.T(": due letture diverse o non riuscite", ": two readings differ or failed"));
                return null;
            }
            if (a.Output.Length == 0)
            {
                r.Missing.Add(name + L.T(": vuoto sulla testata", ": empty on the head unit"));
                return null;
            }
            return a.Output;
        }

        private static CmdResult On(HeadUnit hu, string cmd, bool omap, int seconds)
        {
            return omap ? hu.OmapShell(cmd, seconds, null, true) : hu.Run(cmd, seconds, null, true);
        }
    }
}
