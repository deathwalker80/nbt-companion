using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using NbtCompanion.Core;

namespace NbtCompanion.UI
{
    public partial class MainForm
    {
        // ================================================================== 12. wired CarPlay

        private TextBox _cpwOut = null!;
        private Label _cpwVerdict = null!;

        private Panel PageWiredCarPlay()
        {
            _cpwVerdict = Theme.Label("", Theme.Bold);
            _cpwVerdict.MaximumSize = new Size(880, 0);
            _cpwOut = Output();
            var notes = Theme.Label(L.T(
                "Progetto " + WiredCarPlay.Repo + " (GPL-3.0, dal 27/11/2026): l'iPhone sul cavo USB viene collegato al ricevitore CarPlay di serie della testata " +
                "(voce in iDrive, manopola, tasti al volante, Siri col microfono dell'auto, audio non compresso, brano su quadro e HUD). Col Wi-Fi dell'iPhone acceso resta la CarPlay wireless.\n" +
                "Serve la CarPlay di serie gia' attiva. Il progetto scrive righe PCM e LibPath in carplay.ini, un servizio in " + WiredCarPlay.Dir +
                " e una patch di 4 byte in RAM su Connectivity; ogni passo ha copia e annullamento.\n" +
                "Stato del progetto: provato su UNA sola auto (" + WiredCarPlay.TestedFirmware + "), nessun binario pubblicato, la patch dipende dal firmware. " +
                "Per questo l'app oggi NON installa nulla: fa solo il controllo in sola lettura qui sotto (carplay.ini, file del progetto, altre modifiche CarPlay, " +
                "compatibilita' delle patch c1/c2/w1 col firmware di questa testata) e tiene sul PC le copie di Connectivity e libconn_carplay.so che servono a costruire conn_patch. " +
                "L'installazione arriva solo dopo la prova in emulatore e in auto.",
                "Project " + WiredCarPlay.Repo + " (GPL-3.0, since 27/11/2026): the iPhone on the USB cable is connected to the head unit's own factory CarPlay receiver " +
                "(iDrive entry, knob, steering-wheel keys, Siri with the car's microphone, uncompressed sound, track on the cluster and HUD). With the iPhone's Wi-Fi on, wireless CarPlay stays.\n" +
                "Factory CarPlay must already be active. The project writes PCM lines and LibPath into carplay.ini, a service into " + WiredCarPlay.Dir +
                " and a 4-byte patch in Connectivity's RAM; every step has a backup and an undo.\n" +
                "Project status: tested on ONE car only (" + WiredCarPlay.TestedFirmware + "), no published binaries, the patch depends on the firmware. " +
                "So today the app installs NOTHING: it only runs the read-only check below (carplay.ini, the project's files, other CarPlay mods, " +
                "whether patches c1/c2/w1 match this head unit's firmware) and keeps on the PC the copies of Connectivity and libconn_carplay.so needed to build conn_patch. " +
                "The install comes only after the test in the emulator and in the car."), Theme.Body, Theme.Dim);
            notes.MaximumSize = new Size(880, 0);
            Control content = Grid((notes, 0), (_cpwVerdict, 0), (_cpwOut, 100));
            return Page(L.T("CarPlay via cavo (USB)", "Wired CarPlay (USB)"),
                L.T("Sola lettura: sulla testata non viene scritto nulla.", "Read only: nothing is written to the head unit."),
                content,
                Act(L.T("Controlla (sola lettura)", "Check (read only)"), DoWiredCheck, true),
                Act(L.T("Apri il progetto", "Open the project"), () => OpenUrl("https://github.com/" + WiredCarPlay.Repo)),
                Act(L.T("Apri cartella copie", "Open copies folder"), () => OpenFolder(AppPaths.Sub("carplay-via-cavo"))));
        }

        private void DoWiredCheck()
        {
            RunTask(L.T("CarPlay via cavo: controllo", "Wired CarPlay: check"), () =>
            {
                string sw = _unit?.SwVersion ?? "";
                WiredCheck c = WiredCarPlay.Check(_hu!, sw, AadCarKey());
                Ui(() =>
                {
                    _cpwOut.Text = c.Report();
                    _cpwVerdict.Text = c.Verdict;
                    _cpwVerdict.ForeColor = c.CarPlayIni && c.OtherMods.Count == 0 && c.Patches.TryGetValue("w1", out bool w1) && w1 && c.TestedFirmware
                        ? Theme.Good
                        : Theme.Warn;
                    return 0;
                });
            });
        }

        private static void OpenUrl(string url)
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
    }
}
