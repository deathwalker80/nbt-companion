using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace NbtCompanion.Core
{
    /// <summary>How the author puts the app on the car.</summary>
    public enum ThirdKind
    {
        /// <summary>Zip from the release with the author's Windows installer inside: downloaded, checked, unpacked, opened.</summary>
        WindowsZip,

        /// <summary>The author's Windows installer as a single exe in the release: downloaded, checked, opened.</summary>
        WindowsExe,

        /// <summary>No Windows installer (script for a Mac/Linux computer or for the head unit itself): downloaded and checked, folder and instructions opened.</summary>
        Manual,
    }

    /// <summary>
    /// An app of another author for the NBT EVO. NBT Companion does not install it itself: it downloads the author's own
    /// release (SHA-256 published by GitHub checked), unpacks it and opens the author's installer, which keeps its own checks,
    /// backups and uninstall. Before that it reads the head unit (read only): brand of the HMI, what is installed already,
    /// mods that must not run together.
    /// </summary>
    public sealed class ThirdApp
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Author { get; set; } = "";
        public string Repo { get; set; } = "";
        public string License { get; set; } = "";

        /// <summary>Brands of the HMI the author declares (CarFromBrands: "bmw", "mini"); empty = not declared.</summary>
        public string[] Brands { get; set; } = Array.Empty<string>();

        public string Generations { get; set; } = "";
        public string WhatIt { get; set; } = "";
        public string WhatEn { get; set; } = "";
        public string NeedsIt { get; set; } = "";
        public string NeedsEn { get; set; } = "";
        public string TestedIt { get; set; } = "";
        public string TestedEn { get; set; } = "";
        public string HowIt { get; set; } = "";
        public string HowEn { get; set; } = "";
        public ThirdKind Kind { get; set; }

        /// <summary>File of the release to download (regular expression on the asset name).</summary>
        public string Asset { get; set; } = "";

        /// <summary>
        /// Installer to open inside the unpacked zip: a file name (* allowed), or the end of its path with / (e.g.
        /// x64/Setup.exe when the zip has one per processor); empty for an exe or a manual install.
        /// </summary>
        public string Launch { get; set; } = "";

        /// <summary>Paths on hu-omap that exist when the app is installed (any one of them).</summary>
        public string[] Markers { get; set; } = Array.Empty<string>();

        /// <summary>Apps of the same group must not be installed together (hooks of the same CarPlay process).</summary>
        public string Group { get; set; } = "";

        /// <summary>The author says not to combine it with a running NBT-AAD.</summary>
        public bool NotWithNbtAad { get; set; }

        /// <summary>
        /// The author has not tried it together with NBT-AAD: not refused, but said before opening when NBT-AAD is on the
        /// head unit (Italian, English). Empty = nothing to say.
        /// </summary>
        public string UntestedWithNbtAadIt { get; set; } = "";
        public string UntestedWithNbtAadEn { get; set; } = "";

        /// <summary>Oldest release offered (tag), with the reason; empty = all. Older releases are left out of the list.</summary>
        public string MinTag { get; set; } = "";
        public string MinWhyIt { get; set; } = "";
        public string MinWhyEn { get; set; } = "";

        /// <summary>
        /// Name ending of the author's signature file next to the asset (e.g. ".sig.json"): when the release has it, its
        /// file name, size and SHA-256 must be the downloaded file's. Empty = none.
        /// </summary>
        public string SigSuffix { get; set; } = "";

        /// <summary>The author's install record on hu-omap (key=value lines), read with the markers; empty = none.</summary>
        public string RecordPath { get; set; } = "";

        /// <summary>Something the author asks everybody to know before using the app (Italian, English); empty = nothing.</summary>
        public string CautionIt { get; set; } = "";
        public string CautionEn { get; set; } = "";

        /// <summary>For an NBT EVO that still has iDrive 4, and only for that one.</summary>
        public bool ForId4 { get; set; }

        /// <summary>
        /// Release offered while pre-releases are not asked for, when the author publishes builds not tried in a car as plain
        /// releases: the newest one reported as tried in a car. Empty = the newest release.
        /// </summary>
        public string CarTag { get; set; } = "";

        /// <summary>The author asks for a copy of the FSC codes before installing: made (read only) before his installer opens.</summary>
        public bool CopyCodesFirst { get; set; }

        public string Caution => L.T(CautionIt, CautionEn);
        public string UntestedWithNbtAad => L.T(UntestedWithNbtAadIt, UntestedWithNbtAadEn);
        public string MinWhy => L.T(MinWhyIt, MinWhyEn);
        public string What => L.T(WhatIt, WhatEn);
        public string Needs => L.T(NeedsIt, NeedsEn);
        public string Tested => L.T(TestedIt, TestedEn);
        public string How => L.T(HowIt, HowEn);

        public string BrandsText
        {
            get
            {
                if (Brands.Length == 0)
                {
                    return L.T("non dichiarata", "not declared");
                }
                return string.Join(" + ", Brands.Select(b => b == "mini" ? "MINI" : "BMW"));
            }
        }

        public string LicenseText => License.Length > 0 ? License : L.T("nessuna indicata", "none given");

        public string ProjectUrl => "https://github.com/" + Repo;
    }

    /// <summary>What was read on the head unit for the apps of other authors (read only).</summary>
    public sealed class ThirdState
    {
        public HashSet<string> Present { get; } = new HashSet<string>(StringComparer.Ordinal);
        public bool NbtAad { get; set; }

        /// <summary>The head unit still has iDrive 4 (HeadUnit.IsId4).</summary>
        public bool Id4 { get; set; }

        /// <summary>Install records read (app id, key -> value); an app present without its record has no entry.</summary>
        public Dictionary<string, Dictionary<string, string>> Records { get; } = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        /// <summary>
        /// Car from the brands of the HMI (EvoApps.CarFromBrands): "" when the HMI holds both MINI and BMW, as some
        /// head units do; then the car is chosen by hand on the page.
        /// </summary>
        public string Car { get; set; } = "";

        public bool Read { get; set; }
    }

    public static class ThirdParty
    {
        public const string CarPlayGroup = "carplay-guidance";

        /// <summary>NBT-AAD by hand (Sq00ky's guide) or as an NBTApps package.</summary>
        public static readonly string[] NbtAadMarkers = { "/opt/aa/nbt-aad", "/var/opt/nbtapp/apps/com.github.sq00ky.android-auto" };

        private const string Plugins = "/var/opt/hmi/data/ID5/Plugins/";

        private static string[] InPlugins(params string[] names)
        {
            return names.Select(n => Plugins + n).ToArray();
        }

        /// <summary>
        /// The apps, from each author's README and installer source (December 2026). Order: apps in iDrive, HUD, CarPlay
        /// directions (one only), then the ones without a Windows installer.
        /// </summary>
        public static readonly IReadOnlyList<ThirdApp> Catalogue = new List<ThirdApp>
        {
            new ThirdApp
            {
                Id = "idrivedeck", Name = "iDriveDeck", Author = "inotbarnacle", Repo = "inotbarnacle/iDriveDeck", License = "MIT",
                Brands = new[] { "bmw" }, Generations = "ID6",
                WhatIt = "Strumenti, controlli di tuning e diagnosi sotto La mia vettura: BoostDeck, ShiftDeck, WarmDeck, LaunchDeck, codici errore motore e altre app a schermo intero.",
                WhatEn = "Gauges, tuning controls and diagnostics under My Vehicle: BoostDeck, ShiftDeck, WarmDeck, LaunchDeck, engine fault codes and more full-screen apps.",
                NeedsIt = "BMW con NBT EVO ID6 (schermi 800x480 - 1920x720); SSH aperto.",
                NeedsEn = "BMW with NBT EVO ID6 (800x480 to 1920x720 screens); SSH open.",
                TestedIt = "profili delle versioni software nell'installatore dell'autore", TestedEn = "software profiles inside the author's installer",
                HowIt = "Installatore Windows dell'autore (ID6Apps-Installer): sceglie le app, copia di riserva sulla testata, disinstallazione.",
                HowEn = "The author's Windows installer (ID6Apps-Installer): app choice, backup on the head unit, uninstall.",
                Kind = ThirdKind.WindowsZip, Asset = @"^ID6Apps-Installer-v[\d.]+-Windows\.zip$", Launch = "x64/ID6AppsInstaller.exe",
                Markers = InPlugins("BoostDeck", "ShiftDeck", "WarmDeck", "LaunchDeck", "RoadJet", "BEAMer", "EngineCodes", "MhdMaps", "Bm3Maps", "MgFlasher", "HybridDeck"),
            },
            new ThirdApp
            {
                Id = "customid6", Name = "Custom ID6 Apps", Author = "CalgonDD", Repo = "CalgonDD/Custom-ID6-Apps", License = "MIT",
                Brands = new[] { "bmw" }, Generations = "ID6",
                WhatIt = "19 app sotto La mia vettura: Boost, Shift, MHDLive, Codes, Temps, Launch, Service, Tools, Drive, Airplay e altre, in 29 lingue. xDrive, DPF e Tyres sono versioni di prova dell'autore; xDrive e DPF modificano l'auto. "
                    + "Dalla 2.2.0 anche cinque temi per tutto iDrive, in prova: solo su 13 versioni software elencate dall'autore, non sulla L17252I, non con il tema M di BMW ne' senza disco fisso.",
                WhatEn = "19 apps under My Vehicle: Boost, Shift, MHDLive, Codes, Temps, Launch, Service, Tools, Drive, Airplay and more, in 29 languages. xDrive, DPF and Tyres are the author's test versions; xDrive and DPF change things on the car. "
                    + "Since 2.2.0 also five themes for the whole iDrive, in test: only on 13 software versions the author lists, not on L17252I, not with BMW's own M theme and not without a hard disk.",
                NeedsIt = "BMW con NBT EVO ID6 di una versione software dell'elenco dell'autore; SSH aperto.",
                NeedsEn = "BMW with NBT EVO ID6 on a software version of the author's list; SSH open.",
                TestedIt = "F22 M240i NBTevo_V20153I, F22 M235i NBTevo_N18092I", TestedEn = "F22 M240i NBTevo_V20153I, F22 M235i NBTevo_N18092I",
                HowIt = "Installatore Windows dell'autore (ID6 App Installer): controllo della versione software, copia di riserva, disinstallazione.",
                HowEn = "The author's Windows installer (ID6 App Installer): software version check, backup, uninstall.",
                Kind = ThirdKind.WindowsZip, Asset = @"^ID6-App-Installer-Windows-x64\.zip$", Launch = "ID6 App Installer.exe",
                CautionIt = "l'autore chiede di disinstallare queste app PRIMA di un flash o una mappa con MHD, BM3 o MGFlasher: potrebbero interromperlo",
                CautionEn = "the author asks to uninstall these apps BEFORE any flash or tune with MHD, BM3 or MGFlasher: they may interrupt it",
                Markers = InPlugins("MTools", "MBoost", "MShift", "MCodes", "MHDLive", "MTemps", "MLaunch", "MService", "MStrobe", "MHybrid", "MApps", "MDrive", "MxDrive", "MDPF", "MTyres", "Airplay", "MGFlasher", "BM3", "SaveDiag"),
            },
            new ThirdApp
            {
                Id = "owldrive", Name = "OwlDrive", Author = "mygse (DDS Performance)", Repo = "mygse/dds-owldrive-mg1", License = "MIT",
                Brands = new[] { "bmw" }, Generations = "ID6",
                WhatIt = "App di diagnosi e dati di guida per le auto con centralina motore Bosch MG1 (Health, Tuning, Track, Sport, xDrive, Launch, Exhaust Owl e Dyno Owl, che registra una tirata e mostra coppia e potenza).",
                WhatEn = "Diagnostic and driving-data apps for cars with the Bosch MG1 engine unit (Health, Tuning, Track, Sport, xDrive, Launch, Exhaust Owl and Dyno Owl, which records a pull and shows torque and power).",
                NeedsIt = "BMW con NBT EVO ID6 e centralina motore Bosch MG1; SSH aperto.",
                NeedsEn = "BMW with NBT EVO ID6 and a Bosch MG1 engine unit; SSH open.",
                TestedIt = "vedi l'elenco auto del progetto", TestedEn = "see the project's car list",
                HowIt = "Installatore Windows dell'autore (OwlDriveInstaller): controlla l'auto e non cambia nulla prima della conferma.",
                HowEn = "The author's Windows installer (OwlDriveInstaller): checks the car and changes nothing before you confirm.",
                Kind = ThirdKind.WindowsZip, Asset = @"^OwlDriveInstaller-windows\.zip$", Launch = "OwlDriveInstaller.exe",
                Markers = InPlugins("HealthOwl", "HealthOwlFS", "EngineOwlFS", "DynoOwlFS", "ExhaustOwl", "TuningOwl", "TuningOwlFS", "TrackOwl", "TrackOwlFS", "SportOwl", "SportOwlFS", "LaunchOwl", "XDriveOwl", "XDriveOwlFS"),
            },
            new ThirdApp
            {
                Id = "gameroom", Name = "Game Room", Author = "CalgonDD", Repo = "CalgonDD/id6-game-room", License = "PolyForm Strict",
                Brands = new[] { "bmw" }, Generations = "ID6",
                WhatIt = "Giochi sullo schermo della testata con un controller Xbox via cavo: Freedoom, Tyrian, Quake, NES, Game Boy, PlayStation, PSP.",
                WhatEn = "Games on the head-unit screen with a wired Xbox controller: Freedoom, Tyrian, Quake, NES, Game Boy, PlayStation, PSP.",
                NeedsIt = "BMW con NBT EVO ID6; controller Xbox via cavo; SSH aperto.",
                NeedsEn = "BMW with NBT EVO ID6; wired Xbox controller; SSH open.",
                TestedIt = "una sola auto (NBTevo_V20153I); dalla 1.0.1 l'installatore accetta 27 versioni di iDrive, le altre non provate in auto",
                TestedEn = "one car only (NBTevo_V20153I); since 1.0.1 the installer accepts 27 iDrive versions, the others not tested in a car",
                HowIt = "Installatore Windows dell'autore: copia di riserva di cio' che sostituisce, controllo di ogni file.",
                HowEn = "The author's Windows installer: backup of what it replaces, every file checked.",
                Kind = ThirdKind.WindowsExe, Asset = @"^ID6-Game-Room-Installer-.*-Windows-x64\.exe$",
                Markers = InPlugins("GameRoom"),
            },
            new ThirdApp
            {
                Id = "hudplus", Name = "HUD Plus", Author = "LeongKY", Repo = "LeongKY/HUD-Plus", License = "MIT",
                Brands = new[] { "bmw" }, Generations = "ID6",
                WhatIt = "Stili Rev band e Minimal per l'HUD di fabbrica: giri, marcia, modalita' di guida, indicatore di cambiata.",
                WhatEn = "Rev band and Minimal styles for the factory HUD: revs, gear, drive mode, shift indicator.",
                NeedsIt = "BMW con NBT EVO ID6 e HUD di fabbrica; client OpenSSH di Windows; SSH aperto. Su una G30 (quadro 6WB) scegli a mano il profilo G30, con indirizzo 169.254.199.119.",
                NeedsEn = "BMW with NBT EVO ID6 and a factory HUD; Windows OpenSSH client; SSH open. On a G30 (6WB cluster) choose the G30 profile by hand, address 169.254.199.119.",
                TestedIt = "elenco auto del progetto (profili F15, F30 e G30)", TestedEn = "the project's car list (F15, F30 and G30 profiles)",
                HowIt = "Install-HudPlus.cmd dell'autore: installa, aggiorna (tiene la versione precedente), disinstalla.",
                HowEn = "The author's Install-HudPlus.cmd: install, update (keeps the previous version), uninstall.",
                Kind = ThirdKind.WindowsZip, Asset = @"^HUD-Plus-v[\d.]+-Windows\.zip$", Launch = "Install-HudPlus.cmd",
                Markers = InPlugins("HUDPlus", "HUDPlusG30"),
            },
            new ThirdApp
            {
                Id = "cphud", Name = "BMW iDrive 6 CarPlay HUD", Author = "ftojke", Repo = "ftojke/BMW-iDrive6-CarPlay-HUD", License = "PolyForm Noncommercial",
                Brands = new[] { "bmw" }, Generations = "ID5, ID6",
                WhatIt = "Frecce, distanze e vie della navigazione di CarPlay (Apple Maps, Google Maps, Waze) sull'HUD e sul quadro digitale.",
                WhatEn = "CarPlay navigation turns, distances and streets (Apple Maps, Google Maps, Waze) on the HUD and the digital cluster.",
                NeedsIt = "BMW con NBT EVO ID5 o ID6 e CarPlay senza fili; HUD o quadro digitale; SSH aperto. Serie G (Ethernet) e, dalla 0.9.2 e ancora sperimentale, serie F (MOST: 6WA, 6WB e HUD): l'installatore riconosce il quadro da solo.",
                NeedsEn = "BMW with NBT EVO ID5 or ID6 and wireless CarPlay; HUD or digital cluster; SSH open. G-series (Ethernet) and, since 0.9.2 and still experimental, F-series (MOST: 6WA, 6WB and HUD): the installer recognises the cluster by itself.",
                TestedIt = "G30, G01, G11 (Ethernet); F36 con 6WB e HUD, F30 e F83 con 6WA e HUD (MOST)",
                TestedEn = "G30, G01, G11 (Ethernet); F36 with 6WB and HUD, F30 and F83 with 6WA and HUD (MOST)",
                HowIt = "Installatore Windows dell'autore: controllo di compatibilita', prova in RAM, copia di riserva, disinstallazione.",
                HowEn = "The author's Windows installer: compatibility check, test in RAM, backup, uninstall.",
                Kind = ThirdKind.WindowsExe, Asset = @"^BMW-CarPlay-HUD-Installer-.*\.exe$",
                Markers = new[] { "/opt/aa-cp" }, Group = CarPlayGroup, NotWithNbtAad = true,
            },
            new ThirdApp
            {
                Id = "cphudwizard", Name = "CarPlay HUD (wizard)", Author = "huddiedev", Repo = "huddiedev/bmw-carplay-hud", License = "PolyForm Noncommercial",
                Brands = new[] { "bmw" }, Generations = "ID6",
                WhatIt = "Procedura guidata per Windows che installa il ponte CarPlay HUD di ftojke, con un controllo prima di ogni modifica e l'annullamento con un clic.",
                WhatEn = "A Windows wizard that installs ftojke's CarPlay HUD bridge, with a check before every change and one-click undo.",
                NeedsIt = "BMW con NBT EVO ID6 e CarPlay senza fili; HUD o quadro digitale; SSH aperto. Solo pre-release.",
                NeedsEn = "BMW with NBT EVO ID6 and wireless CarPlay; HUD or digital cluster; SSH open. Pre-releases only.",
                TestedIt = "NBTevo_Y21432J, NBTevo_Y24073J", TestedEn = "NBTevo_Y21432J, NBTevo_Y24073J",
                HowIt = "Start-Wizard.cmd dell'autore: ogni modifica chiede conferma, test che un riavvio annulla, annullamento.",
                HowEn = "The author's Start-Wizard.cmd: every change asks first, tests a restart undoes, undo.",
                Kind = ThirdKind.WindowsZip, Asset = @"^bmw-carplay-hud-v[\d.]+\.zip$", Launch = "Start-Wizard.cmd",
                Markers = new[] { "/opt/aa-cp" }, Group = CarPlayGroup, NotWithNbtAad = true,
            },
            new ThirdApp
            {
                Id = "cpadvanced", Name = "CarPlay Advanced", Author = "st1ng", Repo = "st1ng/nbtevo-carplay-advanced", License = "PolyForm Noncommercial",
                Brands = new[] { "bmw", "mini" }, Generations = "ID5, ID6",
                WhatIt = "Menu CarPlay Advanced Settings in Media/Radio e indicazioni di CarPlay su quadro e HUD; su ID5 CarPlay a schermo intero e comandi col controller.",
                WhatEn = "CarPlay Advanced Settings menu in Media/Radio and CarPlay directions on cluster and HUD; on ID5 full-screen CarPlay and controller input.",
                NeedsIt = "BMW o MINI con NBT EVO ID5/ID6 e CarPlay; SSH aperto. Si scaricano solo le release dalla 2.0.0-rc.1 in poi.",
                NeedsEn = "BMW or MINI with NBT EVO ID5/ID6 and CarPlay; SSH open. Only releases from 2.0.0-rc.1 on are downloaded.",
                TestedIt = "MINI F54 8.8\" (HMI 1703), BMW F30 ID5 1803 (vedi il progetto)", TestedEn = "MINI F54 8.8\" (HMI 1703), BMW F30 ID5 1803 (see the project)",
                HowIt = "carplay-advanced.exe dell'autore (doppio clic): chiede cosa fare (installa, stato, disinstalla, riavvia, controllo), fa copie di riserva e chiede prima di cambiare.",
                HowEn = "The author's carplay-advanced.exe (double-click): asks what to do (install, status, uninstall, restart, check), backs up and asks before changing.",
                CautionIt = "su alcune testate, soprattutto serie G, dopo l'installazione sono spariti codici FSC, CarPlay o navigazione (issue #122, causa non provata). L'autore chiede di salvare prima i codici: NBT Companion li copia sul PC prima di aprire l'installatore. "
                    + "Se CarPlay sparisce non riavviare piu' volte; a un proprietario col CarPlay di fabbrica e' tornato con \"Aggiorna servizi BMW\" nel menu ConnectedDrive",
                CautionEn = "on some units, mostly G-series, FSC codes, CarPlay or navigation were gone after the installation (issue #122, cause not proven). The author asks to back up the codes first: NBT Companion copies them to the PC before it opens the installer. "
                    + "If CarPlay disappears do not restart again and again; for one owner with factory CarPlay it came back with \"Update BMW services\" in the ConnectedDrive menu",
                CopyCodesFirst = true,
                Kind = ThirdKind.WindowsZip, Asset = @"^nbtevo-carplay-advanced\.zip$", Launch = "carplay-advanced.exe",
                Markers = new[] { "/var/opt/hmi/data/rw/Plugins/CarPlayMenu" }, Group = CarPlayGroup,
                MinTag = "v2.0.0-rc.1",
                MinWhyIt = "prima della 2.0.0-rc.1 l'installazione solo frecce (--hud) non aveva la protezione dal boot loop (avviso dell'autore nel README) e non c'era carplay-advanced.exe",
                MinWhyEn = "before 2.0.0-rc.1 the turn-by-turn only install (--hud) had no bootloop guard (the author's warning in the README) and there was no carplay-advanced.exe",
                SigSuffix = ".sig.json", RecordPath = "/var/opt/hmi/data/rw/carplaymenu/install_record",
                UntestedWithNbtAadIt = "l'autore scrive che non e' stato provato insieme a NBT-AAD: usano gli stessi canali verso quadro e HUD (HUDTerminal, guida KOMBI)",
                UntestedWithNbtAadEn = "the author writes it has not been tested together with NBT-AAD: both use the same cluster and HUD channels (HUDTerminal, KOMBI guidance)",
            },
            new ThirdApp
            {
                Id = "carplay6wa", Name = "carplay-6wa", Author = "zelnkup", Repo = "zelnkup/bmw-carplay-cluster-navigation", License = "PolyForm Noncommercial",
                Brands = new[] { "bmw" }, Generations = "ID6",
                WhatIt = "Freccia, via e distanza della navigazione di CarPlay sul quadro 6WA, dove le mostra la navigazione BMW.",
                WhatEn = "Next turn arrow, street and distance of CarPlay navigation on the 6WA cluster, where BMW's navigation shows them.",
                NeedsIt = "BMW con NBT EVO, quadro 6WA e CarPlay senza fili; chiavetta USB e SSH. Sperimentale.",
                NeedsEn = "BMW with NBT EVO, 6WA cluster and wireless CarPlay; USB stick and SSH. Experimental.",
                TestedIt = "BMW F22 6WA, NBTevo_Y24073J", TestedEn = "BMW F22 6WA, NBTevo_Y24073J",
                HowIt = "Nessun installatore Windows: cartella carplay-6wa sulla chiavetta, poi \"sh /mnt/<usb>/carplay-6wa/install.sh\" sulla testata; uninstall.sh per togliere.",
                HowEn = "No Windows installer: carplay-6wa folder on a USB stick, then \"sh /mnt/<usb>/carplay-6wa/install.sh\" on the head unit; uninstall.sh to remove.",
                Kind = ThirdKind.Manual, Asset = @"^carplay-6wa\.zip$",
                Markers = new[] { "/opt/carplay-6wa" }, Group = CarPlayGroup,
            },
            new ThirdApp
            {
                Id = "gaugeapp", Name = "IDRIVE Gauge App", Author = "MGD4096", Repo = "MGD4096/Gauge-App-for-NBTEvo-and-EntryNav2", License = "",
                Brands = Array.Empty<string>(), Generations = "ID5, ID6",
                WhatIt = "Schermate strumenti in stile iDrive 7: temperature, g-meter, marcia, potenza e coppia, carburante.",
                WhatEn = "iDrive 7-style gauge screens: temperatures, g-meter, gear, power and torque, fuel.",
                NeedsIt = "NBT EVO ID5/ID6 con una delle codifiche A4A, A4A_REMOTE_APPS, REMOTE_HMI, TOUCH_COMMAND; SSH aperto.",
                NeedsEn = "NBT EVO ID5/ID6 with one of the codings A4A, A4A_REMOTE_APPS, REMOTE_HMI, TOUCH_COMMAND; SSH open.",
                TestedIt = "1280x480 provato su EntryNav2; NBT EVO non dichiarata provata", TestedEn = "1280x480 tried on EntryNav2; NBT EVO not declared as tried",
                HowIt = "Nessun installatore Windows: archivio .7z con install.sh e uninstall.sh da lanciare sulla testata.",
                HowEn = "No Windows installer: .7z archive with install.sh and uninstall.sh to run on the head unit.",
                Kind = ThirdKind.Manual, Asset = @"\.7z$",
                Markers = new[] { "/opt/hmi/ID5/data/ro/Plugins/GaugeApp" },
            },
            new ThirdApp
            {
                Id = "nbtevoid4", Name = "NBT Evo ID4", Author = "Kordoff (Cars Done)", Repo = "cars-done/NBT-EVO-ID4-AACP", License = "PolyForm Noncommercial / GPL-3.0",
                Brands = new[] { "bmw", "mini" }, Generations = "ID4", ForId4 = true,
                WhatIt = "Android Auto e CarPlay, senza fili o via cavo, sulle NBT EVO che hanno ancora iDrive 4 (dove NBT-AAD non funziona).",
                WhatEn = "Android Auto and CarPlay, wireless or by cable, on NBT EVO units that still have iDrive 4 (where NBT-AAD does not work).",
                NeedsIt = "BMW o MINI con NBT EVO e iDrive 4 (software NBTevo_C..., D... o E...); SSH gia' aperto: ne' il progetto ne' la pagina 2 lo aprono su iDrive 4.",
                NeedsEn = "BMW or MINI with NBT EVO and iDrive 4 (NBTevo_C..., D... or E... software); SSH already open: neither the project nor page 2 opens it on iDrive 4.",
                TestedIt = "NBTevo_C14484J, D15182I, D15252I, E15351B, E15413A, E15501A, E16202A, E16382A, E17235A (elenco dell'installatore 1.8.1); E16072A riportato da due proprietari",
                TestedEn = "NBTevo_C14484J, D15182I, D15252I, E15351B, E15413A, E15501A, E16202A, E16382A, E17235A (list in the 1.8.1 installer); E16072A reported by two owners",
                HowIt = "Installatore Windows dell'autore: controlla che la testata abbia iDrive 4, rilegge ogni file copiato, disinstalla. Aggiunge due cartelle e non cambia i file di BMW.",
                HowEn = "The author's Windows installer: checks that the unit has iDrive 4, reads back every copied file, uninstalls. It adds two folders and changes no BMW file.",
                Kind = ThirdKind.WindowsExe, Asset = @"^NBT-Evo-ID4-Installer-.*\.exe$",
                CautionIt = "con la 1.8.1, che chiude falle di sicurezza, singoli proprietari riportano: CarPlay che non torna dopo la retromarcia ed eco in chiamata (F20, issue #60); con Android Auto, audio fermo sulla radio dopo il tasto RADIO (F33, issue #58)",
                CautionEn = "with 1.8.1, which closes security gaps, single owners report: CarPlay not coming back after reverse and echo in calls (F20, issue #60); with Android Auto, sound staying on the radio after the RADIO button (F33, issue #58)",
                CarTag = "v1.8.1-beta",
                Markers = new[] { HeadUnit.Id4Data + "/Plugins/NbtAad4", HeadUnit.Id4Data + "/Plugins/NbtCarPlay4" },
            },
        };

        public static ThirdApp? Find(string id)
        {
            return Catalogue.FirstOrDefault(a => a.Id == id);
        }

        /// <summary>Releases of the app newest first; the asset to download in each is the one that matches.</summary>
        public static List<GhRelease> Releases(ThirdApp app)
        {
            return Offered(app, GitHub.Releases(app.Repo));
        }

        /// <summary>The releases with the file to download, MinTag and newer.</summary>
        public static List<GhRelease> Offered(ThirdApp app, IEnumerable<GhRelease> all)
        {
            return all.Where(r => AssetOf(app, r) != null && (app.MinTag.Length == 0 || CompareTags(r.Tag, app.MinTag) >= 0)).ToList();
        }

        /// <summary>
        /// Order of two version tags (v1.5.3, v2.0.0-beta.19, v2.0.0-rc.1): numbers part by part, then a version without a
        /// pre-release part after one with it, pre-release parts compared as numbers or as text.
        /// </summary>
        public static int CompareTags(string a, string b)
        {
            static (string[] main, string[] pre) Split(string t)
            {
                t = t.Trim();
                if (t.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                {
                    t = t.Substring(1);
                }
                int plus = t.IndexOf('+');
                if (plus >= 0)
                {
                    t = t.Substring(0, plus);
                }
                int dash = t.IndexOf('-');
                string main = dash >= 0 ? t.Substring(0, dash) : t;
                string pre = dash >= 0 ? t.Substring(dash + 1) : "";
                return (main.Split('.'), pre.Length > 0 ? pre.Split('.') : Array.Empty<string>());
            }
            static int Part(string x, string y)
            {
                bool nx = long.TryParse(x, out long vx);
                bool ny = long.TryParse(y, out long vy);
                if (nx && ny)
                {
                    return vx.CompareTo(vy);
                }
                if (nx != ny)
                {
                    return nx ? -1 : 1;
                }
                return string.CompareOrdinal(x.ToLowerInvariant(), y.ToLowerInvariant());
            }
            var (ma, pa) = Split(a);
            var (mb, pb) = Split(b);
            for (int i = 0; i < Math.Max(ma.Length, mb.Length); i++)
            {
                int c = Part(i < ma.Length ? ma[i] : "0", i < mb.Length ? mb[i] : "0");
                if (c != 0)
                {
                    return Math.Sign(c);
                }
            }
            if (pa.Length == 0 || pb.Length == 0)
            {
                return pa.Length == pb.Length ? 0 : pa.Length == 0 ? 1 : -1;
            }
            for (int i = 0; i < Math.Min(pa.Length, pb.Length); i++)
            {
                int c = Part(pa[i], pb[i]);
                if (c != 0)
                {
                    return Math.Sign(c);
                }
            }
            return pa.Length.CompareTo(pb.Length);
        }

        public static GhAsset? AssetOf(ThirdApp app, GhRelease r)
        {
            var rx = new Regex(app.Asset, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return r.Assets.FirstOrDefault(a => rx.IsMatch(a.Name));
        }

        /// <summary>Release offered for the app: its CarTag while pre-releases are not asked for, otherwise as Latest below.</summary>
        public static GhRelease? Latest(ThirdApp app, List<GhRelease> releases, bool pre)
        {
            GhRelease? car = pre || app.CarTag.Length == 0 ? null : releases.FirstOrDefault(r => r.Tag == app.CarTag);
            return car ?? Latest(releases, pre);
        }

        /// <summary>Newest release; a newer pre-release only when asked or when there is no release at all.</summary>
        public static GhRelease? Latest(List<GhRelease> releases, bool pre)
        {
            GhRelease? stable = releases.FirstOrDefault(r => !r.Prerelease);
            if (pre || stable == null)
            {
                return releases.FirstOrDefault();
            }
            return stable;
        }

        /// <summary>One read-only shell line on hu-omap: which markers exist, NBT-AAD included.</summary>
        public static ThirdState ReadState(HeadUnit hu, IEnumerable<string> brands)
        {
            var st = new ThirdState { Car = EvoApps.CarFromBrands(brands), Id4 = hu.IsId4 };
            var paths = Catalogue.SelectMany(a => a.Markers).Concat(NbtAadMarkers).Distinct().ToList();
            var sb = new StringBuilder();
            foreach (string p in paths)
            {
                // no quotes: OmapShell refuses them, and the paths have no spaces
                sb.Append("if [ -e " + p + " ]; then echo NBTC-HAS " + p + "; fi; ");
            }
            foreach (ThirdApp a in Catalogue.Where(a => a.RecordPath.Length > 0))
            {
                // the author's install record, read only (cat of a small key=value file)
                sb.Append("if [ -f " + a.RecordPath + " ]; then echo NBTC-REC-BEGIN " + a.Id + "; cat " + a.RecordPath + "; echo; echo NBTC-REC-END " + a.Id + "; fi; ");
            }
            CmdResult r = hu.OmapShell(sb.ToString(), 30);
            var found = new HashSet<string>(StringComparer.Ordinal);
            string recId = "";
            Dictionary<string, string>? rec = null;
            foreach (string line in r.Text.Replace("\r", "").Split('\n'))
            {
                if (line.StartsWith("NBTC-HAS ", StringComparison.Ordinal))
                {
                    found.Add(line.Substring(9).Trim());
                }
                else if (line.StartsWith("NBTC-REC-BEGIN ", StringComparison.Ordinal))
                {
                    recId = line.Substring(15).Trim();
                    rec = new Dictionary<string, string>(StringComparer.Ordinal);
                }
                else if (line.StartsWith("NBTC-REC-END ", StringComparison.Ordinal))
                {
                    if (rec != null && recId == line.Substring(13).Trim() && Find(recId) != null)
                    {
                        st.Records[recId] = rec;
                    }
                    recId = "";
                    rec = null;
                }
                else if (rec != null)
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0)
                    {
                        rec[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }
                }
            }
            foreach (ThirdApp a in Catalogue)
            {
                if (a.Markers.Any(found.Contains))
                {
                    st.Present.Add(a.Id);
                }
            }
            st.NbtAad = NbtAadMarkers.Any(found.Contains);
            st.Read = true;
            foreach (KeyValuePair<string, Dictionary<string, string>> kv in st.Records)
            {
                Log.Write(Find(kv.Key)!.Name + ": registro d'installazione dell'autore: " + string.Join(", ", kv.Value.Select(x => x.Key + "=" + x.Value)));
            }
            Log.Write("App di altri autori sulla testata: " + (st.Present.Count > 0 ? string.Join(", ", st.Present) : "nessuna riconosciuta")
                + "; NBT-AAD " + (st.NbtAad ? "presente" : "assente") + "; auto " + (st.Car.Length > 0 ? st.Car : "non riconosciuta") + (st.Id4 ? "; iDrive 4" : "")
                + " (percorsi trovati: " + (found.Count > 0 ? string.Join(" ", found) : "nessuno") + ")");
            return st;
        }

        public static string CarText(string car)
        {
            return car == "mini" ? "MINI" : car == "bmw" ? "BMW" : car == "supra" ? "Toyota Supra" : L.T("non scelta", "not chosen");
        }

        /// <summary>
        /// Whether the author's installer may be opened for this head unit: "" = yes, otherwise why not. The car (mini,
        /// bmw, supra: from the HMI or chosen by hand) must be one the author declares; no other app of the same CarPlay
        /// group and no NBT-AAD where the author says so.
        /// </summary>
        public static string Refusal(ThirdApp app, ThirdState? st, string car)
        {
            if (st == null || !st.Read)
            {
                return L.T("testata non letta: collegala (pagina 1) e premi \"Leggi testata\"",
                    "head unit not read: connect it (page 1) and press \"Read head unit\"");
            }
            if (app.ForId4 != st.Id4)
            {
                return st.Id4 ? L.T("questa testata ha iDrive 4, l'app e' per iDrive 5 / 6", "this head unit has iDrive 4, the app is for iDrive 5 / 6")
                    : L.T("solo per le NBT EVO con iDrive 4: questa ha iDrive 5 / 6 e usa NBT-AAD (pagina 3)", "only for NBT EVO units with iDrive 4: this one has iDrive 5 / 6 and uses NBT-AAD (page 3)");
            }
            if (app.ForId4)
            {
                // BMW and MINI alike, and the brand is not read from an iDrive 4 HMI
                return "";
            }
            if (car.Length == 0)
            {
                return L.T("auto non scelta: l'HMI ha piu' marche, scegli l'auto in \"Auto\"",
                    "car not chosen: the HMI holds more brands, choose the car in \"Car\"");
            }
            if (app.Brands.Length > 0 && !app.Brands.Contains(car))
            {
                return L.T("l'autore la dichiara solo per ", "the author declares it only for ") + app.BrandsText
                    + L.T(", questa e' ", ", this is ") + CarText(car);
            }
            if (app.Group.Length > 0 && !st.Present.Contains(app.Id))
            {
                ThirdApp? other = Catalogue.FirstOrDefault(o => o.Id != app.Id && o.Group == app.Group && st.Present.Contains(o.Id));
                if (other != null)
                {
                    return L.T("c'e' gia' ", "there is already ") + other.Name + L.T(" (stesso aggancio a CarPlay): toglilo prima col suo installatore",
                        " (same CarPlay hook): remove it first with its own installer");
                }
            }
            if (app.NotWithNbtAad && st.NbtAad)
            {
                return L.T("c'e' NBT-AAD: l'autore dice di non usarli insieme", "NBT-AAD is there: the author says not to use them together");
            }
            return "";
        }

        /// <summary>
        /// What to say about this app on this head unit without refusing it: an install that the author asks to update,
        /// a combination with NBT-AAD the author has not tried, and what the author asks everybody to know. Empty list = nothing.
        /// </summary>
        public static List<string> Notes(ThirdApp app, ThirdState? st)
        {
            var notes = new List<string>();
            if (app.Caution.Length > 0)
            {
                notes.Add(app.Caution);
            }
            if (st == null || !st.Read)
            {
                return notes;
            }
            if (app.UntestedWithNbtAad.Length > 0 && st.NbtAad && !app.NotWithNbtAad)
            {
                notes.Add(L.T("c'e' NBT-AAD: ", "NBT-AAD is there: ") + app.UntestedWithNbtAad);
            }
            if (app.MinTag.Length > 0 && app.RecordPath.Length > 0 && st.Present.Contains(app.Id))
            {
                st.Records.TryGetValue(app.Id, out Dictionary<string, string>? rec);
                string ver = rec != null && rec.TryGetValue("version", out string? v) ? v : "";
                string mode = rec != null && rec.TryGetValue("mode", out string? m) ? m : "";
                if (rec == null || ver.Length == 0)
                {
                    notes.Add(L.T("installata da un installatore senza registro (precedente alla 2.0): non si sa se e' l'installazione solo frecce (--hud), che prima della ",
                        "installed by an installer without a record (older than 2.0): it is not known whether it is the turn-by-turn only install (--hud), which before ")
                        + app.MinTag.TrimStart('v') + L.T(" non aveva la protezione dal boot loop. L'autore chiede di aggiornarla: apri l'installatore e scegli install",
                        " had no bootloop guard. The author asks to update it: open the installer and choose install"));
                }
                else if (CompareTags(ver, app.MinTag) < 0 && mode == "hud")
                {
                    notes.Add(L.T("installata la ", "installed: ") + ver + L.T(" solo frecce (--hud), senza protezione dal boot loop: l'autore chiede di aggiornarla alla ",
                        " turn-by-turn only (--hud), without bootloop guard: the author asks to update it to ")
                        + app.MinTag.TrimStart('v') + L.T(" o successiva (le impostazioni restano)", " or newer (settings are kept)"));
                }
            }
            return notes;
        }

        /// <summary>Folder of the downloaded release on the PC (one per app and tag).</summary>
        public static string Folder(ThirdApp app, GhRelease r)
        {
            string tag = r.Tag;
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                tag = tag.Replace(c, '_');
            }
            return Path.Combine(AppPaths.Sub("third-party"), app.Id, tag);
        }

        /// <summary>
        /// Downloads the release file (SHA-256 published by GitHub required), puts it in its folder (a zip unpacked, no file
        /// outside the folder) and returns the file to open: the installer, or the folder itself for a manual install.
        /// </summary>
        public static string Prepare(ThirdApp app, GhRelease r)
        {
            GhAsset asset = AssetOf(app, r) ?? throw new StepException(app.Name + " " + r.Tag + L.T(": la release non ha il file da scaricare.", ": the release has no file to download."));
            string got = GitHub.DownloadAssetToFile(r, asset);
            CheckSignatureFile(app, r, asset, new FileInfo(got).Length, asset.Sha256);
            string dir = Folder(app, r);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
            Directory.CreateDirectory(dir);
            if (asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                string unpacked = Path.Combine(dir, Path.GetFileNameWithoutExtension(asset.Name));
                Unzip(got, unpacked);
                Log.Write(app.Name + ": " + asset.Name + " estratto in " + unpacked);
                if (app.Kind == ThirdKind.WindowsZip)
                {
                    return FindLaunch(app, unpacked);
                }
                return unpacked;
            }
            string file = Path.Combine(dir, asset.Name);
            File.Copy(got, file, true);
            if (Hash.Sha256File(file) != asset.Sha256)
            {
                throw new StepException(file + L.T(": la copia sul PC non corrisponde al file scaricato.", ": the copy on the PC differs from the downloaded file."));
            }
            return app.Kind == ThirdKind.WindowsExe ? file : dir;
        }

        /// <summary>
        /// The author's signature file next to the asset (SigSuffix), when the release has it: its file, size and SHA-256
        /// must be the downloaded file's. The signature itself is not checked here (the author's public key is not in NBT
        /// Companion); the author's installer and GitHub's SHA-256 stay the checks.
        /// </summary>
        public static void CheckSignatureFile(ThirdApp app, GhRelease r, GhAsset asset, long length, string sha256)
        {
            if (app.SigSuffix.Length == 0)
            {
                return;
            }
            GhAsset? sig = r.Assets.FirstOrDefault(a => string.Equals(a.Name, asset.Name + app.SigSuffix, StringComparison.OrdinalIgnoreCase));
            if (sig == null)
            {
                Log.Write(app.Name + " " + r.Tag + ": nessun file " + asset.Name + app.SigSuffix + " nella release");
                return;
            }
            byte[] raw = GitHub.DownloadAsset(r, sig, false);
            CheckSignatureText(app, r, asset, length, sha256, Encoding.UTF8.GetString(raw));
        }

        public static void CheckSignatureText(ThirdApp app, GhRelease r, GhAsset asset, long length, string sha256, string json)
        {
            string bad = "";
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                System.Text.Json.JsonElement root = doc.RootElement;
                string file = root.TryGetProperty("file", out var f) ? f.GetString() ?? "" : "";
                long size = root.TryGetProperty("size", out var z) && z.TryGetInt64(out long zv) ? zv : -1;
                string sha = root.TryGetProperty("sha256", out var h) ? (h.GetString() ?? "").ToLowerInvariant() : "";
                string tag = root.TryGetProperty("tag", out var t) ? t.GetString() ?? "" : "";
                if (file != asset.Name)
                {
                    bad = L.T("nomina il file ", "names the file ") + file;
                }
                else if (size != length)
                {
                    bad = L.T("dichiara ", "declares ") + size + L.T(" byte, scaricati ", " bytes, downloaded ") + length;
                }
                else if (sha != sha256)
                {
                    bad = L.T("SHA-256 diverso: ", "different SHA-256: ") + sha;
                }
                else if (tag.Length > 0 && tag != r.Tag)
                {
                    bad = L.T("e' della release ", "is of release ") + tag;
                }
            }
            catch (System.Text.Json.JsonException ex)
            {
                bad = L.T("non leggibile: ", "not readable: ") + ex.Message;
            }
            if (bad.Length > 0)
            {
                throw new StepException(app.Name + " " + r.Tag + ": " + asset.Name + app.SigSuffix + " " + bad + L.T(". Non apro nulla.", ". Nothing opened."));
            }
            Log.Write(app.Name + " " + r.Tag + ": " + asset.Name + app.SigSuffix + " dell'autore: nome, dimensione e SHA-256 uguali al file scaricato");
        }

        private static void Unzip(string zipFile, string target)
        {
            Directory.CreateDirectory(target);
            string root = Path.GetFullPath(target) + Path.DirectorySeparatorChar;
            using var zip = ZipFile.OpenRead(zipFile);
            foreach (ZipArchiveEntry e in zip.Entries)
            {
                string dest = Path.GetFullPath(Path.Combine(target, e.FullName));
                if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                {
                    throw new StepException(L.T("Lo zip contiene un percorso fuori dalla cartella: ", "The zip holds a path outside the folder: ") + e.FullName);
                }
                if (e.FullName.EndsWith("/", StringComparison.Ordinal) || e.FullName.EndsWith("\\", StringComparison.Ordinal))
                {
                    Directory.CreateDirectory(dest);
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                e.ExtractToFile(dest, true);
            }
        }

        /// <summary>The installer named in the catalogue, the shallowest one if the zip has a folder level.</summary>
        public static string FindLaunch(ThirdApp app, string dir)
        {
            IEnumerable<string> files;
            if (app.Launch.Contains('/'))
            {
                string tail = "/" + app.Launch.TrimStart('/');
                files = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
                    .Where(f => ("/" + Path.GetRelativePath(dir, f).Replace('\\', '/')).EndsWith(tail, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                files = Directory.EnumerateFiles(dir, app.Launch, SearchOption.AllDirectories);
            }
            string? hit = files
                .OrderBy(f => Path.GetRelativePath(dir, f).Count(c => c == '/' || c == '\\'))
                .ThenBy(f => f, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            if (hit == null)
            {
                throw new StepException(app.Name + L.T(": nello zip non c'e' l'installatore atteso (", ": the zip holds no expected installer (") + app.Launch + "). " + dir);
            }
            return hit;
        }

        /// <summary>Opens the author's installer (or the folder), in its own folder.</summary>
        public static void Open(string path)
        {
            if (Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
                return;
            }
            Log.Write("Apro l'installatore dell'autore: " + path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(path) ?? "" });
        }
    }
}
