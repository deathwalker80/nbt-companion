using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace NbtCompanion.Core
{
    /// <summary>One unit of the SVK: process class, SGBM id and main.sub.patch version.</summary>
    public sealed class SvkEntry
    {
        public byte Class { get; set; }
        public uint Id { get; set; }
        public byte Main { get; set; }
        public byte Sub { get; set; }
        public byte Patch { get; set; }

        public string ClassName
        {
            get
            {
                switch (Class)
                {
                    case 0x01: return "HWEL";
                    case 0x02: return "HWAP";
                    case 0x03: return "HWFR";
                    case 0x05: return "CAFD";
                    case 0x06: return "BTLD";
                    case 0x07: return "FLSL";
                    case 0x08: return "SWFL";
                    case 0x09: return "SWFF";
                    case 0x0A: return "SWPF";
                    case 0x0B: return "ONPS";
                    case 0x0F: return "FAFP";
                    case 0x1A: return "TLRT";
                    case 0x1B: return "TPRG";
                    default: return "0x" + Class.ToString("X2");
                }
            }
        }

        /// <summary>As BMW writes it, e.g. SWFL_00001ffd_007_051_002.</summary>
        public string Name
        {
            get { return ClassName + "_" + Id.ToString("x8") + "_" + Main.ToString("000") + "_" + Sub.ToString("000") + "_" + Patch.ToString("000"); }
        }
    }

    /// <summary>Software family of the head unit for Xayanix's script, from the SVK.</summary>
    public enum SvkFamily
    {
        /// <summary>SVK not read or not understood: the app cannot tell.</summary>
        Unknown,
        /// <summary>An SWFL with version 007.xxx.xxx: the family Xayanix's starter.cfg is made for.</summary>
        Evo007,
        /// <summary>An SWFL or BTLD with version 001.05x.xxx: Xayanix says "do NOT use" (different starter.cfg).</summary>
        Evo001_05x,
    }

    /// <summary>
    /// BMW SVK (22 F101), read only. Layout as E-Sys shows it: a short header (SVK version, programming dependency,
    /// 2-byte number of units, programming date), then 8 bytes per unit (process class, 4-byte SGBM id, main, sub,
    /// patch), then a fingerprint. The header length is not taken for granted: Parse accepts a layout only if the
    /// count and every unit make sense, and otherwise says it did not understand the answer (Unknown, never a guess).
    /// </summary>
    public sealed class Svk
    {
        public string Error { get; set; } = "";
        public byte[] Raw { get; set; } = Array.Empty<byte>();
        public List<SvkEntry> Entries { get; } = new List<SvkEntry>();

        public bool Understood
        {
            get { return Error.Length == 0 && Entries.Count > 0; }
        }

        public SvkFamily Family
        {
            get
            {
                if (!Understood)
                {
                    return SvkFamily.Unknown;
                }
                // 001_05x first: a unit that shows both is refused
                if (Entries.Any(e => (e.Class == 0x08 || e.Class == 0x06) && e.Main == 1 && e.Sub >= 50 && e.Sub <= 59))
                {
                    return SvkFamily.Evo001_05x;
                }
                if (Entries.Any(e => e.Class == 0x08 && e.Main == 7))
                {
                    return SvkFamily.Evo007;
                }
                return SvkFamily.Unknown;
            }
        }

        public string FamilyText
        {
            get
            {
                switch (Family)
                {
                    case SvkFamily.Evo007:
                        return L.T("famiglia 007.xxx (quella prevista dallo script di Xayanix)", "family 007.xxx (the one Xayanix's script is made for)");
                    case SvkFamily.Evo001_05x:
                        return L.T("famiglia 001_05x: lo script di Xayanix NON va usato", "family 001_05x: Xayanix's script must NOT be used");
                    default:
                        return Understood
                            ? L.T("famiglia non riconosciuta (nessuna SWFL 007.xxx ne' 001.05x)", "family not recognised (no SWFL 007.xxx nor 001.05x)")
                            : L.T("SVK non letta o non interpretata: ", "SVK not read or not understood: ") + (Error.Length > 0 ? Error : "?");
                }
            }
        }

        /// <summary>Every unit, one per line, then the raw answer (for the log).</summary>
        public string Report()
        {
            var sb = new StringBuilder();
            sb.Append("SVK (22 F101): ").Append(FamilyText).Append("\r\n");
            foreach (SvkEntry e in Entries)
            {
                sb.Append("  ").Append(e.Name).Append("\r\n");
            }
            if (Raw.Length > 0)
            {
                sb.Append("  raw: ").Append(BitConverter.ToString(Raw).Replace("-", " ")).Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>Known process classes; a layout that gives any other class is not taken.</summary>
        private static readonly byte[] KnownClasses = { 0x01, 0x02, 0x03, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0F, 0x10, 0x1A, 0x1B };

        /// <summary>Parses the data after "62 F1 01".</summary>
        public static Svk Parse(byte[] data)
        {
            var svk = new Svk { Raw = data };
            if (data.Length < 12)
            {
                svk.Error = L.T("risposta troppo corta (", "answer too short (") + data.Length + " byte)";
                return svk;
            }
            int count = (data[2] << 8) | data[3];
            if (count < 1 || count > 64)
            {
                svk.Error = L.T("numero di unita' non plausibile (", "implausible number of units (") + count + ")";
                return svk;
            }
            // header length: 7 first (version, dependency, count, 3-byte date), then the others from 4 to 10; the first
            // that gives only known classes and at least one SWFL wins
            foreach (int header in new[] { 7, 4, 5, 6, 8, 9, 10 })
            {
                if (header + count * 8 > data.Length)
                {
                    continue;
                }
                var list = new List<SvkEntry>();
                bool ok = true;
                for (int i = 0; i < count && ok; i++)
                {
                    int o = header + i * 8;
                    var e = new SvkEntry
                    {
                        Class = data[o],
                        Id = (uint)((data[o + 1] << 24) | (data[o + 2] << 16) | (data[o + 3] << 8) | data[o + 4]),
                        Main = data[o + 5],
                        Sub = data[o + 6],
                        Patch = data[o + 7],
                    };
                    ok = KnownClasses.Contains(e.Class) && e.Id != 0;
                    list.Add(e);
                }
                if (ok && list.Any(e => e.Class == 0x08))
                {
                    svk.Entries.AddRange(list);
                    return svk;
                }
            }
            svk.Error = L.T("formato non riconosciuto", "format not recognised");
            return svk;
        }
    }
}
