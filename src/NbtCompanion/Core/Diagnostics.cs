using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace NbtCompanion.Core
{
    /// <summary>
    /// Read-only collection of logs and state into a ZIP on the PC. Only commands and regular files: never raw devices
    /// (reading /dev/fs0 of the Jacinto rebooted the unit on 12/11; sysetadjread crashes there with SIGBUS).
    /// </summary>
    public static class Diagnostics
    {
        /// <summary>BMW writes it when it had to reformat the data partition of hu-omap.</summary>
        private const string ReformatMark = "/var/PARTITION_REFORMATTED.txt";

        /// <summary>BMW's crash counter. Saved as it is, not read: its format is not documented.</summary>
        private const string CrashCounter = "/var/opt/sys/persistence/early/pers_CSI_NBTRecoveryManager";

        private static readonly (string name, string cmd)[] Jacinto =
        {
            ("jacinto-uname.txt", "uname -a"),
            ("jacinto-net.txt", "ls /net"),
            ("jacinto-ifconfig.txt", "ifconfig"),
            ("jacinto-pidin.txt", "pidin"),
            ("jacinto-sloginfo.txt", "sloginfo"),
            ("jacinto-df.txt", "df -k"),
            ("jacinto-ls-persistence.txt", "ls -l " + FscCopy.Second),
        };

        private static readonly (string name, string cmd)[] OmapCmds =
        {
            ("omap-uname.txt", "uname -a"),
            ("omap-ifconfig.txt", "ifconfig"),
            ("omap-pfctl-rules.txt", "pfctl -s rules"),
            ("omap-pidin.txt", "pidin"),
            ("omap-sloginfo.txt", "sloginfo"),
            ("omap-df.txt", "df -k"),
            ("omap-ls-aa.txt", "ls -l /opt/aa/ /opt/hmi/ID5/data/ro/Plugins/NbtAad/ /opt/aa-tile/ /var/opt/aa-tile/ /var/opt/aa/ " + AadInstaller.PkgAppDir + "/ " + AadInstaller.PkgDataDir + "/"),
            ("omap-ls-hmi-ro.txt", "ls -l /opt/hmi/ID5/data/ro/"),
            ("omap-mnt.txt", "ls -l /mnt"),
            // names, sizes and dates only: the FSC files themselves are private and never go in the ZIP (FscCopy)
            ("omap-ls-persistence.txt", "ls -l " + ReformatMark + " " + CrashCounter + " " + FscCopy.Main + " /var/dump"),
        };

        private const string AadLog = "/dev/shmem/nbt-aad.log";

        /// <summary>What went before in nbt-aad.log, there once the log has passed 5 MB (NBT-AAD v1.9.134).</summary>
        private const string AadOldLog = "/dev/shmem/nbt-aad.old.log";

        private static readonly string[] OmapFiles =
        {
            "/opt/sys/etc/nbt_version.txt",
            "/etc/nbt_version.txt",
            AadLog,
            AadOldLog,
            "/dev/shmem/nbt-aad-app.log",
            "/dev/shmem/nbt-aad-state",
            "/dev/shmem/aa-tile.log",
            "/opt/aa/nbt-aad.env",
            AadInstaller.PkgDataDir + "/nbt-aad.env",
            "/opt/hmi/ID5/data/ro/Plugins/NbtAad/NbtAad.xml",
            "/opt/hmi/ID5/data/ro/Plugins/NbtAad/NbtAad.manifest",
            "/opt/conn/bin/start_webserver.sh",
            "/var/opt/aa-tile/mode",
            "/var/opt/aa-tile/last",
            "/var/opt/aa-tile/boots",
            "/var/opt/aa-tile/CRASHED",
            "/var/opt/aa-tile/DISABLED",
            "/opt/aa/menu-look-backup/files.txt",
            "/opt/aa/menu-look-backup/brand",
            "/fs/sda0/etc/pf.conf",
            "/etc/pf.conf",
            ReformatMark,
            CrashCounter,
        };

        /// <param name="hints">Known causes read in NBT-AAD's log (LogHints), and a reformatted data partition.</param>
        public static string Collect(HeadUnit hu, string vin, out List<string> hints)
        {
            string log = "";
            string oldLog = "";
            bool reformatted = false;
            Log.Section("Diagnostica (sola lettura)");
            string name = "diagnostica-" + (vin.Length > 0 ? vin : "testata") + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip";
            string path = Path.Combine(AppPaths.Diagnostics, name);
            var index = new StringBuilder();
            index.AppendLine("NBT Companion " + AppInfo.Version + " - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            index.AppendLine("Host " + hu.Host + ", VIN " + vin + ", trasferimento " + hu.TransferDescription);
            using (FileStream fs = File.Create(path))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach ((string n, string cmd) in Jacinto)
                {
                    CmdResult r = hu.Run(cmd, 60, null, true);
                    Add(zip, n, Encoding.UTF8.GetBytes("$ " + cmd + "\n" + r.All + "\n(exit " + r.Exit + (r.TimedOut ? ", timeout" : "") + ")\n"));
                    index.AppendLine(n + "  <-  jacinto: " + cmd + "  (exit " + r.Exit + ")");
                }
                foreach ((string n, string cmd) in OmapCmds)
                {
                    CmdResult r = hu.OmapShell(cmd, 60, null, true);
                    Add(zip, n, Encoding.UTF8.GetBytes("$ " + cmd + "\n" + r.All + "\n(exit " + r.Exit + (r.TimedOut ? ", timeout" : "") + ")\n"));
                    index.AppendLine(n + "  <-  omap: " + cmd + "  (exit " + r.Exit + ")");
                }
                foreach (string f in OmapFiles)
                {
                    try
                    {
                        byte[]? b = hu.Download(f);
                        string entry = "files" + f;
                        if (b == null)
                        {
                            index.AppendLine(entry + "  (non presente)");
                            continue;
                        }
                        Add(zip, entry, b);
                        if (f == AadLog)
                        {
                            log = Encoding.UTF8.GetString(b);
                        }
                        else if (f == AadOldLog)
                        {
                            oldLog = Encoding.UTF8.GetString(b);
                        }
                        else if (f == ReformatMark)
                        {
                            reformatted = true;
                        }
                        index.AppendLine(entry + "  (" + b.Length + " byte, sha256 " + Hash.Sha256(b) + ")");
                    }
                    catch (StepException ex)
                    {
                        index.AppendLine("files" + f + "  (lettura non riuscita: " + ex.Message + ")");
                    }
                }
                hints = LogHints.Read(log, oldLog);
                if (reformatted)
                {
                    hints.Add(L.T("La testata ha gia' riformattato la sua partizione dati (/var/PARTITION_REFORMATTED.txt): possono mancare plugin, profili, telefoni e codici FSC. Non riavviarla piu' volte di fila e salva subito i codici rimasti con \"Copia codici FSC\".",
                        "The head unit has already reformatted its data partition (/var/PARTITION_REFORMATTED.txt): plugins, profiles, phones and FSC codes may be missing. Do not restart it again and again, and save the codes that are left now with \"Copy FSC codes\"."));
                }
                foreach (string h in hints)
                {
                    index.AppendLine("* " + h);
                    Log.Write(h);
                }
                Add(zip, "nbt-companion.log", File.ReadAllBytes(Log.FilePath));
                Add(zip, "INDEX.txt", Encoding.UTF8.GetBytes(index.ToString()));
            }
            Log.Write("Diagnostica salvata: " + path);
            return path;
        }

        private static void Add(ZipArchive zip, string name, byte[] data)
        {
            ZipArchiveEntry e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using Stream s = e.Open();
            s.Write(data, 0, data.Length);
        }
    }
}
