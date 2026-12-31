using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using NbtCompanion.Core;

namespace NbtCompanion.UI
{
    /// <summary>Page 13: apps of other authors, each installed by its author's own installer (downloaded, checked, opened).</summary>
    public partial class MainForm
    {
        private readonly Dictionary<string, List<GhRelease>> _thirdReleases = new Dictionary<string, List<GhRelease>>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _thirdErrors = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _thirdFolders = new Dictionary<string, string>(StringComparer.Ordinal);
        private ThirdState? _thirdState;
        private ListView _thirdList = null!;
        private TextBox _thirdOut = null!;
        private CheckBox _cThirdPre = null!;
        private Label _lThirdUnit = null!;
        private ComboBox _cbThirdCar = null!;
        private string _thirdCar = "";

        private Panel PageThird()
        {
            _cThirdPre = Theme.Check(L.T("Usa anche le pre-release", "Also use pre-releases"), false);
            _cThirdPre.CheckedChanged += (s, e) =>
            {
                FillThirdList();
                ShowThirdDetails();
            };
            _lThirdUnit = Theme.Label("", Theme.Small, Theme.Dim);
            _cbThirdCar = Theme.Combo();
            _cbThirdCar.Width = Theme.S(170);
            _cbThirdCar.Items.AddRange(Cars.Cast<object>().ToArray());
            SelectThirdCar(_thirdCar);
            _cbThirdCar.SelectedIndexChanged += (s, e) =>
            {
                _thirdCar = (_cbThirdCar.SelectedItem as CarChoice)?.Key ?? "";
                FillThirdList();
                ShowThirdDetails();
            };
            _thirdList = Theme.List();
            _thirdList.Columns.Add("App", Theme.S(190));
            _thirdList.Columns.Add(L.T("Autore", "Author"), Theme.S(120));
            _thirdList.Columns.Add(L.T("Auto", "Car"), Theme.S(80));
            _thirdList.Columns.Add("iDrive", Theme.S(66));
            _thirdList.Columns.Add(L.T("Installatore", "Installer"), Theme.S(92));
            _thirdList.Columns.Add(L.T("Release", "Release"), Theme.S(140));
            _thirdList.Columns.Add(L.T("Sulla testata", "On the head unit"), Theme.S(110));
            _thirdList.Columns.Add(L.T("Apribile", "Can open"), Theme.S(300));
            _thirdList.SelectedIndexChanged += (s, e) => ShowThirdDetails();
            _thirdOut = Output();
            Control content = Grid((Row(Theme.Label(L.T("Auto", "Car"), Theme.Bold, Theme.Dim), _cbThirdCar, _cThirdPre, _lThirdUnit), 0), (_thirdList, 55),
                (Theme.Label(L.T("Dettagli dell'app scelta", "Details of the chosen app"), Theme.Bold, Theme.Dim), 0), (_thirdOut, 45));
            FillThirdList();
            return Page(L.T("App di altri autori", "Apps by other authors"),
                L.T("App per NBT EVO di altri progetti GitHub. NBT Companion non le installa da se': scarica la release dell'autore (SHA-256 pubblicato da GitHub controllato), " +
                    "la estrae e apre il suo installatore, che fa i propri controlli, le copie di riserva e la disinstallazione. Prima legge la testata in sola lettura: " +
                    "auto (dalla marca dell'HMI, scelta a mano quando l'HMI ne contiene piu' d'una; solo le marche dichiarate dall'autore), app gia' presenti, agganci a CarPlay che non possono stare insieme. SSH deve essere aperto (pagina 2).",
                    "NBT EVO apps from other GitHub projects. NBT Companion does not install them itself: it downloads the author's release (SHA-256 published by GitHub checked), " +
                    "unpacks it and opens the author's installer, which runs its own checks, backups and uninstall. First it reads the head unit, read only: " +
                    "car (from the brand of the HMI, chosen by hand when the HMI holds more than one; only the brands the author declares), apps already there, CarPlay hooks that cannot run together. SSH must be open (page 2)."),
                content,
                Act(L.T("Aggiorna elenco", "Refresh list"), () => RunTask(L.T("Release delle app di altri autori", "Releases of the apps by other authors"), LoadThird, false), true),
                Act(L.T("Leggi testata", "Read head unit"), () => RunTask(L.T("Lettura delle app di altri autori sulla testata", "Reading the apps by other authors on the head unit"), ReadThird)),
                Act(L.T("Scarica e apri installatore", "Download and open installer"), DoThirdOpen),
                Act(L.T("Apri cartella", "Open folder"), DoThirdFolder),
                Act(L.T("Pagina del progetto", "Project page"), () =>
                {
                    ThirdApp? a = SelectedThird();
                    if (a != null)
                    {
                        OpenUrl(a.ProjectUrl);
                    }
                }));
        }

