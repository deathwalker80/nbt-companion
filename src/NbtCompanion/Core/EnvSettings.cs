using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace NbtCompanion.Core
{
    public sealed class EnvChoice
    {
        /// <summary>Value written in nbt-aad.env; null = the line is taken out (NBT-AAD's default).</summary>
        public string? Value { get; set; }
        public string It { get; set; } = "";
        public string En { get; set; } = "";

        public override string ToString()
        {
            return (Value == null ? "" : Value + " - ") + L.T(It, En);
        }
    }

    public sealed class EnvSetting
    {
        public string Name { get; set; } = "";
        public string TitleIt { get; set; } = "";
        public string TitleEn { get; set; } = "";
        public string DefaultIt { get; set; } = "";
        public string DefaultEn { get; set; } = "";
        public string HelpIt { get; set; } = "";
        public string HelpEn { get; set; } = "";
        public EnvChoice[] Choices { get; set; } = Array.Empty<EnvChoice>();

        public string Title => L.T(TitleIt, TitleEn);
        public string Default => L.T(DefaultIt, DefaultEn);
        public string Help => L.T(HelpIt, HelpEn);
    }

    /// <summary>
    /// The settings of nbt-aad.env most asked for, with the values NBT-AAD documents (milestone-7/readme.md of v1.9.134,
    /// checked against its sources), and the edits of the text: nothing here writes to the head unit.
    /// </summary>
    public static class EnvSettings
    {
        /// <summary>Limits of NBT-AAD: what is over them is not read.</summary>
        public const int MaxSettings = 63;
        public const int MaxLine = 159;

        public const string KombiList = "NBT_KOMBI_LIST";
        public const string Cluster = "NBT_CLUSTER";

        private static EnvChoice C(string? value, string it, string en)
        {
            return new EnvChoice { Value = value, It = it, En = en };
        }

        private static EnvChoice Unset => C(null, "predefinito (toglie la riga)", "default (removes the line)");

        public static readonly EnvSetting[] Catalogue =
        {
            new EnvSetting
            {
                Name = KombiList, TitleIt = "Rotella al volante: brani su quadro e HUD", TitleEn = "Steering-wheel roller: tracks in cluster and HUD",
                DefaultIt = "Supra e profilo g30", DefaultEn = "Supra and g30 profile",
                HelpIt = "Precedente / titolo / successivo nella finestra del quadro. Serve sulle BMW serie G col quadro via Ethernet (G30, G31, G01...) quando la rotella non cambia brano; "
                    + "dalla v1.9.134 e' gia' attiva col profilo BMW G-series. NON serve su serie F e MINI. Due utenti segnalano che poi con la radio FM il nome della stazione non compare (NBT-AAD #451, #472).",
                HelpEn = "Previous / title / next in the cluster's pop-up. For G-series BMWs with an Ethernet cluster (G30, G31, G01...) when the roller does not change track; "
                    + "since v1.9.134 it is already on with the BMW G-series profile. NOT for F-series and MINI. Two users report that the FM station name no longer shows afterwards (NBT-AAD #451, #472).",
                Choices = new[] { Unset, C("1", "attiva", "on"), C("0", "spenta", "off") },
            },
            new EnvSetting
            {
                Name = Cluster, TitleIt = "Tipo di quadro per le frecce", TitleEn = "Cluster type for the arrows",
                DefaultIt = "scelta fatta in iDrive", DefaultEn = "as set in iDrive",
                HelpIt = "La stessa scelta di \"HUD profiles\" in iDrive, su cui vince. g30 (dalla v1.9.134) e' per le BMW serie G col quadro via Ethernet: frecce e, da solo, l'elenco dei brani. "
                    + "I 6wa sono per le BMW serie F col quadro 6WA.",
                HelpEn = "The same choice as \"HUD profiles\" in iDrive, and it wins over it. g30 (since v1.9.134) is for G-series BMWs with an Ethernet cluster: arrows and, by itself, the track list. "
                    + "The 6wa ones are for F-series BMWs with the 6WA cluster.",
                Choices = new[] { Unset, C("g30", "BMW serie G", "BMW G-series"), C("6wa", "BMW serie F, 6WA", "BMW F-series, 6WA"), C("6wa-f30", "BMW F30, 6WA", "BMW F30, 6WA"), C("6wa-f15", "BMW F15, 6WA", "BMW F15, 6WA"), C("j29", "Toyota Supra", "Toyota Supra") },
            },
            new EnvSetting
            {
                Name = "NBT_CLUSTER_ROUTE_ONLY", TitleIt = "Mappa sul quadro solo durante un percorso", TitleEn = "Cluster map only during a route",
                DefaultIt = "mappa sempre", DefaultEn = "map always",
                HelpIt = "Senza una destinazione impostata in Android Auto la mappa sul quadro non si vede. Serve un profilo in \"Cluster map profile\". Dalla v1.9.134.",
                HelpEn = "With no destination set in Android Auto the cluster map is not shown. Needs a \"Cluster map profile\". Since v1.9.134.",
                Choices = new[] { Unset, C("1", "solo col percorso", "only with a route") },
            },
            new EnvSetting
            {
                Name = "NBT_KOMBI_TEMPS", TitleIt = "Temperature al posto della mappa", TitleEn = "Temperatures instead of the map",
                DefaultIt = "scelta fatta in iDrive", DefaultEn = "as set in iDrive",
                HelpIt = "Olio, acqua ed esterna al posto della mappa su quadro o HUD. Serve un profilo in \"Cluster map profile\". Vince sulla casella di iDrive.",
                HelpEn = "Oil, coolant and outside temperature instead of the map in cluster or HUD. Needs a \"Cluster map profile\". Wins over the iDrive checkbox.",
                Choices = new[] { Unset, C("1", "temperature", "temperatures"), C("0", "mappa", "map") },
            },
            new EnvSetting
            {
                Name = "NBT_KOMBI_CARD", TitleIt = "Brano al posto della mappa", TitleEn = "Track instead of the map",
                DefaultIt = "scelta fatta in iDrive", DefaultEn = "as set in iDrive",
                HelpIt = "Titolo, artista e avanzamento al posto della mappa mentre suona la musica. Serve un profilo in \"Cluster map profile\". Vince sulla casella di iDrive.",
                HelpEn = "Title, artist and progress instead of the map while music plays. Needs a \"Cluster map profile\". Wins over the iDrive checkbox.",
                Choices = new[] { Unset, C("1", "brano", "track"), C("0", "mappa", "map") },
            },
            new EnvSetting
            {
                Name = "NBT_VID_FPS", TitleIt = "Fluidita' del video", TitleEn = "Video frame rate",
                DefaultIt = "30 dal telefono", DefaultEn = "30 from the phone",
                HelpIt = "30 alleggerisce la testata (provato dagli autori su una F22); 60 chiede 60 immagini al secondo al telefono.",
                HelpEn = "30 is lighter for the head unit (tried by the authors on an F22); 60 asks the phone for 60 frames per second.",
                Choices = new[] { Unset, C("30", "piu' leggero", "lighter"), C("60", "piu' fluido", "smoother") },
            },
            new EnvSetting
            {
                Name = "NBT_VID_RES", TitleIt = "Risoluzione del video", TitleEn = "Video resolution",
                DefaultIt = "1280x720", DefaultEn = "1280x720",
                HelpIt = "800x480 e' meno nitido ma piu' leggero. 1920x1080 non e' in elenco: ha bloccato una testata da 2 GB.",
                HelpEn = "800x480 is softer but lighter. 1920x1080 is not listed: it crashed a 2 GB head unit.",
                Choices = new[] { Unset, C("1", "800x480", "800x480"), C("2", "1280x720", "1280x720") },
            },
            new EnvSetting
            {
                Name = "NBT_VID_DPI", TitleIt = "Grandezza di testo e icone", TitleEn = "Text and icon size",
                DefaultIt = "140 a 720p", DefaultEn = "140 at 720p",
                HelpIt = "Piu' alto = tutto piu' grande ma meno spazio. Da circa 150 la barra laterale puo' non bastare piu' per tutte le icone. Vince su \"Display density\" di iDrive.",
                HelpEn = "Higher = everything bigger but less room. From about 150 the side bar may no longer hold all its icons. Wins over iDrive's \"Display density\".",
                Choices = new[] { Unset, C("120", "piu' piccolo", "smaller"), C("130", "poco piu' piccolo", "slightly smaller"), C("150", "poco piu' grande", "slightly bigger"), C("160", "piu' grande", "bigger") },
            },
            new EnvSetting
            {
                Name = "NBT_NIGHT_MODE", TitleIt = "Tema giorno / notte", TitleEn = "Day / night theme",
                DefaultIt = "segue l'auto", DefaultEn = "follows the car",
                HelpIt = "Di serie Android Auto cambia tema insieme a iDrive.", HelpEn = "By default Android Auto changes theme together with iDrive.",
                Choices = new[] { Unset, C("0", "sempre giorno", "always day"), C("1", "sempre notte", "always night") },
            },
            new EnvSetting
            {
                Name = "NBT_DRIVER_SIDE", TitleIt = "Lato di guida", TitleEn = "Driver's side",
                DefaultIt = "sinistra", DefaultEn = "left",
                HelpIt = "Non viene letto dall'auto: sulle auto con guida a destra va impostato.", HelpEn = "It is not read from the car: set it on right-hand drive cars.",
                Choices = new[] { Unset, C("left", "sinistra", "left"), C("right", "destra", "right") },
            },
            new EnvSetting
            {
                Name = "NBT_MENU_RETURN", TitleIt = "Schermata iDrive dopo il collegamento", TitleEn = "iDrive screen after connecting",
                DefaultIt = "home", DefaultEn = "home",
                HelpIt = "Dove va iDrive appena Android Auto e' collegato.", HelpEn = "Where iDrive goes once Android Auto is connected.",
                Choices = new[] { Unset, C("home", "schermata principale", "home screen"), C("media", "elenco Media/Radio", "Media/Radio list"), C("off", "resta nel menu di Android Auto", "stays in the Android Auto menu") },
            },
            new EnvSetting
            {
                Name = "NBT_KNOB_INVERT", TitleIt = "Verso della manopola iDrive", TitleEn = "iDrive knob direction",
                DefaultIt = "normale", DefaultEn = "normal",
                HelpIt = "Serve quando la manopola scorre al contrario.", HelpEn = "For when the knob scrolls the wrong way.",
                Choices = new[] { Unset, C("1", "invertito", "reversed") },
            },
            new EnvSetting
            {
                Name = "NBT_BACK_HOLD_MS", TitleIt = "Tasto BACK tenuto: riduce Android Auto", TitleEn = "BACK held: minimises Android Auto",
                DefaultIt = "2500 ms", DefaultEn = "2500 ms",
                HelpIt = "Quanto tenere premuto BACK per tornare a iDrive.", HelpEn = "How long to hold BACK to go back to iDrive.",
                Choices = new[] { Unset, C("1000", "1 secondo", "1 second"), C("1500", "1.5 secondi", "1.5 seconds"), C("4000", "4 secondi", "4 seconds"), C("0", "spento", "off") },
            },
            new EnvSetting
            {
                Name = "NBT_PTT_ASSISTANT", TitleIt = "Tasto voce tenuto: Assistente Google", TitleEn = "Voice button held: Google Assistant",
                DefaultIt = "attivo", DefaultEn = "on",
                HelpIt = "La pressione breve resta sempre della voce di iDrive.", HelpEn = "A short press always stays with iDrive's own voice.",
                Choices = new[] { Unset, C("0", "spento", "off") },
            },
            new EnvSetting
            {
                Name = "NBT_BT_AUTO_SOURCE", TitleIt = "Passa da solo all'audio Bluetooth", TitleEn = "Switches to Bluetooth audio by itself",
                DefaultIt = "scelta fatta in iDrive", DefaultEn = "as set in iDrive",
                HelpIt = "Con 0 la radio FM continua quando parte Android Auto; le chiamate e la scelta a mano del Bluetooth funzionano comunque. Vince sulla casella di iDrive. Dalla v1.9.134.",
                HelpEn = "With 0 FM radio keeps playing when Android Auto starts; calls and choosing Bluetooth by hand still work. Wins over the iDrive checkbox. Since v1.9.134.",
                Choices = new[] { Unset, C("0", "la radio continua", "radio keeps playing"), C("1", "passa al Bluetooth", "switches to Bluetooth") },
            },
            new EnvSetting
            {
                Name = "NBT_BROWSER_ENT_RATE", TitleIt = "Frequenza dell'audio nativo", TitleEn = "Native audio rate",
                DefaultIt = "scelta fatta in iDrive", DefaultEn = "as set in iDrive",
                HelpIt = "Vale solo con l'audio nativo, non col Bluetooth. A 48000 la musica del telefono non viene ricampionata (provato dagli autori su una F30). Vince sulla casella di iDrive. Dalla v1.9.134.",
                HelpEn = "Only with native audio, not with Bluetooth. At 48000 the phone's music is not resampled (tried by the authors on an F30). Wins over the iDrive checkbox. Since v1.9.134.",
                Choices = new[] { Unset, C("48000", "senza ricampionare", "no resampling"), C("44100", "come prima", "as before") },
            },
            new EnvSetting
            {
                Name = "NBT_RADIO_TILE", TitleIt = "Radio di iDrive dentro Android Auto", TitleEn = "iDrive radio inside Android Auto",
                DefaultIt = "scelta fatta in iDrive", DefaultEn = "as set in iDrive",
                HelpIt = "Stazione, testo e immagine di DAB e FM nel riquadro musica. Vince sulla casella di iDrive.",
                HelpEn = "Station, text and picture of DAB and FM in the media tile. Wins over the iDrive checkbox.",
                Choices = new[] { Unset, C("1", "mostra", "show"), C("0", "nascondi", "hide") },
            },
            new EnvSetting
            {
                Name = "NBT_PHONE_GPS", TitleIt = "Posizione GPS", TitleEn = "GPS position",
                DefaultIt = "scelta fatta in iDrive", DefaultEn = "as set in iDrive",
                HelpIt = "Usa il GPS del telefono invece di quello dell'auto. Vince sulla casella di iDrive.", HelpEn = "Uses the phone's GPS instead of the car's. Wins over the iDrive checkbox.",
                Choices = new[] { Unset, C("1", "telefono", "phone"), C("0", "auto", "car") },
            },
        };

        private static string[] Lines(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        }

        private static bool IsActive(string line)
        {
            return line.Length > 0 && line[0] != '#' && line.IndexOf('=') > 0;
        }

        /// <summary>Value of a setting in the text (last line wins), null when it is not there.</summary>
        public static string? Get(string text, string name)
        {
            string? v = null;
            foreach (string l in Lines(text))
            {
                if (l.StartsWith(name + "=", StringComparison.Ordinal))
                {
                    v = l.Substring(name.Length + 1).TrimEnd();
                }
            }
            return v;
        }

        /// <summary>
        /// The text with the setting at that value (null = without it). The line stays where it was, further lines of the same
        /// setting go away, everything else (comments, order, other settings) is untouched.
        /// </summary>
        public static string Set(string text, string name, string? value)
        {
            var lines = Lines(text).ToList();
            int first = lines.FindIndex(l => l.StartsWith(name + "=", StringComparison.Ordinal));
            if (first >= 0)
            {
                for (int i = lines.Count - 1; i > first; i--)
                {
                    if (lines[i].StartsWith(name + "=", StringComparison.Ordinal))
                    {
                        lines.RemoveAt(i);
                    }
                }
                if (value == null)
                {
                    lines.RemoveAt(first);
                }
                else
                {
                    lines[first] = name + "=" + value;
                }
            }
            else if (value != null)
            {
                int end = lines.Count;
                while (end > 0 && lines[end - 1].Trim().Length == 0)
                {
                    end--;
                }
                lines.Insert(end, name + "=" + value);
                if (end + 1 == lines.Count)
                {
                    lines.Add("");
                }
            }
            return string.Join("\r\n", lines);
        }

        /// <summary>What NBT-AAD would not read as meant; empty = nothing.</summary>
        public static List<string> Problems(string text)
        {
            var found = new List<string>();
            string[] lines = Lines(text);
            int active = lines.Count(IsActive);
            if (active > MaxSettings)
            {
                found.Add(L.T("ci sono " + active + " impostazioni: NBT-AAD legge solo le prime " + MaxSettings, active + " settings: NBT-AAD reads the first " + MaxSettings + " only"));
            }
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i];
                string row = L.T("riga ", "line ") + (i + 1) + ": ";
                if (l.Trim().Length == 0 || l[0] == '#')
                {
                    continue;
                }
                if (l.Length > MaxLine)
                {
                    found.Add(row + L.T("piu' lunga di " + MaxLine + " caratteri, verrebbe spezzata", "longer than " + MaxLine + " characters, it would be split"));
                }
                if (!Regex.IsMatch(l, "^[A-Za-z_][A-Za-z0-9_]*="))
                {
                    found.Add(row + L.T("non e' NOME=valore (niente spazi prima del nome o attorno a =)", "is not NAME=value (no spaces before the name or around =)"));
                }
            }
            foreach (string dup in lines.Where(IsActive).Select(l => l.Substring(0, l.IndexOf('='))).GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key))
            {
                found.Add(dup + L.T(" e' scritta piu' volte", " is written more than once"));
            }
            return found;
        }

        /// <summary>Values made for an Ethernet cluster only: the roller list and the G-series profile, which brings it along.</summary>
        public static bool EthernetClusterOnly(string name, string? value)
        {
            return name == KombiList && value == "1" || name == Cluster && value == "g30";
        }

        /// <summary>
        /// Why the roller list and the G-series profile must not be switched on for this car ("" = nothing known against it). A MINI is always an F-series
        /// car: its cluster is not on Ethernet and the list never connects.
        /// </summary>
        public static string KombiListRefusal(List<string>? brands)
        {
            return brands != null && brands.Count > 0 && brands.All(b => b == "mini")
                ? L.T("Questa testata e' di una MINI: il suo quadro non e' via Ethernet, l'impostazione non funziona e non va attivata.",
                    "This head unit is from a MINI: its cluster is not on Ethernet, the setting does not work and must not be switched on.")
                : "";
        }
    }
}
