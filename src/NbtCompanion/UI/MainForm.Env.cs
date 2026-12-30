using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using NbtCompanion.Core;

namespace NbtCompanion.UI
{
    /// <summary>Page 7: the settings of nbt-aad.env as a list with choices, above the complete text.</summary>
    public sealed partial class MainForm
    {
        private ListView _envList = null!;
        private Label _envHelp = null!;
        private ComboBox _envValue = null!;
        /// <summary>The text comes from the head unit: without it a save would replace settings never seen.</summary>
        private bool _envRead;

        private Control EnvContent()
        {
            _envList = Theme.List();
            _envList.Columns.Add(L.T("Impostazione", "Setting"), Theme.S(330));
            _envList.Columns.Add(L.T("Nel testo", "In the text"), Theme.S(130));
            _envList.Columns.Add(L.T("Predefinito", "Default"), Theme.S(180));
            _envList.Columns.Add(L.T("Nome", "Name"), Theme.S(180));
            foreach (EnvSetting s in EnvSettings.Catalogue)
            {
                _envList.Items.Add(new ListViewItem(new[] { s.Title, "-", s.Default, s.Name }) { Tag = s, ForeColor = Theme.Text });
            }
            _envHelp = Theme.Label(L.T("Scegli un'impostazione dall'elenco.", "Choose a setting from the list."), Theme.Small, Theme.Dim);
            _envValue = Theme.Combo();
            _envValue.Width = Theme.S(300);
            _envBox = Theme.TextBox(true, true);
            _envBox.TextChanged += (s, e) => ShowEnvValues();
            _envList.SelectedIndexChanged += (s, e) => ShowEnvSetting();
            return Grid((_envList, 60), (_envHelp, 0),
                (Row(Theme.Label(L.T("Valore", "Value"), Theme.Bold, Theme.Dim), _envValue, Act(L.T("Metti nel testo", "Put in the text"), DoEnvSet)), 0), (_envBox, 40));
        }

        private EnvSetting? SelectedEnv()
        {
            return _envList.SelectedItems.Count > 0 ? _envList.SelectedItems[0].Tag as EnvSetting : null;
        }

        private void ShowEnvValues()
        {
            foreach (ListViewItem it in _envList.Items)
            {
                string? v = EnvSettings.Get(_envBox.Text, ((EnvSetting)it.Tag!).Name);
                string shown = v ?? "-";
                if (it.SubItems[1].Text != shown)
                {
                    it.SubItems[1].Text = shown;
                    it.ForeColor = v != null ? Theme.Good : Theme.Text;
                }
            }
        }

        private void ShowEnvSetting()
        {
            EnvSetting? s = SelectedEnv();
            if (s == null)
            {
                return;
            }
            _envHelp.Text = s.Help;
            _envValue.Items.Clear();
            _envValue.Items.AddRange(s.Choices.Cast<object>().ToArray());
            string? now = EnvSettings.Get(_envBox.Text, s.Name);
            int i = Array.FindIndex(s.Choices, c => c.Value == now);
            // a value written by hand that is not among the choices: nothing chosen, so it is not changed by mistake
            _envValue.SelectedIndex = i;
        }

        private void DoEnvSet()
        {
            EnvSetting? s = SelectedEnv();
            if (s == null || !(_envValue.SelectedItem is EnvChoice c))
            {
                Warn(L.T("Scegli un'impostazione dall'elenco e un valore.", "Choose a setting from the list and a value."));
                return;
            }
            if (!_envRead)
            {
                Warn(L.T("Prima premi \"Leggi dalla testata\": altrimenti salvando perderesti le impostazioni che ci sono gia'.",
                    "Press \"Read from the head unit\" first: otherwise saving would lose the settings already there."));
                return;
            }
            if (EnvSettings.EthernetClusterOnly(s.Name, c.Value))
            {
                string no = EnvSettings.KombiListRefusal(_unit?.Brands);
                if (no.Length > 0)
                {
                    Warn(no);
                    return;
                }
                if (!Confirm(L.T("Solo per BMW serie G col quadro via Ethernet (G30, G31, G01...). Su una serie F non funziona.\n\nDue utenti segnalano che poi con la radio FM il nome della stazione non compare.\n\nL'auto e' una serie G?",
                    "Only for G-series BMWs with an Ethernet cluster (G30, G31, G01...). It does not work on an F-series.\n\nTwo users report that the FM station name no longer shows afterwards.\n\nIs the car a G-series?")))
                {
                    return;
                }
            }
            _envBox.Text = EnvSettings.Set(_envBox.Text, s.Name, c.Value);
        }

        /// <summary>Asks before writing, with what NBT-AAD would not read as meant and what is about to be lost.</summary>
        private bool ConfirmEnv(string text)
        {
            var notes = new List<string>();
            if (!_envRead)
            {
                notes.Add(L.T("il testo non e' stato letto da questa testata: quello che c'e' ora verra' sostituito (resta una copia sul PC)",
                    "the text was not read from this head unit: what is there now gets replaced (a copy stays on the PC)"));
            }
            notes.AddRange(EnvSettings.Problems(text));
            string roller = EnvSettings.KombiListRefusal(_unit?.Brands);
            foreach (string name in new[] { EnvSettings.KombiList, EnvSettings.Cluster })
            {
                if (roller.Length > 0 && EnvSettings.EthernetClusterOnly(name, EnvSettings.Get(text, name)))
                {
                    notes.Add(name + ": " + roller);
                }
            }
            string warn = notes.Count > 0 ? L.T("ATTENZIONE:\n", "WARNING:\n") + string.Concat(notes.Take(12).Select(n => "- " + n + "\n")) + "\n" : "";
            return Confirm(warn + L.T("Scrivo questo testo nelle impostazioni di NBT-AAD (nbt-aad.env) sulla testata?", "Write this text to the NBT-AAD settings (nbt-aad.env) on the head unit?"));
        }
    }
}