        /// <summary>The car of the page: from the HMI when it holds one brand only, otherwise chosen by hand.</summary>
        private void SelectThirdCar(string car)
        {
            CarChoice? c = Cars.FirstOrDefault(x => x.Key == car);
            if (c != null)
            {
                _cbThirdCar.SelectedItem = c;
            }
            else
            {
                _cbThirdCar.SelectedIndex = -1;
            }
        }

        private ThirdApp? SelectedThird()
        {
            return _thirdList.SelectedItems.Count > 0 ? ThirdParty.Find((string)_thirdList.SelectedItems[0].Tag!) : null;
        }

        private GhRelease? ThirdRelease(ThirdApp a)
        {
            return _thirdReleases.TryGetValue(a.Id, out List<GhRelease>? list) ? ThirdParty.Latest(a, list, _cThirdPre.Checked) : null;
        }

        private static string KindText(ThirdApp a)
        {
            return a.Kind == ThirdKind.Manual ? L.T("a mano", "by hand") : "Windows";
        }

        private void LoadThird()
        {
            foreach (ThirdApp a in ThirdParty.Catalogue)
            {
                try
                {
                    List<GhRelease> list = ThirdParty.Releases(a);
                    _thirdReleases[a.Id] = list;
                    _thirdErrors.Remove(a.Id);
                    GhRelease? st = ThirdParty.Latest(list, false);
                    GhRelease? pre = ThirdParty.Latest(list, true);
                    Log.Write(a.Name + " (" + a.Repo + "): " + list.Count + " release col file da scaricare; ultima " + (st != null ? st.Tag + (st.Prerelease ? " (pre-release)" : "") : "-")
                        + (pre != null && pre != st ? ", pre-release piu' recente " + pre.Tag : ""));
                }
                catch (StepException ex)
                {
                    _thirdErrors[a.Id] = ex.Message.Split('\n')[0];
                    Log.Write(a.Name + ": elenco non disponibile: " + _thirdErrors[a.Id]);
                }
            }
            UiDo(() =>
            {
                FillThirdList();
                ShowThirdDetails();
            });
        }

        private void ReadThird()
        {
            _thirdState = ThirdParty.ReadState(_hu!, _unit?.Brands ?? new List<string>());
            UiDo(() =>
            {
                if (_thirdState.Car.Length > 0)
                {
                    _thirdCar = _thirdState.Car;
                    SelectThirdCar(_thirdCar);
                }
                FillThirdList();
                ShowThirdDetails();
            });
        }

        private void FillThirdList()
        {
            string keep = _thirdList.SelectedItems.Count > 0 ? (string)_thirdList.SelectedItems[0].Tag! : "";
            _thirdList.BeginUpdate();
            _thirdList.Items.Clear();
            foreach (ThirdApp a in ThirdParty.Catalogue)
            {
                GhRelease? r = ThirdRelease(a);
                string rel = r != null ? r.Tag + (r.Prerelease ? " (pre)" : "")
                    : _thirdErrors.ContainsKey(a.Id) ? L.T("non letta", "not read")
                    : _thirdReleases.ContainsKey(a.Id) ? L.T("nessuna", "none") : "-";
                string on = _thirdState == null ? "-" : _thirdState.Present.Contains(a.Id) ? L.T("presente", "present") : L.T("assente", "absent");
                string refusal = ThirdParty.Refusal(a, _thirdState, _thirdCar);
                string can = refusal.Length == 0 ? (r != null ? L.T("si'", "yes") : L.T("si', dopo \"Aggiorna elenco\"", "yes, after \"Refresh list\"")) : refusal;
                if (refusal.Length == 0 && ThirdParty.Notes(a, _thirdState).Count > 0)
                {
                    can += L.T(" (leggi i dettagli)", " (read the details)");
                }
                var it = new ListViewItem(new[] { a.Name, a.Author, a.BrandsText, a.Generations, KindText(a), rel, on, can }) { Tag = a.Id };
                it.ForeColor = refusal.Length == 0 ? Theme.Text : Theme.Dim;
                _thirdList.Items.Add(it);
                if (a.Id == keep)
                {
                    it.Selected = true;
                }
            }
            _thirdList.EndUpdate();
            string brand = _thirdState == null ? "" : _thirdState.Id4 ? "iDrive 4" : _thirdState.Car.Length > 0 ? ThirdParty.CarText(_thirdState.Car) : L.T("con piu' marche (auto da scegliere)", "with more brands (choose the car)");
            _lThirdUnit.Text = _thirdState == null
                ? L.T("testata non letta", "head unit not read")
                : L.T("testata letta: HMI ", "head unit read: HMI ") + brand
                    + ", NBT-AAD " + (_thirdState.NbtAad ? L.T("presente", "present") : L.T("assente", "absent"));
        }

