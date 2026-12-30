using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace NbtCompanion.Core
{
    public sealed class InstalledAad
    {
        public bool DaemonPresent { get; set; }
        public string DaemonSha { get; set; } = "";
        public string Build { get; set; } = "";
        public string ReleaseName { get; set; } = "";
        public bool PluginPresent { get; set; }
        public List<AadPackage.MenuEntry> Menu { get; set; } = new List<AadPackage.MenuEntry>();
        public bool OldDaemon { get; set; }
        public bool OldPlugin { get; set; }
        public string OldBuild { get; set; } = "";
        public bool EnvPresent { get; set; }

        /// <summary>kombi-player next to the installed nbt-aad (NBT-AAD v1.9.131 and later).</summary>
        public bool PlayerPresent { get; set; }
        public string PlayerSha { get; set; } = "";
        /// <summary>Size of kombi-player on the unit (0 = empty file).</summary>
        public long PlayerSize { get; set; }
        /// <summary>kombi-player has the execute permission ([ -x ] on hu-omap); true when not read.</summary>
        public bool PlayerExec { get; set; } = true;
        /// <summary>Plain words on kombi-player against the installed release; "" when nothing to say (older release, none on the unit).</summary>
        public string PlayerText { get; set; } = "";

        /// <summary>Installed as an NBTApps package (executable nbt-aad in the package app dir, NBT-AAD #216).</summary>
        public bool Package { get; set; }

        /// <summary>Package install and also a hand install in /opt/aa: two nbt-aad on the same unit.</summary>
        public bool HandToo { get; set; }

        public string Summary()
        {
            if (!DaemonPresent)
            {
                return L.T("NBT-AAD non installato", "NBT-AAD not installed");
            }
            string v = Build.Length > 0 ? Build : L.T("versione non leggibile", "version not readable");
            if (ReleaseName.Length > 0)
            {
                v += " (" + ReleaseName + ")";
            }
            if (Package)
            {
                v += L.T(" - pacchetto NBTApps", " - NBTApps package");
            }
            if (HandToo)
            {
                v += L.T(" + copia a mano in /opt/aa", " + hand copy in /opt/aa");
            }
            if (PlayerText.Length > 0)
            {
                v += "; " + PlayerText;
            }
            return v;
        }
    }

    public sealed class InstallOptions
    {
        public int KeepVersions { get; set; } = 2;
        public bool ColorIcons { get; set; } = true;
        public bool MenuInConnected { get; set; } = true;
        /// <summary>Colour icons chosen by the user on the PC when neither the head unit nor the PC copy has them.</summary>
        public string ColorIconsFile { get; set; } = "";
        /// <summary>Car (brand + software version, CarImages.Key) whose last icon change is kept on the PC; empty: none.</summary>
        public string CarKey { get; set; } = "";
        /// <summary>Shown the icons before anything is written; false stops the install.</summary>
        public Func<IconPreview, bool>? ConfirmIcons { get; set; }
    }

    /// <summary>NBT-AAD icons before an install: in the car, in the release, the ones to install, the last change saved.</summary>
    public sealed class IconPreview
    {
        public byte[]? OnUnit { get; set; }
        public byte[] Release { get; set; } = Array.Empty<byte>();
        public byte[] Chosen { get; set; } = Array.Empty<byte>();
        public byte[]? Saved { get; set; }
        public string SavedDate { get; set; } = "";
        public string Source { get; set; } = "";
    }

    /// <summary>Install, update, restore of NBT-AAD on hu-omap. Same steps as Sq00ky's updating.md and 20-installa-aa.sh v3.</summary>
    public static class AadInstaller
    {
        private static string NewDir { get { return HeadUnit.Stage + "/new"; } }

        /// <summary>
        /// NBT-AAD #216 (in the releases from v1.9.84): the same build runs as a hand install (/opt/aa, data /var/opt/aa)
        /// or as an NBTApps package. The daemon decides from its own path, the plugin from an executable nbt-aad in
        /// the package app dir. Package install: settings file in the data dir, updates from the NBTApps catalogue.
        /// </summary>
        public const string PkgAppDir = "/var/opt/nbtapp/apps/com.github.sq00ky.android-auto";
        public const string PkgDataDir = "/var/opt/nbtapp/data/com.github.sq00ky.android-auto";
        public const string HandDataDir = "/var/opt/aa";

        /// <summary>True when NBT-AAD is installed as an NBTApps package (executable nbt-aad in its app dir).</summary>
        public static bool IsPackage(HeadUnit hu)
        {
            CmdResult r = hu.OmapShell("if [ -x " + PkgAppDir + "/nbt-aad ]; then echo NBTC-PKG; fi", 30, null, true);
            return r.Text.Contains("NBTC-PKG");
        }

        /// <summary>nbt-aad.env: conf dir /opt/aa for a hand install, the package data dir for an NBTApps install.</summary>
        public static string EnvPath(bool package)
        {
            return package ? PkgDataDir + "/nbt-aad.env" : HeadUnit.AaDir + "/nbt-aad.env";
        }

        private static void RefusePackage(HeadUnit hu)
        {
            if (IsPackage(hu))
            {
                throw new StepException(L.T(
                    "NBT-AAD su questa testata e' installato come pacchetto NBTApps (" + PkgAppDir + "): si aggiorna o ripristina dal catalogo NBTApps. " +
                    "Un'installazione a mano in /opt/aa avrebbe due nbt-aad sulla stessa testata: non la faccio.",
                    "NBT-AAD on this head unit is installed as an NBTApps package (" + PkgAppDir + "): update or restore it from the NBTApps catalogue. " +
                    "A hand install in /opt/aa would put two nbt-aad on the same unit: not done."));
            }
        }

        public static InstalledAad ReadInstalled(HeadUnit hu, IEnumerable<GhRelease>? releases, Dictionary<string, string>? shaToRelease)
        {
            var s = new InstalledAad();
            hu.OmapShell("ls -l " + HeadUnit.AaDir + "/ " + HeadUnit.PluginDir + "/ " + PkgAppDir + "/", 30);
            CmdResult have = hu.OmapShell("for f in " + HeadUnit.AaDir + "/nbt-aad.old " + HeadUnit.AaDir + "/NbtAad.old " + HeadUnit.AaDir
                + "/nbt-aad.env " + PkgDataDir + "/nbt-aad.env; do if [ -e $f ]; then echo HAVE $f; fi; done; if [ -x " + PkgAppDir + "/nbt-aad ]; then echo HAVE-PKG; fi"
                + "; for f in " + HeadUnit.AaDir + "/kombi-player " + PkgAppDir + "/kombi-player; do if [ -f $f ]; then if [ -x $f ]; then echo PLAYER-X $f; else echo PLAYER-NOX $f; fi; fi; done", 30);
            string text = have.Text;
            s.Package = text.Contains("HAVE-PKG");
            s.OldDaemon = text.Contains("HAVE " + HeadUnit.AaDir + "/nbt-aad.old");
            s.OldPlugin = text.Contains("HAVE " + HeadUnit.AaDir + "/NbtAad.old");
            s.EnvPresent = text.Contains("HAVE " + EnvPath(s.Package));
            byte[]? hand = hu.Download(HeadUnit.AaDir + "/nbt-aad");
            byte[]? daemon = hand;
            if (s.Package)
            {
                daemon = hu.Download(PkgAppDir + "/nbt-aad");
                s.HandToo = hand != null;
            }
            if (daemon != null)
            {
                s.DaemonPresent = true;
                s.DaemonSha = Hash.Sha256(daemon);
                s.Build = AadPackage.BuildOf(daemon);
                if (shaToRelease != null && shaToRelease.TryGetValue(s.DaemonSha, out string? rn))
                {
                    s.ReleaseName = rn;
                }
            }
            string playerPath = (s.Package ? PkgAppDir : HeadUnit.AaDir) + "/kombi-player";
            byte[]? player = hu.Download(playerPath);
            if (player != null)
            {
                s.PlayerPresent = true;
                s.PlayerSha = Hash.Sha256(player);
                s.PlayerSize = player.Length;
                s.PlayerExec = !text.Contains("PLAYER-NOX " + playerPath);
            }
            GhRelease? rel = releases?.FirstOrDefault(r => s.DaemonPresent && r.Asset("nbt-aad")?.Sha256 == s.DaemonSha);
            s.PlayerText = PlayerTextFor(s, rel?.Asset("kombi-player"));
            byte[]? xml = hu.Download(HeadUnit.PluginDir + "/NbtAad.xml");
            if (xml != null)
            {
                s.PluginPresent = true;
                s.Menu = AadPackage.MenuEntries(Encoding.UTF8.GetString(xml));
                File.WriteAllBytes(Path.Combine(AppPaths.PcBackup, "NbtAad.xml-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")), xml);
            }
            if (s.OldDaemon)
            {
                byte[]? old = hu.Download(HeadUnit.AaDir + "/nbt-aad.old");
                if (old != null)
                {
                    s.OldBuild = AadPackage.BuildOf(old);
                }
            }
            if (s.HandToo)
            {
                Log.Write("ATTENZIONE: NBT-AAD e' installato sia come pacchetto NBTApps (" + PkgAppDir + ") sia a mano (/opt/aa): due nbt-aad sulla stessa testata");
            }
            Log.Write("Installato: " + s.Summary() + "; precedente conservata: " + (s.OldDaemon ? (s.OldBuild.Length > 0 ? s.OldBuild : "si") : "no")
                + "; menu: " + string.Join(", ", s.Menu.Select(m => m.Text + " -> " + AadPackage.MenuStateName(m.StateId))));
            return s;
        }

        /// <summary>kombi-player in plain words: against the release asset of the installed nbt-aad when GitHub has it.</summary>
        public static string PlayerTextFor(InstalledAad s, GhAsset? releasePlayer)
        {
            if (!s.DaemonPresent)
            {
                return "";
            }
            if (s.PlayerPresent && s.PlayerSize == 0)
            {
                return L.T("kombi-player VUOTO (0 byte): reinstalla NBT-AAD da questa pagina",
                    "kombi-player EMPTY (0 bytes): reinstall NBT-AAD from this page");
            }
            string text = PlayerSameText(s, releasePlayer);
            if (s.PlayerPresent && !s.PlayerExec)
            {
                text += L.T(", ma NON ESEGUIBILE (manca il permesso di esecuzione: niente mappa su quadro e HUD; reinstalla NBT-AAD da questa pagina)",
                    ", but NOT EXECUTABLE (no execute permission: no map in the cluster and HUD; reinstall NBT-AAD from this page)");
            }
            return text;
        }

        private static string PlayerSameText(InstalledAad s, GhAsset? releasePlayer)
        {
            if (releasePlayer == null)
            {
                return s.PlayerPresent ? "kombi-player " + L.T("presente", "present") : "";
            }
            if (!s.PlayerPresent)
            {
                return L.T("kombi-player MANCA: quadro e HUD possono non mostrare nulla. Reinstalla NBT-AAD da questa pagina",
                    "kombi-player MISSING: cluster and HUD may show nothing. Reinstall NBT-AAD from this page");
            }
            if (releasePlayer.Sha256.Length == 0)
            {
                return "kombi-player " + L.T("presente (GitHub non pubblica lo SHA-256 per il confronto)", "present (GitHub publishes no SHA-256 to compare)");
            }
            return releasePlayer.Sha256 == s.PlayerSha
                ? "kombi-player " + L.T("uguale alla release", "same as the release")
                : L.T("kombi-player DIVERSO da quello della release", "kombi-player DIFFERENT from the release one");
        }

        /// <summary>Free kilobytes on /fs/sda0 of hu-omap from "df -k"; -1 if not readable.</summary>
        public static long FreeKb(HeadUnit hu)
        {
            CmdResult r = hu.OmapShell("df -k /fs/sda0", 30);
            foreach (string line in r.Text.Split('\n'))
            {
                if (!line.Contains("/fs/sda0"))
                {
                    continue;
                }
                string[] f = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                var nums = f.Where(x => Regex.IsMatch(x, @"^\d+$")).Select(x => long.Parse(x, CultureInfo.InvariantCulture)).ToList();
                if (nums.Count >= 3)
                {
                    return nums[2];
                }
            }
            return -1;
        }

        /// <summary>
        /// Picks the Images zip to install: the colour icons are kept at every update (user rule). Order: the zip of
        /// the plugin now on the head unit, unless it is the release's plain one; then the last change saved for this
        /// car (opt.CarKey); then the copy kept on this PC; then the file chosen by the user. Without any of them the
        /// update stops.
        /// </summary>
        public static byte[] ChooseImages(HeadUnit hu, AadPackage pkg, InstallOptions opt)
        {
            return ChooseImages(hu, pkg, opt, out _, out _);
        }

        private static byte[] ChooseImages(HeadUnit hu, AadPackage pkg, InstallOptions opt, out byte[]? onUnit, out string source)
        {
            byte[] baseZip = pkg.Plugin["NbtAad_ALL_Images.zip"];
            onUnit = hu.Download(HeadUnit.PluginDir + "/NbtAad_ALL_Images.zip");
            if (!opt.ColorIcons)
            {
                source = L.T("quelle della release (scelta tua)", "the release ones (your choice)");
                Log.Write("Icone: quelle della release (scelta dell'utente)");
                return baseZip;
            }
            byte[]? onPc = File.Exists(AppPaths.ColorIconsFile) ? File.ReadAllBytes(AppPaths.ColorIconsFile) : null;
            if (onUnit != null && !onUnit.SequenceEqual(baseZip))
            {
                if (onPc == null || !onPc.SequenceEqual(onUnit))
                {
                    File.WriteAllBytes(AppPaths.ColorIconsFile, onUnit);
                    Log.Write("Icone a colori della testata salvate sul PC: " + AppPaths.ColorIconsFile);
                }
                source = L.T("quelle a colori ora in vettura", "the colour ones now in the car");
                Log.Write("Icone: quelle a colori del plugin attuale (" + Hash.Sha256(onUnit) + ")");
                return onUnit;
            }
            byte[]? onCar = CarImages.SavedAadIcons(opt.CarKey);
            if (onCar != null && !onCar.SequenceEqual(baseZip))
            {
                source = L.T("l'ultima modifica salvata per questa vettura", "the last change saved for this car");
                Log.Write("Icone: ultima modifica salvata per questa vettura (" + Hash.Sha256(onCar) + ")");
                return onCar;
            }
            if (onPc != null && !onPc.SequenceEqual(baseZip))
            {
                source = L.T("la copia a colori conservata sul PC", "the colour copy kept on the PC");
                Log.Write("Icone: copia a colori conservata sul PC (" + Hash.Sha256(onPc) + ")");
                return onPc;
            }
            if (opt.ColorIconsFile.Length > 0 && File.Exists(opt.ColorIconsFile))
            {
                byte[] chosen = File.ReadAllBytes(opt.ColorIconsFile);
                using (var z = new System.IO.Compression.ZipArchive(new MemoryStream(chosen), System.IO.Compression.ZipArchiveMode.Read))
                {
                    if (z.Entries.Count == 0)
                    {
                        throw new StepException(L.T("Il file delle icone scelto e' uno zip vuoto.", "The chosen icon file is an empty zip."));
                    }
                }
                File.WriteAllBytes(AppPaths.ColorIconsFile, chosen);
                source = L.T("il file scelto: ", "the file chosen: ") + opt.ColorIconsFile;
                Log.Write("Icone: file scelto dall'utente " + opt.ColorIconsFile + " (" + Hash.Sha256(chosen) + "), salvato sul PC");
                return chosen;
            }
            throw new StepException(L.T(
                "Icone a colori non trovate (ne' sulla testata ne' sul PC). Scegli il file NbtAad_ALL_Images.zip a colori, oppure togli la spunta \"Icone a colori\".",
                "Colour icons not found (neither on the head unit nor on the PC). Choose the colour NbtAad_ALL_Images.zip, or untick \"Colour icons\"."));
        }

        public static void Install(HeadUnit hu, AadPackage pkg, InstallOptions opt)
        {
            Log.Section("Installazione NBT-AAD " + pkg.Tag + " (" + pkg.Build + ")");
            hu.RefuseId4();
            RefusePackage(hu);

            // 1. files exactly as they will be on the head unit
            var files = new Dictionary<string, byte[]>(pkg.Plugin);
            files["NbtAad_ALL_Images.zip"] = ChooseImages(hu, pkg, opt, out byte[]? iconsOnUnit, out string iconSource);
            if (opt.ConfirmIcons != null)
            {
                var preview = new IconPreview
                {
                    OnUnit = iconsOnUnit,
                    Release = pkg.Plugin["NbtAad_ALL_Images.zip"],
                    Chosen = files["NbtAad_ALL_Images.zip"],
                    Saved = CarImages.SavedAadIcons(opt.CarKey),
                    SavedDate = CarImages.SavedAadIconsDate(opt.CarKey),
                    Source = iconSource,
                };
                if (!opt.ConfirmIcons(preview))
                {
                    throw new StepException(L.T("Annullato dopo il controllo delle icone: non ho installato nulla.", "Cancelled after the icon check: nothing installed."));
                }
            }
            if (opt.MenuInConnected)
            {
                files["NbtAad.xml"] = AadPackage.SetMenuState(pkg.Plugin["NbtAad.xml"], "50", out int changed);
                if (changed == 0)
                {
                    throw new StepException(L.T("NbtAad.xml: voci \"Android Auto\" non trovate, spostamento non possibile.",
                        "NbtAad.xml: \"Android Auto\" entries not found, cannot move them."));
                }
                Log.Write("Menu: " + changed + " voci portate in MINI Connected / ConnectedDrive (insertStateID 50)");
            }

            // 2. free space (the previous version stays, so the new one needs its own room)
            long need = (pkg.TotalBytes + files["NbtAad_ALL_Images.zip"].Length) / 1024 * 2 + 512;
            long free = FreeKb(hu);
            if (free >= 0)
            {
                Log.Write("Spazio libero su /fs/sda0: " + free + " KB, servono almeno " + need + " KB");
                if (free < need)
                {
                    throw new StepException(L.T("Spazio insufficiente su /fs/sda0: ", "Not enough space on /fs/sda0: ") + free + " KB < " + need + " KB");
                }
            }
            else
            {
                Log.Write("ATTENZIONE: spazio libero non leggibile con df -k: controllo saltato");
            }

            // 3. copy to omap RAM, each file read back and compared
            hu.OmapShell("rm -rf " + NewDir + " && mkdir -p " + NewDir + "/Releases", 30);
            hu.Upload(pkg.Daemon, NewDir + "/nbt-aad");
            if (pkg.Player != null)
            {
                hu.Upload(pkg.Player, NewDir + "/kombi-player");
            }
            foreach (string f in AadPackage.PluginFiles)
            {
                hu.Upload(files[f], NewDir + "/Releases/" + f);
            }

            // 4. the new binary must start on this head unit before anything is changed
            if (pkg.HasLicenseFlag)
            {
                CmdResult t = hu.OmapShell("cp /bin/ls " + HeadUnit.Stage + "/t-aad && cat " + NewDir + "/nbt-aad > " + HeadUnit.Stage
                    + "/t-aad && " + HeadUnit.Stage + "/t-aad --license", 40);
                hu.OmapShell("rm -f " + HeadUnit.Stage + "/t-aad", 20, null, true);
                if (t.TimedOut || !t.Text.Contains("PolyForm"))
                {
                    throw new StepException(L.T("Il nuovo nbt-aad non parte su questa testata (prova --license fallita): non installo nulla.",
                        "The new nbt-aad does not start on this head unit (--license test failed): nothing installed."));
                }
                Log.Write("Prova di avvio (--license): OK");
            }
            else
            {
                Log.Write("Prova di avvio saltata: questo nbt-aad non ha l'opzione --license");
            }

            // 5. swap on the head unit
            hu.RemountRw();
            CmdResult job = hu.RunOmapScript("install-aad.sh", InstallScript(pkg.Daemon.Length, files, pkg.Player?.Length ?? -1), "", 180);
            if (!job.Text.Contains("NBTC-RESULT: OK"))
            {
                throw new StepException(L.T("Installazione non completata: ", "Install not completed: ") + LastError(job));
            }

            // 6. what is now on the head unit, byte for byte
            VerifyInstalled(hu, pkg.Daemon, files, pkg.Player);

            // 7. firewall rule (pf_aa built into nbt-aad)
            PfCheck(hu, pkg.HasPfFlags);

            // 8. how many versions stay
            if (opt.KeepVersions == 1)
            {
                CmdResult k = hu.RunOmapScript("keep-one.sh", KeepOneScript(), "", 60);
                if (!k.Text.Contains("NBTC-RESULT: OK"))
                {
                    throw new StepException(L.T("Rimozione della versione precedente non riuscita: ", "Removal of the previous version failed: ") + LastError(k));
                }
            }
            hu.OmapShell("rm -rf " + NewDir, 30, null, true);
            if (opt.CarKey.Length > 0 && !files["NbtAad_ALL_Images.zip"].SequenceEqual(pkg.Plugin["NbtAad_ALL_Images.zip"]))
            {
                // icons different from the release ones: kept as this car's last change, for the next install
                try
                {
                    CarImages.SaveAadIcons(opt.CarKey, files["NbtAad_ALL_Images.zip"]);
                }
                catch (Exception ex)
                {
                    Log.Write("Icone non salvate sul PC: " + ex.Message);
                }
            }
            Log.Write("NBT-AAD " + pkg.Build + " installato. Riavvia la testata a mano (tasto power 30 s).");
        }

        private static void VerifyInstalled(HeadUnit hu, byte[] daemon, Dictionary<string, byte[]> files, byte[]? player)
        {
            byte[]? d = hu.Download(HeadUnit.AaDir + "/nbt-aad");
            if (d == null || !d.SequenceEqual(daemon))
            {
                throw new StepException(L.T("Verifica fallita: /opt/aa/nbt-aad non e' quello scaricato. Usa \"Ripristina precedente\".",
                    "Check failed: /opt/aa/nbt-aad is not the downloaded one. Use \"Restore previous\"."));
            }
            foreach (string f in AadPackage.PluginFiles)
            {
                byte[]? b = hu.Download(HeadUnit.PluginDir + "/" + f);
                if (b == null || !b.SequenceEqual(files[f]))
                {
                    throw new StepException(L.T("Verifica fallita su ", "Check failed on ") + f + L.T(". Usa \"Ripristina precedente\".", ". Use \"Restore previous\"."));
                }
            }
            byte[]? k = hu.Download(HeadUnit.AaDir + "/kombi-player");
            if (player != null ? (k == null || !k.SequenceEqual(player)) : k != null)
            {
                throw new StepException(player != null
                    ? L.T("Verifica fallita: /opt/aa/kombi-player non e' quello scaricato. Usa \"Ripristina precedente\".",
                        "Check failed: /opt/aa/kombi-player is not the downloaded one. Use \"Restore previous\".")
                    : L.T("Verifica fallita: /opt/aa/kombi-player c'e' ancora, ma questa release non lo ha.",
                        "Check failed: /opt/aa/kombi-player is still there, but this release has none."));
            }
            Log.Write("Verifica: i " + (player != null ? 7 : 6) + " file sulla testata sono identici a quelli preparati (SHA-256)"
                + (player != null ? "" : "; kombi-player non presente nella release, nessuno in /opt/aa"));
        }

        /// <summary>NBT-AAD from v1.9.123 (#329): "Uninstall PF Rules" in iDrive leaves this marker in the conf dir (/opt/aa on
        /// a hand install) and nbt-aad no longer installs the rules by itself; "nbt-aad --pf-install" deletes it.</summary>
        public const string PfAutoOff = "/opt/aa/pf-auto.off";

        /// <summary>NBT-AAD from v1.9.123: an automatic install of the rules failed; nbt-aad waits for Install PF Rules.</summary>
        public const string PfAutoFailed = "/opt/aa/pf-auto.failed";

        /// <summary>Why the rules must be left as they are, or "" when the Companion may check and install them.
        /// Reads the markers and nbt-aad.env (NBT_PF_AUTO=0) as NBT-AAD's own pfAutoInstall() does.</summary>
        public static string PfUserChoice(HeadUnit hu)
        {
            CmdResult r = hu.OmapShell("if [ -e " + PfAutoOff + " ]; then echo NBTC-PF-OFF; fi; if [ -e " + PfAutoFailed
                + " ]; then echo NBTC-PF-FAILED; fi; if [ -f " + HeadUnit.AaDir + "/nbt-aad.env ]; then grep NBT_PF_AUTO= "
                + HeadUnit.AaDir + "/nbt-aad.env; fi", 30, null, true);
            return PfUserChoiceFrom(r.Text);
        }

        /// <summary>Parses the output of the PfUserChoice probe (kept apart for the tests).</summary>
        public static string PfUserChoiceFrom(string text)
        {
            if (text.Contains("NBTC-PF-OFF"))
            {
                return L.T("le regole sono state tolte da iDrive (Uninstall PF Rules, " + PfAutoOff + ")",
                    "the rules were removed from iDrive (Uninstall PF Rules, " + PfAutoOff + ")");
            }
            Match m = Regex.Match(text, @"^NBT_PF_AUTO=\s*""?\s*(\S*?)\s*""?\s*$", RegexOptions.Multiline);
            if (m.Success && m.Groups[1].Value == "0")
            {
                return L.T("in nbt-aad.env c'e' NBT_PF_AUTO=0", "nbt-aad.env has NBT_PF_AUTO=0");
            }
            if (text.Contains("NBTC-PF-FAILED"))
            {
                return L.T("un'installazione automatica di nbt-aad e' fallita (" + PfAutoFailed + "): si riprova da iDrive con Install PF Rules",
                    "an automatic install by nbt-aad failed (" + PfAutoFailed + "): try again from iDrive with Install PF Rules");
            }
            return "";
        }

        /// <summary>NBT-AAD "Car manufacturer" (rhmiapp-96, from v1.9.112): /var/opt/aa/vehicle on a hand install,
        /// auto|bmw|toyota|mini|rollsroyce, read at start; NBT_VEHICLE in nbt-aad.env wins over it. From v1.9.123 it also
        /// names the derived Wi-Fi Direct group (DIRECT-03- + brand + last 5 of the VIN).</summary>
        public const string VehicleFile = HandDataDir + "/vehicle";

        public static readonly string[] VehicleValues = { "auto", "bmw", "toyota", "mini", "rollsroyce" };

        /// <summary>NBT-AAD's vehicle for a brand of the HMI (TileKits.Brands); "" when there is none.</summary>
        public static string VehicleFor(string brand)
        {
            switch ((brand ?? "").Trim().ToLowerInvariant())
            {
                case "mini":
                    return "mini";
                case "bmw":
                case "bmwm":
                case "bmwi":
                    return "bmw";
                default:
                    return "";
            }
        }

        /// <summary>What NBT-AAD will use as vehicle: the file, and NBT_VEHICLE of nbt-aad.env when set.</summary>
        public sealed class VehicleState
        {
            /// <summary>Content of /var/opt/aa/vehicle; "" when the file is missing (NBT-AAD: auto).</summary>
            public string File { get; set; } = "";
            /// <summary>NBT_VEHICLE of nbt-aad.env; "" when not set.</summary>
            public string Env { get; set; } = "";
            public string Text
            {
                get
                {
                    string f = File.Length > 0 ? File : L.T("non impostata (auto)", "not set (auto)");
                    return Env.Length > 0
                        ? L.T("vehicle " + f + ", ma in nbt-aad.env NBT_VEHICLE=" + Env + " vince", "vehicle " + f + ", but NBT_VEHICLE=" + Env + " in nbt-aad.env wins")
                        : "vehicle " + f;
                }
            }
        }

        /// <summary>Reads the vehicle choice (read-only).</summary>
        public static VehicleState ReadVehicle(HeadUnit hu)
        {
            CmdResult r = hu.OmapShell("if [ -f " + VehicleFile + " ]; then echo NBTC-VEH-BEGIN; cat " + VehicleFile + "; echo; echo NBTC-VEH-END; fi; if [ -f "
                + HeadUnit.AaDir + "/nbt-aad.env ]; then grep NBT_VEHICLE= " + HeadUnit.AaDir + "/nbt-aad.env; fi", 30, null, true);
            return VehicleFrom(r.Text);
        }

        /// <summary>Parses the output of ReadVehicle (kept apart for the tests).</summary>
        public static VehicleState VehicleFrom(string text)
        {
            var s = new VehicleState();
            Match f = Regex.Match(text, @"NBTC-VEH-BEGIN\r?\n\s*(\S*)[\s\S]*?NBTC-VEH-END");
            if (f.Success)
            {
                s.File = f.Groups[1].Value.Trim();
            }
            Match e = Regex.Match(text, @"^NBT_VEHICLE=\s*""?\s*(\S*?)\s*""?\s*$", RegexOptions.Multiline);
            if (e.Success)
            {
                s.Env = e.Groups[1].Value;
            }
            return s;
        }

        /// <summary>Writes the vehicle choice as NBT-AAD's iDrive Settings page does, then reads it back.</summary>
        public static void WriteVehicle(HeadUnit hu, string value)
        {
            if (!VehicleValues.Contains(value))
            {
                throw new StepException(L.T("Marca non valida per NBT-AAD: ", "Not a valid NBT-AAD vehicle: ") + value);
            }
            Log.Section("Marca dell'auto in NBT-AAD");
            VehicleState before = ReadVehicle(hu);
            Log.Write("Prima: " + before.Text);
            CmdResult w = hu.OmapShell("mkdir -p " + HandDataDir + " && echo " + value + " > " + VehicleFile + " && echo NBTC-VEH-OK", 30);
            VehicleState after = ReadVehicle(hu);
            if (!w.Text.Contains("NBTC-VEH-OK") || after.File != value)
            {
                throw new StepException(L.T("Scrittura di " + VehicleFile + " non riuscita (letto: \"" + after.File + "\").",
                    "Writing " + VehicleFile + " failed (read back: \"" + after.File + "\")."));
            }
            Log.Write("Dopo: " + after.Text + ". Vale dal prossimo avvio di nbt-aad (riavvio della testata o Restart da iDrive).");
        }

        public static void PfCheck(HeadUnit hu, bool hasPf)
        {
            if (!hasPf)
            {
                Log.Write("Regola firewall: questo nbt-aad non ha pf_aa integrato (--pf-check): controllo saltato");
                return;
            }
            string choice = PfUserChoice(hu);
            if (choice.Length > 0)
            {
                // the Companion's --pf-install would delete pf-auto.off and undo the driver's choice: leave it alone
                Log.Write("Regola firewall: non la tocco, " + choice);
                return;
            }
            int rc = PfRun(hu, "--pf-check");
            if (rc == 0)
            {
                Log.Write("Regola firewall pf_aa: presente e attiva");
                return;
            }
            if (rc == 9)
            {
                Log.Write("Regola firewall pf_aa: presente, si attiva al riavvio");
                return;
            }
            Log.Write("Regola firewall pf_aa assente (codice " + rc + "): la installo");
            int inst = PfRun(hu, "--pf-install");
            if (inst != 0)
            {
                throw new StepException(L.T("pf_aa --install non riuscito (codice ", "pf_aa --install failed (code ") + inst + ").");
            }
            Log.Write("Regola firewall pf_aa installata: si attiva al riavvio");
        }

        private static int PfRun(HeadUnit hu, string arg)
        {
            CmdResult r = hu.OmapShell(HeadUnit.AaDir + "/nbt-aad " + arg, 60);
            Match m = Regex.Match(r.Text, @"pf_aa-exit:\s*(\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : -1;
        }

        /// <summary>Swaps current and previous version (daemon and plugin). Running it again swaps back.</summary>
        public static void RestorePrevious(HeadUnit hu)
        {
            Log.Section("Ripristino della versione precedente di NBT-AAD");
            RefusePackage(hu);
            hu.RemountRw();
            CmdResult job = hu.RunOmapScript("swap-aad.sh", SwapScript(), "", 120);
            if (!job.Text.Contains("NBTC-RESULT: OK"))
            {
                throw new StepException(L.T("Ripristino non completato: ", "Restore not completed: ") + LastError(job));
            }
            Log.Write("Versione precedente rimessa (quella di prima e' ora la .old). Riavvia la testata a mano (tasto power 30 s).");
        }

        /// <summary>Moves the two entries of the installed plugin: "50" MINI Connected / ConnectedDrive, "20" Media/Radio.</summary>
        public static void ApplyMenu(HeadUnit hu, string state)
        {
            Log.Section("Voci NBT-AAD in " + AadPackage.MenuStateName(state));
            byte[]? xml = hu.Download(HeadUnit.PluginDir + "/NbtAad.xml");
            if (xml == null)
            {
                throw new StepException(L.T("Plugin NbtAad non installato.", "NbtAad plugin not installed."));
            }
            File.WriteAllBytes(Path.Combine(AppPaths.PcBackup, "NbtAad.xml-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")), xml);
            byte[] edited = AadPackage.SetMenuState(xml, state, out int changed);
            if (changed == 0)
            {
                throw new StepException(L.T("Voci \"Android Auto\" non trovate in NbtAad.xml.", "\"Android Auto\" entries not found in NbtAad.xml."));
            }
            if (edited.SequenceEqual(xml))
            {
                Log.Write("Le voci sono gia' in " + AadPackage.MenuStateName(state) + ": niente da cambiare");
                return;
            }
            hu.OmapShell("mkdir -p " + HeadUnit.Stage, 20, null, true);
            hu.Upload(edited, HeadUnit.Stage + "/NbtAad.xml");
            hu.RemountRw();
            CmdResult job = hu.RunOmapScript("menu-aad.sh", ReplaceFileScript(HeadUnit.Stage + "/NbtAad.xml", HeadUnit.PluginDir + "/NbtAad.xml", edited.Length), "", 60);
            if (!job.Text.Contains("NBTC-RESULT: OK"))
            {
                throw new StepException(L.T("Modifica non completata: ", "Change not completed: ") + LastError(job));
            }
            byte[]? back = hu.Download(HeadUnit.PluginDir + "/NbtAad.xml");
            if (back == null || !back.SequenceEqual(edited))
            {
                throw new StepException(L.T("Verifica di NbtAad.xml fallita.", "NbtAad.xml check failed."));
            }
            Log.Write(changed + " voci in " + AadPackage.MenuStateName(state) + ". Riavvia la testata a mano (tasto power 30 s).");
        }

        public static string? ReadEnv(HeadUnit hu)
        {
            string path = EnvPath(IsPackage(hu));
            Log.Write("nbt-aad.env di questa testata: " + path);
            byte[]? b = hu.Download(path);
            if (b == null)
            {
                return null;
            }
            File.WriteAllBytes(Path.Combine(AppPaths.PcBackup, "nbt-aad.env-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")), b);
            return Encoding.UTF8.GetString(b);
        }

        public static void WriteEnv(HeadUnit hu, string text)
        {
            bool package = IsPackage(hu);
            string path = EnvPath(package);
            Log.Section("Scrittura di " + path);
            // no setting left: one blank line (NBT-AAD skips it), because an empty file cannot be sent
            byte[] data = new UTF8Encoding(false).GetBytes(text.Length > 0 ? text.Replace("\r\n", "\n") : "\n");
            byte[]? before = hu.Download(path);
            if (before != null)
            {
                File.WriteAllBytes(Path.Combine(AppPaths.PcBackup, "nbt-aad.env-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")), before);
            }
            hu.OmapShell("mkdir -p " + HeadUnit.Stage, 20, null, true);
            hu.Upload(data, HeadUnit.Stage + "/nbt-aad.env");
            if (package)
            {
                CmdResult dir = hu.OmapShell("if [ -d " + PkgDataDir + " ]; then echo NBTC-DIR; fi", 30, null, true);
                if (!dir.Text.Contains("NBTC-DIR"))
                {
                    throw new StepException(L.T("Cartella dati del pacchetto NBTApps assente: ", "NBTApps package data folder missing: ") + PkgDataDir);
                }
            }
            else
            {
                hu.RemountRw();
            }
            CmdResult job = hu.RunOmapScript("env-aad.sh", ReplaceFileScript(HeadUnit.Stage + "/nbt-aad.env", path, data.Length), "", 60);
            if (!job.Text.Contains("NBTC-RESULT: OK"))
            {
                throw new StepException(L.T("Scrittura non completata: ", "Write not completed: ") + LastError(job));
            }
            byte[]? back = hu.Download(path);
            if (back == null || !back.SequenceEqual(data))
            {
                throw new StepException(L.T("Verifica di nbt-aad.env fallita.", "nbt-aad.env check failed."));
            }
            Log.Write("nbt-aad.env scritto e verificato. Vale dal prossimo avvio di Android Auto.");
        }

        public static string LastError(CmdResult r)
        {
            string[] lines = r.Text.Split('\n');
            string? err = lines.LastOrDefault(l => l.Contains("NBTC-ERROR"));
            if (err != null)
            {
                return err.Replace("NBTC-ERROR:", "").Trim();
            }
            return r.TimedOut ? L.T("nessuna risposta dalla testata", "no answer from the head unit") : r.All.Trim();
        }

        // ------------------------------------------------------------------ scripts run by omap's /bin/sh
        // Only commands already used on this head unit: cp mv rm mkdir chmod cat wc grep pidin kill sleep ls.
        // Not available there: printf tr strings touch cmp head env which basename.

        private const string Common =
            "exec 2>&1\n" +
            "A=" + HeadUnit.AaDir + "\n" +
            "P=" + HeadUnit.PluginDir + "\n" +
            "size() { Z=$(wc -c < \"$1\" 2>/dev/null); echo $Z; }\n" +
            "fail() { echo \"NBTC-ERROR: $1\"; exit 1; }\n" +
            "if [ ! -d /opt/hmi ]; then fail \"not running on hu-omap\"; fi\n" +
            "stop_aad() {\n" +
            "  pidin | grep nbt-aad | while read p r; do kill $p 2>/dev/null; done\n" +
            "  n=0\n" +
            "  while pidin | grep nbt-aad >/dev/null; do\n" +
            "    n=$((n+1))\n" +
            "    if [ $n -gt 15 ]; then fail \"nbt-aad still running after 15 s\"; fi\n" +
            "    sleep 1\n" +
            "  done\n" +
            "  echo \"OK: nbt-aad not running\"\n" +
            "  pidin | grep kombi-player | while read p r; do kill $p 2>/dev/null; done\n" +
            "  n=0\n" +
            "  while pidin | grep kombi-player >/dev/null; do\n" +
            "    n=$((n+1))\n" +
            "    if [ $n -gt 15 ]; then fail \"kombi-player still running after 15 s\"; fi\n" +
            "    sleep 1\n" +
            "  done\n" +
            "}\n";

        /// <summary>playerSize: size of the new kombi-player, -1 when the release has none. The kombi-player in use always
        /// goes to kombi-player.old with the rest of the version, so nbt-aad, plugin and kombi-player stay one set.</summary>
        public static string InstallScript(int daemonSize, Dictionary<string, byte[]> files, int playerSize = -1)
        {
            var sb = new StringBuilder();
            sb.Append("#!/bin/sh\n# NBT Companion - install nbt-aad (hu-omap)\n");
            sb.Append(Common);
            sb.Append("K=" + NewDir + "\n");
            sb.Append("check() {\n");
            sb.Append("  if [ ! -f \"$1\" ]; then fail \"missing $1\"; fi\n");
            sb.Append("  if [ \"$(size \"$1\")\" != \"$2\" ]; then fail \"$1 is $(size \"$1\") bytes, expected $2\"; fi\n");
            sb.Append("}\n");
            sb.Append("check $K/nbt-aad " + daemonSize + "\n");
            if (playerSize >= 0)
            {
                sb.Append("check $K/kombi-player " + playerSize + "\n");
            }
            foreach (string f in AadPackage.PluginFiles)
            {
                sb.Append("check $K/Releases/" + f + " " + files[f].Length + "\n");
            }
            sb.Append("echo \"OK: new files ready\"\n");
            sb.Append("if [ ! -d $A ]; then mkdir /fs/sda0/opt/aa 2>/dev/null; fi\n");
            sb.Append("if [ ! -d $A ]; then fail \"cannot create $A\"; fi\n");
            sb.Append("stop_aad\n");
            sb.Append("OLDBIN=0\nOLDPLG=0\nOLDKP=0\n");
            sb.Append("if [ -f $A/nbt-aad ]; then\n");
            sb.Append("  rm -f $A/nbt-aad.old\n");
            sb.Append("  mv $A/nbt-aad $A/nbt-aad.old || fail \"cannot rename $A/nbt-aad\"\n");
            sb.Append("  OLDBIN=1\n  echo \"OK: nbt-aad -> nbt-aad.old\"\n");
            sb.Append("fi\n");
            sb.Append("if [ -d $P ]; then\n");
            sb.Append("  rm -rf $A/NbtAad.old\n");
            sb.Append("  if ! mv $P $A/NbtAad.old; then\n");
            sb.Append("    if [ $OLDBIN = 1 ]; then mv $A/nbt-aad.old $A/nbt-aad; fi\n");
            sb.Append("    fail \"cannot move $P (nothing changed)\"\n");
            sb.Append("  fi\n");
            sb.Append("  OLDPLG=1\n  echo \"OK: plugin -> $A/NbtAad.old\"\n");
            sb.Append("fi\n");
            sb.Append("rm -f $A/kombi-player.old\n");
            sb.Append("if [ -f $A/kombi-player ]; then\n");
            sb.Append("  if ! mv $A/kombi-player $A/kombi-player.old; then\n");
            sb.Append("    if [ $OLDPLG = 1 ]; then mv $A/NbtAad.old $P; fi\n");
            sb.Append("    if [ $OLDBIN = 1 ]; then mv $A/nbt-aad.old $A/nbt-aad; fi\n");
            sb.Append("    fail \"cannot rename $A/kombi-player (nothing changed)\"\n");
            sb.Append("  fi\n");
            sb.Append("  OLDKP=1\n  echo \"OK: kombi-player -> kombi-player.old\"\n");
            sb.Append("fi\n");
            sb.Append("undo() {\n");
            sb.Append("  rm -f $A/nbt-aad $A/kombi-player\n  rm -rf $P\n");
            sb.Append("  if [ $OLDBIN = 1 ]; then mv $A/nbt-aad.old $A/nbt-aad; fi\n");
            sb.Append("  if [ $OLDPLG = 1 ]; then mv $A/NbtAad.old $P; fi\n");
            sb.Append("  if [ $OLDKP = 1 ]; then mv $A/kombi-player.old $A/kombi-player; fi\n");
            sb.Append("  fail \"$1 (previous version put back)\"\n");
            sb.Append("}\n");
            sb.Append("cp $K/nbt-aad $A/nbt-aad || undo \"copy of nbt-aad failed\"\n");
            sb.Append("chmod 755 $A/nbt-aad || undo \"chmod of nbt-aad failed\"\n");
            if (playerSize >= 0)
            {
                sb.Append("cp $K/kombi-player $A/kombi-player || undo \"copy of kombi-player failed\"\n");
                sb.Append("chmod 755 $A/kombi-player || undo \"chmod of kombi-player failed\"\n");
            }
            sb.Append("mkdir -p $P || undo \"cannot create $P\"\n");
            sb.Append("for f in " + string.Join(" ", AadPackage.PluginFiles) + "; do\n");
            sb.Append("  cp $K/Releases/$f $P/$f || undo \"copy of $f failed\"\n");
            sb.Append("done\n");
            sb.Append("if [ \"$(size $A/nbt-aad)\" != \"" + daemonSize + "\" ]; then undo \"wrong size of $A/nbt-aad\"; fi\n");
            if (playerSize >= 0)
            {
                sb.Append("if [ \"$(size $A/kombi-player)\" != \"" + playerSize + "\" ]; then undo \"wrong size of $A/kombi-player\"; fi\n");
            }
            foreach (string f in AadPackage.PluginFiles)
            {
                sb.Append("if [ \"$(size $P/" + f + ")\" != \"" + files[f].Length + "\" ]; then undo \"wrong size of " + f + "\"; fi\n");
            }
            sb.Append("ls -l $A/ $P/\n");
            sb.Append("echo \"NBTC-RESULT: OK\"\n");
            return sb.ToString();
        }

        public static string SwapScript()
        {
            var sb = new StringBuilder();
            sb.Append("#!/bin/sh\n# NBT Companion - swap current and previous nbt-aad (hu-omap)\n");
            sb.Append(Common);
            sb.Append("if [ ! -f $A/nbt-aad.old ]; then fail \"no previous nbt-aad ($A/nbt-aad.old)\"; fi\n");
            sb.Append("if [ ! -d $A/NbtAad.old ]; then fail \"no previous plugin ($A/NbtAad.old)\"; fi\n");
            sb.Append("if [ ! -f $A/nbt-aad ]; then fail \"no current nbt-aad\"; fi\n");
            sb.Append("if [ ! -d $P ]; then fail \"no current plugin\"; fi\n");
            sb.Append("rm -f $A/nbt-aad.swap $A/kombi-player.swap\nrm -rf $A/NbtAad.swap\n");
            sb.Append("stop_aad\n");
            sb.Append("mv $A/nbt-aad $A/nbt-aad.swap || fail \"cannot rename nbt-aad\"\n");
            sb.Append("if ! mv $A/nbt-aad.old $A/nbt-aad; then mv $A/nbt-aad.swap $A/nbt-aad; fail \"cannot move nbt-aad.old\"; fi\n");
            sb.Append("mv $A/nbt-aad.swap $A/nbt-aad.old || fail \"cannot rename nbt-aad.swap (daemon already swapped)\"\n");
            sb.Append("echo \"OK: daemon swapped\"\n");
            sb.Append("if ! mv $P $A/NbtAad.swap; then\n");
            sb.Append("  mv $A/nbt-aad $A/nbt-aad.swap; mv $A/nbt-aad.old $A/nbt-aad; mv $A/nbt-aad.swap $A/nbt-aad.old\n");
            sb.Append("  fail \"cannot move the plugin (daemon put back)\"\n");
            sb.Append("fi\n");
            sb.Append("if ! mv $A/NbtAad.old $P; then\n");
            sb.Append("  mv $A/NbtAad.swap $P\n");
            sb.Append("  mv $A/nbt-aad $A/nbt-aad.swap; mv $A/nbt-aad.old $A/nbt-aad; mv $A/nbt-aad.swap $A/nbt-aad.old\n");
            sb.Append("  fail \"cannot move NbtAad.old (everything put back)\"\n");
            sb.Append("fi\n");
            sb.Append("mv $A/NbtAad.swap $A/NbtAad.old || fail \"cannot rename NbtAad.swap\"\n");
            sb.Append("echo \"OK: plugin swapped\"\n");
            sb.Append("KC=0\nKO=0\n");
            sb.Append("if [ -f $A/kombi-player ]; then KC=1; fi\n");
            sb.Append("if [ -f $A/kombi-player.old ]; then KO=1; fi\n");
            sb.Append("if [ $KC = 1 ]; then mv $A/kombi-player $A/kombi-player.swap || fail \"cannot rename kombi-player (nbt-aad and plugin already swapped)\"; fi\n");
            sb.Append("if [ $KO = 1 ]; then\n");
            sb.Append("  if ! mv $A/kombi-player.old $A/kombi-player; then\n");
            sb.Append("    if [ $KC = 1 ]; then mv $A/kombi-player.swap $A/kombi-player; fi\n");
            sb.Append("    fail \"cannot move kombi-player.old (nbt-aad and plugin already swapped)\"\n");
            sb.Append("  fi\n");
            sb.Append("fi\n");
            sb.Append("if [ $KC = 1 ]; then mv $A/kombi-player.swap $A/kombi-player.old || fail \"cannot rename kombi-player.swap\"; fi\n");
            sb.Append("if [ $KC = 1 ] || [ $KO = 1 ]; then echo \"OK: kombi-player swapped\"; fi\n");
            sb.Append("chmod 755 $A/nbt-aad\n");
            sb.Append("if [ -f $A/kombi-player ]; then chmod 755 $A/kombi-player; fi\n");
            sb.Append("ls -l $A/ $P/\n");
            sb.Append("echo \"NBTC-RESULT: OK\"\n");
            return sb.ToString();
        }

        public static string KeepOneScript()
        {
            var sb = new StringBuilder();
            sb.Append("#!/bin/sh\n# NBT Companion - keep only the installed nbt-aad (hu-omap)\n");
            sb.Append(Common);
            sb.Append("rm -f $A/nbt-aad.old || fail \"cannot remove nbt-aad.old\"\n");
            sb.Append("rm -rf $A/NbtAad.old || fail \"cannot remove NbtAad.old\"\n");
            sb.Append("rm -f $A/kombi-player.old || fail \"cannot remove kombi-player.old\"\n");
            sb.Append("echo \"OK: previous version removed\"\n");
            sb.Append("echo \"NBTC-RESULT: OK\"\n");
            return sb.ToString();
        }

        /// <summary>Replaces one file: the current one is moved aside, the new one copied and its size checked, then the aside copy is dropped.</summary>
        public static string ReplaceFileScript(string source, string target, int expectedSize)
        {
            var sb = new StringBuilder();
            sb.Append("#!/bin/sh\n# NBT Companion - replace " + target + " (hu-omap)\n");
            sb.Append(Common);
            sb.Append("S=" + source + "\nD=" + target + "\nV=" + target + ".nbtc-prev\n");
            sb.Append("if [ \"$(size $S)\" != \"" + expectedSize + "\" ]; then fail \"$S has the wrong size\"; fi\n");
            sb.Append("rm -f $V\n");
            sb.Append("HAD=0\n");
            sb.Append("if [ -f $D ]; then mv $D $V || fail \"cannot rename $D\"; HAD=1; fi\n");
            sb.Append("if cp $S $D && [ \"$(size $D)\" = \"" + expectedSize + "\" ]; then\n");
            sb.Append("  rm -f $V\n");
            sb.Append("  echo \"OK: $D\"\n");
            sb.Append("  echo \"NBTC-RESULT: OK\"\n");
            sb.Append("else\n");
            sb.Append("  rm -f $D\n");
            sb.Append("  if [ $HAD = 1 ]; then mv $V $D; fi\n");
            sb.Append("  fail \"copy to $D failed, previous file put back\"\n");
            sb.Append("fi\n");
            return sb.ToString();
        }
    }
}
