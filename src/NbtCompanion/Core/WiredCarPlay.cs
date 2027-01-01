using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace NbtCompanion.Core
{
    /// <summary>One in-memory patch of bw0711/nbt-evo-wired-carplay (conn-patch/gen_tab.py): the function around it must
    /// be byte for byte the one it was made for, otherwise conn_patch leaves it out.</summary>
    public sealed class WiredPatch
    {
        public string Name { get; set; } = "";
        public string What { get; set; } = "";
        /// <summary>Path on hu-omap of the program or library the patch is in.</summary>
        public string Path { get; set; } = "";
        public uint ContextStart { get; set; }
        public uint ContextEnd { get; set; }
        /// <summary>SHA-256 of the context in NBTevo_N18032I (gen_tab.py KNOWN).</summary>
        public string KnownSha { get; set; } = "";
    }

    /// <summary>Result of the read-only check of wired CarPlay on this head unit.</summary>
    public sealed class WiredCheck
    {
        public string SwVersion { get; set; } = "";
        public bool CarPlayIni { get; set; }
        public int FormatLines { get; set; }
        public int PcmLines { get; set; }
        public string LibPath { get; set; } = "";
        public bool BackupPcm { get; set; }
        public bool BackupIap2 { get; set; }
        /// <summary>Files of the project already on the head unit (/var/opt/nbt-cp), "" when none.</summary>
        public string Installed { get; set; } = "";
        public bool AutostartOn { get; set; }
        public bool KillSwitch { get; set; }
        /// <summary>Other CarPlay mods found on the head unit.</summary>
        public List<string> OtherMods { get; } = new List<string>();
        /// <summary>Patch name -> compatible (its function is the one it was made for).</summary>
        public Dictionary<string, bool> Patches { get; } = new Dictionary<string, bool>();
        /// <summary>Where the copies of Connectivity and libconn_carplay.so went on the PC, "" when not saved.</summary>
        public string PcCopies { get; set; } = "";

        public bool TestedFirmware
        {
            get { return WiredCarPlay.TestedFirmwares.Contains(SwVersion); }
        }

        /// <summary>What the project's own installer would do on this unit, in plain words.</summary>
        public string Verdict
        {
            get
            {
                if (!CarPlayIni)
                {
                    return L.T("NON adatta: manca " + WiredCarPlay.CarPlayIni + " (la CarPlay di serie non risulta attiva su questa testata).",
                        "NOT suitable: " + WiredCarPlay.CarPlayIni + " is missing (factory CarPlay does not look active on this head unit).");
                }
                if (OtherMods.Count > 0)
                {
                    return L.T("ATTENZIONE: su questa testata c'e' gia' un'altra modifica della CarPlay (" + string.Join(", ", OtherMods) + "): insieme non sono provate.",
                        "WARNING: this head unit already has another CarPlay mod (" + string.Join(", ", OtherMods) + "): they are not tested together.");
                }
                bool w1 = Patches.TryGetValue("w1", out bool a) && a;
                bool any = Patches.Values.Any(v => v);
                if (!any)
                {
                    return L.T("NON adatta oggi: nessuna patch combacia con questo firmware, l'installatore del progetto si rifiuta (\"That case needs work first\").",
                        "NOT suitable today: no patch matches this firmware, the project's installer refuses (\"That case needs work first\").");
                }
                if (!w1)
                {
                    return L.T("Parziale: la patch w1 non combacia, la CarPlay via cavo andrebbe senza titoli dei brani su quadro e HUD.",
                        "Partial: patch w1 does not match, wired CarPlay would run without track names on the cluster and HUD.");
                }
                return TestedFirmware
                    ? L.T("Firmware fra quelli provati in auto (" + WiredCarPlay.TestedText + ") e patch w1 compatibile.",
                        "Firmware among the ones tried in a car (" + WiredCarPlay.TestedText + ") and patch w1 matches.")
                    : L.T("Patch compatibili, ma il firmware (" + (SwVersion.Length > 0 ? SwVersion : "?") + ") non e' fra quelli provati in auto (" + WiredCarPlay.TestedText + ").",
                        "Patches match, but the firmware (" + (SwVersion.Length > 0 ? SwVersion : "?") + ") is not among the ones tried in a car (" + WiredCarPlay.TestedText + ").");
            }
        }

        public string Report()
        {
            var sb = new StringBuilder();
            sb.Append(L.T("Firmware: ", "Firmware: ")).Append(SwVersion.Length > 0 ? SwVersion : "?")
                .Append(TestedFirmware ? L.T(" (provato in auto)", " (tried in a car)") : L.T(" (provati in auto: " + WiredCarPlay.TestedText + ")", " (tried in a car: " + WiredCarPlay.TestedText + ")")).Append("\r\n");
            sb.Append("carplay.ini: ").Append(CarPlayIni
                ? FormatLines + L.T(" righe FormatSupport, di cui PCM ", " FormatSupport lines, PCM ") + PcmLines
                    + "; LibPath " + (LibPath.Length > 0 ? LibPath : "-")
                    + L.T("; copia prima del PCM: ", "; backup before PCM: ") + (BackupPcm ? L.T("si", "yes") : "no")
                    + L.T("; copia prima di iAP2: ", "; backup before iAP2: ") + (BackupIap2 ? L.T("si", "yes") : "no")
                : L.T("non c'e'", "missing")).Append("\r\n");
            sb.Append(WiredCarPlay.Dir).Append(": ").Append(Installed.Length > 0 ? Installed : L.T("non installato", "not installed"))
                .Append(AutostartOn ? L.T(", avvio automatico ON", ", autostart ON") : "")
                .Append(KillSwitch ? L.T(", spento (disable)", ", switched off (disable)") : "").Append("\r\n");
            sb.Append(L.T("Altre modifiche CarPlay: ", "Other CarPlay mods: ")).Append(OtherMods.Count > 0 ? string.Join(", ", OtherMods) : L.T("nessuna", "none")).Append("\r\n");
            foreach (WiredPatch p in WiredCarPlay.PatchTable)
            {
                sb.Append(L.T("Patch ", "Patch ")).Append(p.Name).Append(" (").Append(p.What).Append("): ")
                    .Append(Patches.TryGetValue(p.Name, out bool ok) ? (ok ? L.T("COMPATIBILE", "MATCHES") : L.T("non combacia (altro firmware)", "does not match (other firmware)")) : L.T("non controllata", "not checked"))
                    .Append("\r\n");
            }
            if (PcCopies.Length > 0)
            {
                sb.Append(L.T("Copie per costruire conn_patch: ", "Copies to build conn_patch: ")).Append(PcCopies).Append("\r\n");
            }
            sb.Append(L.T("Esito: ", "Result: ")).Append(Verdict);
            return sb.ToString();
        }
    }

    /// <summary>
    /// Wired (USB) CarPlay of bw0711/nbt-evo-wired-carplay (GPL-3.0, first public 27/11/2026, works on three
    /// cars, see TestedFirmwares). This class only READS the head unit: carplay.ini, the project's folder, other CarPlay mods, and
    /// copies of /opt/conn/bin/Connectivity and libconn_carplay.so (the project's read-only "conn-pull"), checked against
    /// the patch table of conn-patch/gen_tab.py. Nothing is written to the head unit.
    /// </summary>
    public static class WiredCarPlay
    {
        public const string Repo = "bw0711/nbt-evo-wired-carplay";

        /// <summary>"Tested cars" of the project's README (04c09a9, 31/12/2026). On the last two only patch w1 fits.</summary>
        public static readonly string[] TestedFirmwares = { "NBTevo_N18032I", "NBTevo_U19384I", "NBTevo_Y22292I" };

        public static string TestedText
        {
            get { return string.Join(", ", TestedFirmwares); }
        }

        public const string CarPlayIni = "/var/opt/conn/carplay/carplay.ini";
        public const string Dir = "/var/opt/nbt-cp";
        public const string Connectivity = "/opt/conn/bin/Connectivity";
        public const string LibCarPlay = "/opt/conn/lib/carplay/devctrl/libconn_carplay.so";

        /// <summary>conn-patch/gen_tab.py at 2260c39 (02/12/2026): PATCHES and KNOWN.</summary>
        public static readonly WiredPatch[] PatchTable =
        {
            new WiredPatch
            {
                Name = "c1", What = "informationUpdateSessionStatus", Path = Connectivity, ContextStart = 0x603e1c, ContextEnd = 0x603ebc,
                KnownSha = "f6dc589b7512b859211ae9504d769e533f403c6f1afd45325e97c25314825110",
            },
            new WiredPatch
            {
                Name = "c2", What = "updateControllerAdded", Path = Connectivity, ContextStart = 0x608cc4, ContextEnd = 0x608d84,
                KnownSha = "fad652c6fd2b46810360f5d52fa43e09dee5e6c10d8d06e936d3e5d841666ce9",
            },
            new WiredPatch
            {
                Name = "w1", What = "handleSessionStart", Path = LibCarPlay, ContextStart = 0x293ac, ContextEnd = 0x294e0,
                KnownSha = "0de0d097f83cb18cfdb40a73ee8550d5547396940432546e376f5398fd1f9903",
            },
        };

        /// <summary>Other mods that also hook CarPlay's mm-ipod or plugins (paths from their own install scripts).</summary>
        private static readonly (string Path, string Name)[] OtherModPaths =
        {
            ("/opt/conn/bin/carplay/mm-ipod.real", "carplay-6wa (zelnkup), mm-ipod wrapped"),
            ("/opt/carplay-6wa", "carplay-6wa (zelnkup)"),
            ("/var/opt/carplay-advanced-backups", "nbtevo-carplay-advanced (st1ng)"),
            ("/var/opt/hmi/data/rw/Plugins/CarPlayMenu", "nbtevo-carplay-advanced (st1ng), CarPlayMenu plugin"),
        };

        /// <summary>The shell line of the read-only probe (no single quotes: it runs inside OmapShell).</summary>
        public static string ProbeLine()
        {
            var sb = new StringBuilder();
            sb.Append("if [ -f " + CarPlayIni + ".before-pcm ]; then echo NBTC-BAK-PCM; fi; ");
            sb.Append("if [ -f " + CarPlayIni + ".before-iap2 ]; then echo NBTC-BAK-IAP2; fi; ");
            sb.Append("if [ -d " + Dir + " ]; then echo NBTC-CPDIR-BEGIN; ls " + Dir + "; echo NBTC-CPDIR-END; fi; ");
            sb.Append("if [ -f " + Dir + "/autostart ]; then echo NBTC-AUTO-ON; fi; ");
            sb.Append("if [ -e " + Dir + "/disable ]; then echo NBTC-KILL; fi; ");
            for (int i = 0; i < OtherModPaths.Length; i++)
            {
                sb.Append("if [ -e " + OtherModPaths[i].Path + " ]; then echo NBTC-MOD-" + i + "; fi; ");
            }
            sb.Append("echo NBTC-PROBE-DONE");
            return sb.ToString();
        }

        /// <summary>Fills the check from the probe output (kept apart for the tests).</summary>
        public static void ApplyProbe(WiredCheck c, string text)
        {
            c.BackupPcm = text.Contains("NBTC-BAK-PCM");
            c.BackupIap2 = text.Contains("NBTC-BAK-IAP2");
            Match d = Regex.Match(text, @"NBTC-CPDIR-BEGIN\r?\n([\s\S]*?)NBTC-CPDIR-END");
            if (d.Success)
            {
                string[] files = d.Groups[1].Value.Split(new[] { '\r', '\n', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                c.Installed = files.Length > 0 ? string.Join(" ", files) : L.T("cartella vuota", "empty folder");
            }
            c.AutostartOn = text.Contains("NBTC-AUTO-ON");
            c.KillSwitch = text.Contains("NBTC-KILL");
            for (int i = 0; i < OtherModPaths.Length; i++)
            {
                if (Regex.IsMatch(text, @"^NBTC-MOD-" + i + @"\r?$", RegexOptions.Multiline))
                {
                    if (!c.OtherMods.Contains(OtherModPaths[i].Name))
                    {
                        c.OtherMods.Add(OtherModPaths[i].Name);
                    }
                }
            }
        }

        /// <summary>carplay.ini as make_pcm_ini.py / pcm-check read it: FormatSupport lines, PCM ones, the [iAP2] LibPath.</summary>
        public static void ApplyIni(WiredCheck c, byte[]? ini)
        {
            c.CarPlayIni = ini != null;
            if (ini == null)
            {
                return;
            }
            string t = Encoding.UTF8.GetString(ini).Replace("\r\n", "\n");
            string[] lines = t.Split('\n');
            c.FormatLines = lines.Count(l => l.StartsWith("FormatSupport=", StringComparison.Ordinal));
            c.PcmLines = lines.Count(l => l.Contains("Format:PCM"));
            string? lib = lines.FirstOrDefault(l => l.StartsWith("LibPath=", StringComparison.Ordinal));
            c.LibPath = lib != null ? lib.Substring("LibPath=".Length).Trim() : "";
        }

        /// <summary>Bytes at a virtual address of a 32-bit little-endian ELF (gen_tab.py load_map/read_va); null when
        /// the file is not such an ELF or the range is not inside one PT_LOAD segment.</summary>
        public static byte[]? ReadVa(byte[] elf, uint va, int n)
        {
            if (elf.Length < 0x34 || elf[0] != 0x7F || elf[1] != (byte)'E' || elf[2] != (byte)'L' || elf[3] != (byte)'F' || elf[4] != 1 || elf[5] != 1)
            {
                return null;
            }
            uint phoff = BitConverter.ToUInt32(elf, 0x1c);
            ushort phentsize = BitConverter.ToUInt16(elf, 0x2a);
            ushort phnum = BitConverter.ToUInt16(elf, 0x2c);
            for (int i = 0; i < phnum; i++)
            {
                long ph = phoff + (long)i * phentsize;
                if (ph + 20 > elf.Length)
                {
                    return null;
                }
                uint type = BitConverter.ToUInt32(elf, (int)ph);
                uint off = BitConverter.ToUInt32(elf, (int)ph + 4);
                uint vaddr = BitConverter.ToUInt32(elf, (int)ph + 8);
                uint filesz = BitConverter.ToUInt32(elf, (int)ph + 16);
                if (type == 1 && vaddr <= va && (ulong)va + (ulong)n <= (ulong)vaddr + filesz)
                {
                    long start = off + (long)(va - vaddr);
                    if (start < 0 || start + n > elf.Length)
                    {
                        return null;
                    }
                    return elf.AsSpan((int)start, n).ToArray();
                }
            }
            return null;
        }

        /// <summary>True when the patch's function in this file is the one it was made for (gen_tab.py).</summary>
        public static bool PatchMatches(WiredPatch p, byte[]? file)
        {
            if (file == null)
            {
                return false;
            }
            byte[]? ctx = ReadVa(file, p.ContextStart, (int)(p.ContextEnd - p.ContextStart));
            return ctx != null && Convert.ToHexString(SHA256.HashData(ctx)).ToLowerInvariant() == p.KnownSha;
        }

        /// <summary>Folder on the PC for the copies of one car (CarImages.Key).</summary>
        public static string PcFolder(string key)
        {
            string p = Path.Combine(AppPaths.Sub("carplay-via-cavo"), key.Length > 0 ? key : "unknown");
            Directory.CreateDirectory(p);
            return p;
        }

        /// <summary>The whole read-only check. Writes nothing to the head unit; keeps the two copies on the PC.</summary>
        public static WiredCheck Check(HeadUnit hu, string swVersion, string carKey)
        {
            Log.Section("CarPlay via cavo: controllo in sola lettura (" + Repo + ")");
            var c = new WiredCheck { SwVersion = swVersion };
            ApplyIni(c, hu.Download(CarPlayIni));
            CmdResult r = hu.OmapShell(ProbeLine(), 60, null, true);
            if (!r.Text.Contains("NBTC-PROBE-DONE"))
            {
                throw new StepException(L.T("Controllo non completato su hu-omap: ", "Check not completed on hu-omap: ") + r.All.Trim());
            }
            ApplyProbe(c, r.Text);
            byte[]? conn = hu.Download(Connectivity);
            byte[]? lib = hu.Download(LibCarPlay);
            foreach (WiredPatch p in PatchTable)
            {
                c.Patches[p.Name] = PatchMatches(p, p.Path == Connectivity ? conn : lib);
            }
            if (conn != null || lib != null)
            {
                string dir = PcFolder(carKey);
                if (conn != null)
                {
                    File.WriteAllBytes(Path.Combine(dir, "opt_conn_bin_Connectivity"), conn);
                }
                if (lib != null)
                {
                    File.WriteAllBytes(Path.Combine(dir, "opt_conn_lib_carplay_devctrl_libconn_carplay.so"), lib);
                }
                File.WriteAllText(Path.Combine(dir, "lettura.txt"),
                    "read " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\r\nsoftware " + swVersion + "\r\n"
                    + "Connectivity " + (conn != null ? conn.Length + " byte sha256 " + Hash.Sha256(conn) : "not read") + "\r\n"
                    + "libconn_carplay.so " + (lib != null ? lib.Length + " byte sha256 " + Hash.Sha256(lib) : "not read") + "\r\n"
                    + "These are the head unit's own programs: keep them private, never publish them.\r\n");
                c.PcCopies = dir;
            }
            foreach (string line in c.Report().Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                Log.Write(line);
            }
            return c;
        }
    }
}
