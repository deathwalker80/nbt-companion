# NBT Companion

One Windows program (a single `.exe`, nothing to install) for **BMW / MINI / Toyota Supra NBT EVO (ID5/ID6)** head
units: it connects to the car over the ENET cable, opens SSH if it is closed, installs / updates / restores
[NBT-AAD](https://github.com/Sq00ky/Supra-iDrive6-Android-Auto) (native Android Auto by Sq00ky / nanaisu) with a few
options, and can close SSH again at the end. No PuTTY, no USB stick.

**Status: 1.3.9, not tested in a car yet.** The transfer layer and every head-unit script were run against a simulated
unit (OpenSSH + the same shell scripts); the first car tests are on a MINI F60 (`NBTevo_Y21432J`).

## What it does

| Program | Author | Status |
|---|---|---|
| NBT Plus: iDrive plugins and phone apps ([idrive-plus](https://github.com/deathwalker80/idrive-plus)) | DeathWalkeR | **Tested** (tried in a car and distributed) |
| NBT Companion | DeathWalkeR | Under development |
| Home screen tile and former CarLife look ([nbt-aa-tile](https://github.com/deathwalker80/nbt-aa-tile)) | DeathWalkeR | Under development |
| MINI Sport ([nbt-evo-apps](https://github.com/deathwalker80/nbt-evo-apps)) | DeathWalkeR | **Tested** (MINI F60, 16/11) |
| The other nbt-evo-apps apps | DeathWalkeR | Under development |
| NBT-AAD | Sq00ky / nanaisu | Third party |

| Page | |
|---|---|
| 1 Connection | Finds the head unit on the diagnostic network (HSFZ announcement, UDP 6811) and reads the VIN, checks SSH port 22, logs in as `root` (address and ID5/ID6 default password pre-filled and editable; the password is never saved). When the head unit is not reached it says why, with the steps to take: no network port, cable without signal, wrong address, car silent, SSH closed. Then it run a transfer self-test: a test file with all 256 byte values is written to the staging folder on hu-omap and read back. The staging folder is `/var/opt/nbtc` (physical path of the `/var` partition, e.g. `/fs/sda1/opt/nbtc`), emptied after every operation: `/dev/shmem` is not used because on the cars it refuses sub-folders. Before use the app checks that the folder can be created, that the partition has at least 64 MB free and that sub-folders really work; otherwise nothing is installed. Then it reads what the unit is: the software version iDrive shows under Navigation > Settings > Position and software version (`/opt/sys/etc/nbt_version.txt`, e.g. `NBTevo_Y21432J`; a version that does not start with `NBTevo_` is flagged), the brand in the HMI, and whether it still has iDrive 4: then nothing of this app is installed on it and page 13 has NBT Evo ID4 for it. **Automatic connection:** with the cable in, the app tries port 22 on the address of page 1, the HSFZ gateway and `169.254.199.99` / `169.254.199.119` every few seconds and connects with the password of page 1; it stops after a refused password or a manual "Disconnect", and starts again with "Connect" or when the cable is plugged in again. |
| 2 SSH | Opens SSH when it is closed and closes it again (see below). |
| 3 Android Auto (NBT-AAD) | Lists releases **and pre-releases** (sorted by date, with notes), downloads `nbt-aad` + `Releases.zip` (+ `kombi-player` when the release has it: the cluster / HUD map, NBT-AAD v1.9.131 and later), checks GitHub's SHA-256, ARM/QNX ELF, the 5 plugin files, free space, and that the new binary starts on the unit (`--license`) before anything is changed. Update as in Sq00ky's guide: stop nbt-aad (and kombi-player), `nbt-aad` -> `nbt-aad.old`, plugin folder -> `/opt/aa/NbtAad.old` (never inside `Plugins`), `kombi-player` -> `kombi-player.old`, copy the new one (`kombi-player` next to `nbt-aad`, chmod 755), read back every file (SHA-256), firewall rule with the built-in `--pf-check` / `--pf-install`, left alone when the driver removed the rules from iDrive (`/opt/aa/pf-auto.off`, NBT-AAD v1.9.123 and later), when an automatic install by nbt-aad failed (`/opt/aa/pf-auto.failed`: it is retried from iDrive with Install PF Rules) or when `nbt-aad.env` has `NBT_PF_AUTO=0`. Keeps 1 or 2 versions. One-click restore of the previous version (swap, `kombi-player` included). The status shows whether `kombi-player` is there, empty or without the execute permission, and matches the release of the installed `nbt-aad`; when it is missing, "Read installed" offers to install the same release again, complete. `nbt-aad.env` is not touched. NBT-AAD installed as an **NBTApps package** (NBT-AAD #216, releases from v1.9.84: executable `nbt-aad` in `/var/opt/nbtapp/apps/com.github.sq00ky.android-auto`) is recognised: version shown, hand install / restore refused (it would put two `nbt-aad` on the unit), updates from the NBTApps catalogue. **Car manufacturer:** reads NBT-AAD's `/var/opt/aa/vehicle` (the same entry as NBT-AAD's Settings page in iDrive, v1.9.112 and later) and, after asking, sets it from the brand of the HMI (`mini` -> `mini`, `bmw` / `bmwm` / `bmwi` -> `bmw`); it says so when `NBT_VEHICLE` in `nbt-aad.env` wins over the file. From v1.9.123 NBT-AAD also uses it for the fallback Wi-Fi Direct name. |
| 4 Menu position | Moves the "Android Auto" and "Open Android Auto" entries between Media/Radio (`insertStateID="20"`) and MINI Connected / ConnectedDrive (`"50"`; checked on MINI, not checked on BMW). Done automatically at every update if the option is on. |
| 5 Home screen tile | [nbt-aa-tile](https://github.com/deathwalker80/nbt-aa-tile): RAM test, boot install, removal, status. |
| 6 Former CarLife look | nbt-aa-tile's `aa-menu-look`: "Android Auto" texts and your own PNGs instead of the CarLife ones (MINI, BMW, BMW M, BMW i), factory files backed up once, full restore. It changes only the CarLife entry that the tile of page 5 brings up: before applying, the app checks that the tile is installed at boot or running and asks before going on without it (the files would change but nothing would be visible). At the end it says in plain words which files changed, where the originals are and that a reboot is needed. It also logs `/dev/shmem/version_textdb.txt` (read only), to find out which brand texts the menu uses. The kit is the `aa-menu-look-<version>.zip` with the highest version among the non-pre-releases of deathwalker80/nbt-aa-tile (e.g. `aa-menu-look-2.3.zip`, aa-look 1.1), checked with GitHub's SHA-256 and the kit's SHA256SUMS. Images under `images/bmw/` are used for `bmwm` and `bmwi` since kit 2.2 and for `mini` since kit 2.3: the BMW M and BMW i tile images go in `bmw/id6l/widgetasset/CarLifePad/resources/`, and the big picture beside the entry in Media/Radio (the square with the C), for every brand, MINI included, is `bmw/id6l/assetDB/Domains/content_preview/cp_baidu_mono/cp_baidu_mono.png`, 540 x 477 RGBA (the size is checked on the PC, before anything is sent). With brand `mini` and a kit before 2.3 the images under `images/bmw/` are not installed: the app says so before going on and in the outcome. With `mini` and kit 2.3 any PNG put under `images/bmw/` is installed (the BMW CarLifePad images too, if left there). Moving to a new kit: "Apply" again with the same brand, no restore (it starts again from the factory copy). NBT Companion holds no images: the PNGs to install (the originals, the Android Auto logo or others) are chosen by whoever uses it, in a folder with the same layout as the kit's `images/`. "Read the head unit" (read only) says whether the tile is there, lists the CarLife / Baidu images of the brand's folders with thumbnails next to the ones to install, and tells for each one whether it is original or changed, comparing it with the factory copies that aa-menu-look, icone-aa and solo-c keep in `/opt/aa` (no kit copy: no kit known to the app has changed it); a copy of what was read stays on the PC. Double-click a row to see the images big. A new image whose size differs from the one in the car is refused on the PC. The images to install can be saved as defaults for brand + head-unit software version (also offered after a successful "Apply") and are offered again when a head unit of the same kind is read. |
| 7 NBT-AAD settings (`nbt-aad.env`) | The most asked-for settings as a list: value now, default, what it does, and the documented values to choose from; below it the complete file, editable by hand. Read, change, write back (previous version saved on the PC); before writing, the app points out what NBT-AAD would not read (more than 63 settings, lines over 159 characters, lines that are not `NAME=value`, settings written twice). `NBT_KOMBI_LIST` (tracks on the steering-wheel roller) and `NBT_CLUSTER=g30` (G-series cluster profile), both for BMWs with an Ethernet cluster, ask first and are refused on a MINI. The list follows NBT-AAD v1.9.134. Hand install: `/opt/aa/nbt-aad.env`; NBTApps package: `/var/opt/nbtapp/data/com.github.sq00ky.android-auto/nbt-aad.env`. |
| 8 Diagnostics | Read-only ZIP with logs and state. Never raw device reads. It also says in plain words when NBT-AAD's log holds one of two known causes: a cluster map profile without a working `kombi-player`, and the wireless link refused because the phone has Bluetooth audio off. Only NBT-AAD's last start counts (from v1.9.134 a restart appends to the log); `nbt-aad.old.log` is in the ZIP too. The ZIP also holds BMW's crash counter (as it is, its format is not documented), and the app warns when the head unit has reformatted its data partition (`/var/PARTITION_REFORMATTED.txt`). **"Copy FSC codes"** saves the two files with the activation codes (`pers_NBTCarHUSwt` and `kiss/SWT`) on the PC, read only; they are private, so they are never in the ZIP, and the app does not write them back. Before it opens the installer of CarPlay Advanced (page 13) this copy is made by itself, as that author asks ([issue #122](https://github.com/st1ng/nbtevo-carplay-advanced/issues/122)). |
| 9 NBT Plus apps | [iDrive Plus / NBT Plus](https://github.com/deathwalker80/idrive-plus): downloads the phone APK (generic NBT Plus or MINI / BMW / Supra Plus, GitHub SHA-256 checked) and installs or removes the iDrive plugins of the latest `USB_vNN.zip` with its own `00-installa.sh` / `10-togli.sh`, run from the staging folder on hu-omap. |
| 10 NBT EVO apps | [nbt-evo-apps](https://github.com/deathwalker80/nbt-evo-apps) (apps that run on the head unit itself, e.g. MINI Sport, and the next ones): reads the latest release with the stick zip (`nbt-evo-apps*.zip`), checks it (GitHub SHA-256, `files.sum` of every package with the POSIX cksum `pkg.sh` uses, QNX ARM libraries), shows every package with its brand, status, version in the release and version installed, and installs / updates / removes / restores it with the stick's own `pkg.sh` run from the staging folder on hu-omap (`NEA_STICK`). An app for another brand is not installed. "Download zip" saves the release zip for a USB stick. |
| 11 Updates | One list with NBT Companion, NBT-AAD and DeathWalkeR's programs: what is on the connected unit (compared by SHA-256) against the latest release on GitHub, and "Update selected". Only what is already installed is updated from here (the first install stays on its own page). NBT-AAD: only a known build older than the latest release is offered; a newer pre-release is never taken back, a new pre-release is only signalled (install it from page 3), an unknown build is left alone. After an update the list is checked again. |
| 12 Wired CarPlay | [nbt-evo-wired-carplay](https://github.com/bw0711/nbt-evo-wired-carplay) (bw0711, GPL-3.0): wired (USB) Apple CarPlay through the head unit's own factory receiver. **Read only, nothing is installed:** the project works on three cars (`NBTevo_N18032I`, `NBTevo_U19384I`, `NBTevo_Y22292I`), has no published binaries and its in-memory patch depends on the firmware. The check reads `/var/opt/conn/carplay/carplay.ini` (FormatSupport and PCM lines, `LibPath`, the project's backups), `/var/opt/nbt-cp`, other CarPlay mods that hook the same place (carplay-6wa, nbtevo-carplay-advanced), and copies `/opt/conn/bin/Connectivity` and `libconn_carplay.so` to the PC (`%LOCALAPPDATA%\NBT-Companion\carplay-via-cavo\<car>`, the project's own read-only `conn-pull`; head-unit code: keep it private). It then tells whether patches c1, c2 and w1 of `conn-patch/gen_tab.py` match this firmware byte for byte. |
| 13 Apps by other authors | Apps for the NBT EVO from other GitHub projects: iDriveDeck (inotbarnacle), Custom ID6 Apps and Game Room (CalgonDD), OwlDrive (mygse), HUD Plus (LeongKY), BMW iDrive 6 CarPlay HUD (ftojke) and its wizard (huddiedev), CarPlay Advanced (st1ng), carplay-6wa (zelnkup), IDRIVE Gauge App (MGD4096), and NBT Evo ID4 (Kordoff @ Cars Done): Android Auto and CarPlay for an NBT EVO that still has iDrive 4, the only one opened on such a unit and refused on any other; while pre-releases are not asked for, it offers the last version reported in use in cars (1.8.1 beta). **NBT Companion does not install them itself:** it downloads the author's release file (straight to disk with progress in the log, no limit on the total time, a copy already on the PC is used again; GitHub's SHA-256 and size checked, a file without a published SHA-256 is refused), unpacks it (no path outside its folder) into `%LOCALAPPDATA%\NBT-Companion\third-party` and opens the author's own installer, which keeps its own checks, backups and uninstall; for the apps without a Windows installer it opens the folder and shows how the author installs it. CarPlay Advanced: only releases from 2.0.0-rc.1 on (before it the turn-by-turn only `--hud` install had no bootloop guard, the author's warning), opened with the author's `carplay-advanced.exe`; when the release has the author's `.sig.json`, its file name, size and SHA-256 must match the download (the signature itself is not checked: the author's key is not in NBT Companion). The author's install record (`/var/opt/hmi/data/rw/carplaymenu/install_record`) is read: an older `--hud` install, or one without a record, is flagged so it can be updated; with NBT-AAD on the unit it says the author has not tested the two together (same cluster and HUD channels). Right before, it reads the head unit (read only, one shell line of `[ -e ... ]`): which of these apps are there, NBT-AAD, and the car (from the brand of the HMI; when the HMI holds more than one brand, as some units do, the car is chosen by hand). An installer is opened only for a car the author declares (for MINI only CarPlay Advanced and, on iDrive 4, NBT Evo ID4), with no other app that hooks the same CarPlay process (CarPlay Advanced, carplay-6wa and the ftojke bridge: one at a time) and, for the two ftojke installers, without NBT-AAD, as their authors say. For Custom ID6 Apps it shows the author's warning: uninstall them before flashing or tuning with MHD, BM3 or MGFlasher. Stable releases by default, pre-releases with a box. |

Colour icons of the Android Auto entry (`NbtAad_ALL_Images.zip`) are kept at every update: the ones of the plugin on
the unit, else the last change saved for this car, else the copy kept on the PC, else a file you choose. Before anything
is written the install shows the icons side by side: the ones in the car, the ones going in and the last change saved
for this car (brand + head-unit software version, e.g. `mini_NBTevo_Y21432J`), and asks to go on. Icons different from
the release ones are saved on the PC as that car's last change at the end of the install.

**Self-update:** at start (and from the "Updates" page) the app looks at the releases of this repository
(no pre-releases). A release must have the asset `NBT-Companion.exe`: the app checks GitHub's SHA-256 and the version
inside the exe, renames itself to `NBT-Companion.exe.old`, puts the new exe in its place and restarts. It asks before
updating. It works only while the repository is public.

**Screen scale:** every size follows the scale of the screen (100%, 125%, 150%, 175%...): text, lists, cards and
buttons grow together. At start every page is measured at the window's real width; when the screen is too small for it
(a 14" 1920x1080 at 150%, a 1366x768) the window is maximized and text and sizes are reduced by the ratio that makes
everything fit; the window cannot be made smaller than that. A page higher than the room (e.g. page 6) scrolls inside
itself instead of making the text smaller. Descriptions, buttons and the state chips go
to a new line instead of being cut; the log below the pages can be made taller or shorter with its divider. A change of
scale while the app is open needs a restart. `tools/Shots` draws every page at the scale and size of other screens.

Every operation is written to a complete log (`%LOCALAPPDATA%\NBT-Companion\logs`). The password never reaches it.
The app never reboots the head unit: reboot by hand (power button 30 s).

## Opening / closing SSH

The app uses Xayanix's [nbt-evo-ssh-unlocker](https://github.com/Xayanix/nbt-evo-ssh-unlocker). That repository has
no licence, so **none of its code is in this program or this repository**: the app downloads
`nbt_optdebug_flash.py` from GitHub onto your PC, pinned to commit `1791228` (7 Nov 2026) and checked with its
SHA-256, runs its self-test, then runs it with your Python 3 (`--commit` to open, `--commit --revert` to close).
A newer commit of that repository is used only after you approve it in the app. Commit `be3dec1` (30 Dec 2026) checks the
head unit before and after and stops at the first refused step; the app understands its messages, but it was run on a
simulated unit only and its author says the recovery still needs validation on hardware, so it is not the default.

What the script does (from its README): HSFZ 6801, programming session, security access level 3, then it writes
`/fs/sda0/opt/sys/etc/starter.cfg` with `OPT_DEBUG` from `STOP` to `RUN` directly on the running unit; after the
reboot SSH 22, telnet 23 and qconn 8000 are open as root. Closing writes the factory `starter.cfg` back.
NBT-Evo 007.xxx family only, **not** 001_05x. Before running the script the app reads the head unit's SVK (`22 F101`, read only, also with the **"Read software version"** button) and refuses on a unit whose SWFL / BTLD is 001.05x; when the SVK cannot be read or understood, it says so and asks. SSH left open can raise fault code B7F8E5
([NBT-AAD issue #190](https://github.com/Sq00ky/Supra-iDrive6-Android-Auto/issues/190)).

Before running the script the app checks port 22: **"Open SSH" is refused when SSH already answers**, and "Close SSH"
asks for an extra confirmation when port 22 does not answer (closing is then only for putting the factory
`starter.cfg` back on a unit that does not start). The reason: on 19 Nov 2026 "Open SSH" was run on a BMW whose SSH was
already open; the script put the unit in Flash energy mode (black screen), was refused at its step 4 (nothing
written), could not clear the energy mode (six refused `EnergyOff`) and reset the unit; the unit came back only after a
forced reboot and coding of the HU in E-Sys.

After the script, and with the **"Read energy mode"** button, the app reads the energy mode (`22 100A`, 00 normal,
03 Flash), the state (`22 F186`) and whether fault `026300` (transport mode) is active (`19 02 01`) over HSFZ, **read
only**, and says it in plain words when the unit is not back in the normal mode. The same is read before the script: when
the unit is not in normal use, the script is not started.

**Known risk, shown by the app before every opening and closing:** in issues
[#3](https://github.com/Xayanix/nbt-evo-ssh-unlocker/issues/3) and
[#6](https://github.com/Xayanix/nbt-evo-ssh-unlocker/issues/6) of Xayanix's repository the script put other head units
in Flash mode, was refused and left them on a black screen. According to the people it happened to, it happens on units
patched with HUTOOL3 (FSC), not on the ones done with Feature Installer. The app cannot check whether a unit is
patched: if it is patched with HUTOOL3, do not open SSH with this method. **If the screen stays black**, do not run open
or close again, and check transport mode (fault `026300`) before any flash: two owners got the screen back just by
deleting it, one with ISTA's service function "Delete transport mode" (#7), one with INPA (#3). Other units were brought back with a flash in
E-Sys (BTLD, SWFL, CAFD) or with Feature Installer (on a G30, after the flash, CarPlay was gone). In
[#7](https://github.com/Xayanix/nbt-evo-ssh-unlocker/issues/7) another user reports a frozen unit (black screen, dead
buttons).

## Requirements

* Windows 10/11 x64.
* ENET (OBD to Ethernet) cable, network adapter with a `169.254.x.x` address.
* For opening/closing SSH only: Python 3 (the app can start `winget install Python.Python.3.12` for you).

## Build

```
dotnet publish src/NbtCompanion/NbtCompanion.csproj -c Release -o out
```

.NET 8 SDK, output `out/NBT-Companion.exe` (self-contained single file). SSH.NET 2024.2.0 is used on purpose: it is
the last version with `ssh-dss` host keys. Its two published advisories are about `ScpClient`, which this program
does not use.

## Licence and credits

PolyForm Noncommercial 1.0.0, see `LICENSE.md`. Noncommercial use only.

* **Sq00ky / nanaisu** - NBT-AAD (PolyForm Noncommercial). This app does not include or redistribute its binaries:
  it downloads them from GitHub onto the user's PC.
* **Xayanix** - nbt-evo-ssh-unlocker (downloaded and run on the user's PC, not included).
* **RRudkinp** - the CarLife tile mechanism and the `text.db` work behind nbt-aa-tile and aa-menu-look.
* **mhmm-ok** - ideas from the AutoUpdating APK installer (pre-checks, `--license` start test).
* **The authors of the apps of page 13** (inotbarnacle, CalgonDD, mygse, LeongKY, ftojke, huddiedev, st1ng, zelnkup,
  MGD4096, Kordoff @ Cars Done) - their apps and installers, under their own licences. Nothing of them is included: the app downloads their
  releases from GitHub onto the user's PC and opens their installers.
* **DeathWalkeR** - this program.

Not affiliated with or endorsed by BMW, MINI, Toyota, Google, Sq00ky or Xayanix. Use at your own risk.

## In italiano

App Windows unica per le NBT EVO: collegamento via cavo ENET, apertura/chiusura SSH (script di Xayanix scaricato sul
PC, non incluso), installazione/aggiornamento/ripristino di NBT-AAD con controlli prima di scrivere, voci in MINI
Connected / ConnectedDrive, casella nella home, grafica ex CarLife, `nbt-aad.env`, diagnostica. Interfaccia in
italiano e inglese. Indirizzo e password predefiniti ID5/ID6 gia' inseriti e modificabili; password mai salvata. Si aggiorna da solo dalle release di GitHub (chiede prima). Riavvio della testata sempre a mano.

Collegamento automatico: col cavo inserito l'app prova da sola la porta 22 sugli indirizzi standard e si collega con la
password predefinita; legge la versione software della testata (quella di Navigazione > Impostazioni > Posizione e
versione software, es. `NBTevo_Y21432J`) e la marca nell'HMI. Si ferma dopo una password rifiutata o uno "Scollega".

NBT-AAD installato come pacchetto NBTApps (#216 di NBT-AAD, dalla v1.9.84): riconosciuto e mostrato; l'installazione e
il ripristino a mano vengono rifiutati (ci sarebbero due nbt-aad), si aggiorna dal catalogo NBTApps; nbt-aad.env si
legge e scrive nella cartella dati del pacchetto.

Pagina 10 "App NBT EVO": le app di nbt-evo-apps che girano sulla testata (MINI Sport e le prossime), dall'ultima release
con lo zip della chiavetta: controllo dello zip, installazione / aggiornamento / rimozione / versione precedente col
pkg.sh della chiavetta eseguito dalla cartella di appoggio di hu-omap (/var/opt/nbtc); "Scarica zip" salva lo zip per la chiavetta USB.

Pagina 11 "Aggiornamenti": NBT Companion, NBT-AAD e i programmi di DeathWalkeR in un unico elenco, con quello che c'e'
sulla testata (confronto SHA-256 o versione) e l'ultima release su GitHub; aggiorna solo cio' che e' gia' installato.
Apertura SSH rifiutata se l'SSH e' gia' aperto; chiusura con conferma in piu' se la porta 22 non risponde. Dopo lo
script, e col pulsante "Leggi modalita' energia", l'app legge in sola lettura la modalita' energia della testata
(22 100A: 00 normale, 03 Flash = schermo nero) e l'errore 026300 (modalita' trasporto), e lo dice in chiaro. Li legge
anche prima: se la testata non e' in uso normale lo script non parte. Se lo schermo resta nero non rilanciare: prima di un
flash controlla la modalita' trasporto (due proprietari ne sono usciti solo togliendola, uno con ISTA, uno con INPA).

Pagina 2 (SSH): prima di lanciare lo script legge in sola lettura la SVK della testata (22 F101, anche col pulsante
"Leggi versione software") e si rifiuta sulle 001_05x; se non riesce a capirlo lo dice e chiede.

Pagina 3 (NBT-AAD): dalla v1.9.131 installa anche `kombi-player` (mappa su quadro e HUD) accanto a `nbt-aad`, con la
copia `.old` e il ripristino, e lo mostra nello stato. La regola del firewall non viene reinstallata se e' stata tolta da iDrive (`/opt/aa/pf-auto.off`,
NBT-AAD v1.9.123 e successive), se un'installazione automatica di nbt-aad e' fallita o se in nbt-aad.env c'e'
`NBT_PF_AUTO=0`. Pulsante "Marca dell'auto": imposta, dopo conferma, la voce Car manufacturer di NBT-AAD
(`/var/opt/aa/vehicle`) dalla marca dell'HMI.

Pagina 12 "CarPlay via cavo": controllo in sola lettura per nbt-evo-wired-carplay di bw0711 (carplay.ini, file del
progetto, altre modifiche CarPlay, patch c1/c2/w1 confrontate col firmware della testata, copie di Connectivity e
libconn_carplay.so sul PC). Non installa nulla: il progetto funziona su tre auto.

Pagina 13 "App di altri autori": iDriveDeck, Custom ID6 Apps, Game Room, OwlDrive, HUD Plus, CarPlay HUD di ftojke e
la sua procedura guidata, CarPlay Advanced, carplay-6wa, Gauge App e NBT Evo ID4 (Android Auto e CarPlay per le NBT EVO che
hanno ancora iDrive 4: si apre solo su quelle, dove il resto di questa app non si installa). L'app non le installa da se': scarica la release
dell'autore (SHA-256 di GitHub controllato), la estrae e apre l'installatore dell'autore. Prima legge la testata in sola
lettura e lo apre solo per un'auto dichiarata dall'autore (per MINI solo CarPlay Advanced e, con iDrive 4, NBT Evo ID4), senza un'altra modifica che
aggancia CarPlay e, per le due di ftojke, senza NBT-AAD. CarPlay Advanced: solo release dalla 2.0.0-rc.1 (prima
l'installazione solo frecce `--hud` non aveva la protezione dal boot loop), aperte con `carplay-advanced.exe`
dell'autore; il suo `.sig.json` deve avere nome, dimensione e SHA-256 del file scaricato. Legge il registro
d'installazione dell'autore e segnala un'installazione `--hud` vecchia o senza registro; con NBT-AAD presente avvisa che
l'autore non li ha provati insieme.

Pagina 3: lo stato segnala anche un `kombi-player` vuoto o senza permesso di esecuzione. Se manca, "Leggi installata"
propone di reinstallare completa la stessa release.

Pagina 1: quando la testata non viene raggiunta l'app dice il motivo e cosa fare (presa di rete assente, cavo senza
segnale, indirizzo sbagliato, auto che non risponde, SSH chiuso).

Pagina 7 "Impostazioni di NBT-AAD": elenco delle impostazioni piu' richieste con valore attuale, predefinito, spiegazione
e valori documentati da scegliere; sotto resta il file completo. `NBT_KOMBI_LIST` (brani con la rotella al volante) e
`NBT_CLUSTER=g30` valgono solo per le BMW serie G col quadro via Ethernet: chiedono conferma e sulle MINI vengono
rifiutate. L'elenco segue NBT-AAD v1.9.134.

Pagina 8: la diagnostica dice in chiaro se nel log di NBT-AAD c'e' una di due cause note (profilo della mappa del quadro
senza `kombi-player` funzionante; collegamento senza fili rifiutato perche' il telefono ha l'audio Bluetooth spento).
Conta solo l'ultimo avvio di NBT-AAD; nello ZIP c'e' anche `nbt-aad.old.log`. Avvisa se la testata ha riformattato la partizione dati. "Copia codici FSC" salva sul PC, in sola
lettura, i due file coi codici di attivazione: sono privati, non vanno nello ZIP e l'app non li riscrive. La copia parte da
sola prima di aprire l'installatore di CarPlay Advanced.
Pagina 13: Custom ID6 Apps va disinstallato prima di un flash con MHD, BM3 o MGFlasher (avviso dell'autore). I file grandi (Custom ID6 Apps 2.2.0 pesa 789 MB) si scaricano direttamente su disco, senza limite di tempo.

Scala dello schermo: ogni misura segue la scala di Windows; sugli schermi piccoli la finestra si ingrandisce e riduce
testo e misure finche' tutto ci sta. Una pagina piu' alta dello spazio (es. la 6) scorre al suo interno invece di
rimpicciolire il testo.

Pagina 6 (grafica ex CarLife): prima di applicare controlla che la casella sia installata o in funzione (senza casella la
voce non si vede) e a fine operazione scrive in chiaro cosa e' cambiato, dove sono gli originali e che serve il riavvio.

Stato: **testati** NBT Plus (plugin iDrive e app) e MINI Sport; NBT Companion, casella nella home, grafica ex CarLife e
le altre app di nbt-evo-apps **in sviluppo**; NBT-AAD e' di terzi.