        private void ShowThirdDetails()
        {
            ThirdApp? a = SelectedThird();
            if (a == null)
            {
                _thirdOut.Text = L.T("Scegli un'app nell'elenco.", "Choose an app in the list.");
                return;
            }
            var sb = new StringBuilder();
            sb.AppendLine(a.Name + " - " + a.Author + "  (" + a.ProjectUrl + ")");
            if (a.Caution.Length > 0)
            {
                // first, where it shows without scrolling
                sb.AppendLine(L.T("ATTENZIONE: ", "WARNING: ") + a.Caution + ".");
            }
            sb.AppendLine();
            sb.AppendLine(a.What);
            sb.AppendLine();
            sb.AppendLine(L.T("Serve: ", "Needs: ") + a.Needs);
            sb.AppendLine(L.T("Provata dall'autore su: ", "Tried by the author on: ") + a.Tested);
            sb.AppendLine(L.T("Marche dichiarate: ", "Declared brands: ") + a.BrandsText + "   iDrive: " + a.Generations + L.T("   Licenza: ", "   Licence: ") + a.LicenseText);
            sb.AppendLine(L.T("Installazione: ", "Installation: ") + a.How);
            if (a.Group.Length > 0)
            {
                string others = string.Join(", ", ThirdParty.Catalogue.Where(o => o.Group == a.Group && o.Id != a.Id).Select(o => o.Name));
                sb.AppendLine(L.T("Aggancia CarPlay: una sola alla volta tra ", "Hooks CarPlay: only one at a time among ") + a.Name + ", " + others + ".");
            }
            if (a.NotWithNbtAad)
            {
                sb.AppendLine(L.T("L'autore dice di non usarla insieme a NBT-AAD.", "The author says not to use it together with NBT-AAD."));
            }
            if (a.MinTag.Length > 0)
            {
                sb.AppendLine(L.T("Release offerte: dalla ", "Releases offered: from ") + a.MinTag + L.T(" in poi, perche' ", " on, because ") + a.MinWhy + ".");
            }
            if (a.CarTag.Length > 0)
            {
                sb.AppendLine(L.T("Release proposta: ", "Release offered: ") + a.CarTag + L.T(", l'ultima che l'autore da' per provata in auto. Le successive si vedono con \"Usa anche le pre-release\".",
                    ", the last one the author reports as tried in a car. Later ones show with \"Also use pre-releases\"."));
            }
            if (a.SigSuffix.Length > 0)
            {
                sb.AppendLine(L.T("Se la release ha il file ", "When the release has the file ") + "<zip>" + a.SigSuffix
                    + L.T(" dell'autore, il suo nome, dimensione e SHA-256 devono essere quelli del file scaricato.",
                        " of the author, its name, size and SHA-256 must be the downloaded file's."));
            }
            sb.AppendLine();
            GhRelease? r = ThirdRelease(a);
            if (r != null)
            {
                GhAsset? f = ThirdParty.AssetOf(a, r);
                sb.AppendLine(L.T("Release: ", "Release: ") + r.Name + " (" + r.Tag + (r.Prerelease ? ", pre-release" : "") + ", " + r.Published.ToString("yyyy-MM-dd") + ")");
                if (f != null)
                {
                    sb.AppendLine(L.T("File: ", "File: ") + f.Name + " (" + FileSize(f.Size) + "), SHA-256 "
                        + (f.Sha256.Length > 0 ? f.Sha256 : L.T("non pubblicato da GitHub: non si scarica", "not published by GitHub: not downloaded")));
                }
            }
            else if (_thirdErrors.TryGetValue(a.Id, out string? err))
            {
                sb.AppendLine(L.T("Elenco delle release non letto: ", "Release list not read: ") + err);
            }
            else
            {
                sb.AppendLine(L.T("Release non ancora lette: \"Aggiorna elenco\".", "Releases not read yet: \"Refresh list\"."));
            }
            string refusal = ThirdParty.Refusal(a, _thirdState, _thirdCar);
            sb.AppendLine(refusal.Length == 0
                ? L.T("Controlli sulla testata: superati.", "Head-unit checks: passed.")
                : L.T("Non si apre: ", "Not opened: ") + refusal + ".");
            foreach (string n in ThirdParty.Notes(a, _thirdState).Where(n => n != a.Caution))
            {
                sb.AppendLine(L.T("Attenzione: ", "Warning: ") + n + ".");
            }
            _thirdOut.Text = sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        private static string FileSize(long bytes)
        {
            return bytes >= 10L << 20 ? (bytes >> 20) + " MB" : (bytes / 1024) + " KB";
        }

        private void DoThirdOpen()
        {
            ThirdApp? a = SelectedThird();
            if (a == null)
            {
                Warn(L.T("Scegli un'app nell'elenco.", "Choose an app in the list."));
                return;
            }
            GhRelease? r = ThirdRelease(a);
            if (r == null)
            {
                Warn(L.T("Release non lette: premi \"Aggiorna elenco\".", "Releases not read: press \"Refresh list\"."));
                return;
            }
            string what = a.Kind == ThirdKind.Manual
                ? L.T("scarico ", "I download ") + a.Name + " " + r.Tag + L.T(" e apro la cartella: l'installazione si fa a mano come dice l'autore (", " and open the folder: it is installed by hand as the author says (") + a.How + ")"
                : L.T("scarico ", "I download ") + a.Name + " " + r.Tag + L.T(" e apro l'installatore di ", " and open the installer of ") + a.Author;
            string notes = string.Concat(ThirdParty.Notes(a, _thirdState).Select(n => L.T("Attenzione: ", "Warning: ") + n + ".\n\n"));
            GhAsset? pack = ThirdParty.AssetOf(a, r);
            if (pack != null && pack.Size > 100L << 20)
            {
                what += L.T(". Sono ", ". That is ") + FileSize(pack.Size) + L.T(" (l'avanzamento e' nel log)", " (progress in the log)");
            }
            if (!Confirm(what + ".\n\n" + notes + L.T(
                "Da quel momento lavora il programma dell'autore: NBT Companion non scrive nulla sulla testata. L'installatore chiede la password SSH (quella di pagina 1). Procedo?",
                "From then on the author's program works: NBT Companion writes nothing to the head unit. The installer asks for the SSH password (the one on page 1). Go ahead?")))
            {
                return;
            }
            RunTask(L.T("App di altri autori: ", "Apps by other authors: ") + a.Name, () =>
            {
                // fresh read right before: brand, apps already there, CarPlay hooks
                _thirdState = ThirdParty.ReadState(_hu!, _unit?.Brands ?? new List<string>());
                if (_thirdState.Car.Length > 0)
                {
                    _thirdCar = _thirdState.Car;
                }
                UiDo(() =>
                {
                    SelectThirdCar(_thirdCar);
                    FillThirdList();
                });
                string refusal = ThirdParty.Refusal(a, _thirdState, _thirdCar);
                if (refusal.Length > 0)
                {
                    throw new StepException(a.Name + L.T(": non si apre: ", ": not opened: ") + refusal + ".");
                }
                foreach (string n in ThirdParty.Notes(a, _thirdState))
                {
                    Log.Write("ATTENZIONE " + a.Name + ": " + n);
                }
                if (a.CopyCodesFirst)
                {
                    FscCopy.Result codes = FscCopy.Save(_hu!, _disc?.Vin ?? "");
                    if (!codes.Complete && !Ui(() => Confirm(codes.Text() + "\n\n" + L.T(
                            "L'autore chiede di non installare senza una copia dei codici. Apro lo stesso l'installatore?",
                            "The author asks not to install without a copy of the codes. Open the installer anyway?"))))
                    {
                        throw new StepException(a.Name + L.T(": annullato, copia dei codici FSC non completa.", ": cancelled, copy of the FSC codes not complete."));
                    }
                }
                string path = ThirdParty.Prepare(a, r);
                _thirdFolders[a.Id] = ThirdParty.Folder(a, r);
                ThirdParty.Open(path);
                Log.Write(a.Name + " " + r.Tag + ": " + (a.Kind == ThirdKind.Manual ? "cartella aperta: " : "installatore dell'autore aperto: ") + path);
                UiDo(ShowThirdDetails);
            });
        }

        private void DoThirdFolder()
        {
            ThirdApp? a = SelectedThird();
            if (a == null)
            {
                Warn(L.T("Scegli un'app nell'elenco.", "Choose an app in the list."));
                return;
            }
            GhRelease? r = ThirdRelease(a);
            string dir = _thirdFolders.TryGetValue(a.Id, out string? d) ? d : r != null ? ThirdParty.Folder(a, r) : "";
            if (dir.Length == 0 || !System.IO.Directory.Exists(dir))
            {
                Warn(L.T("Nessuna release scaricata per ", "No release downloaded for ") + a.Name + ".");
                return;
            }
            OpenFolder(dir);
        }
    }
}
