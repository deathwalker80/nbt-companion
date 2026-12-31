using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;

namespace NbtCompanion.Core
{
    /// <summary>What the head unit answers about its energy mode and state. Null fields: not read.</summary>
    public sealed class HuModeReading
    {
        public byte? EnergyMode { get; set; }
        public byte? State { get; set; }
        public string EnergyText { get; set; } = "";
        public string StateText { get; set; } = "";

        /// <summary>Fault 026300 (transport mode) active now; null when not read.</summary>
        public bool? TransportFault { get; set; }
        public string FaultText { get; set; } = "";

        /// <summary>True only when the head unit answered EnergyMode 00 (normal).</summary>
        public bool EnergyNormal
        {
            get { return EnergyMode == 0x00; }
        }

        /// <summary>True when the head unit answered an EnergyMode other than 00 (03 = Flash: black screen).</summary>
        public bool EnergyNotNormal
        {
            get { return EnergyMode.HasValue && EnergyMode.Value != 0x00; }
        }

        public string Summary()
        {
            return "EnergyMode (22 100A): " + EnergyText + " | stato (22 F186): " + StateText + " | 026300 (19 02 01): " + FaultText;
        }

        /// <summary>True when the unit itself says it is not in normal use: opening or closing SSH now would make it worse.</summary>
        public bool Abnormal
        {
            get { return EnergyNotNormal || TransportFault == true; }
        }
    }

    /// <summary>
    /// READ-ONLY diagnostic reads of the head unit over BMW HSFZ (TCP 6801), the same framing Xayanix's script uses:
    /// u32 payload length | u16 control (0x0001) | tester 0xF4 | head unit 0x63 | UDS. Only ReadDataByIdentifier (22)
    /// and the list of active faults (19 02 01) are ever sent: no session change, no routine, no write, no fault cleared.
    /// 22 100A = EnergyMode (00 normal, 03 Flash), 22 F186 = state (01 application, 02 programming, 03 flash transition).
    /// </summary>
    public static class Hsfz
    {
        public const int Port = 6801;
        public const byte Tester = 0xF4;
        public const byte HeadUnitAddress = 0x63;

        public static readonly byte[] ReadEnergyMode = { 0x22, 0x10, 0x0A };
        public static readonly byte[] ReadState = { 0x22, 0xF1, 0x86 };

        /// <summary>Faults failing now (reportDTCByStatusMask, testFailed): the same request Xayanix's script uses.</summary>
        public static readonly byte[] ReadActiveFaults = { 0x19, 0x02, 0x01 };

        public static HuModeReading ReadModes(string host, int timeoutMs = 3000)
        {
            var r = new HuModeReading();
            using var client = new TcpClient();
            NetworkStream? s = Open(client, host, timeoutMs, out string error);
            if (s == null)
            {
                r.EnergyText = r.StateText = r.FaultText = error;
                return r;
            }
            r.EnergyMode = ReadByte(s, ReadEnergyMode, out string et);
            r.EnergyText = et;
            r.State = ReadByte(s, ReadState, out string st);
            r.StateText = st;
            byte[]? faults = Ask(s, ReadActiveFaults, 0x59, 1, out string ft);
            r.TransportFault = faults == null ? null : TransportFaultIn(faults);
            r.FaultText = faults == null ? ft
                : r.TransportFault == null ? L.T("risposta non capita (", "answer not understood (") + BitConverter.ToString(faults).Replace("-", " ") + ")"
                : r.TransportFault.Value ? L.T("ATTIVO", "ACTIVE") : L.T("non attivo", "not active");
            return r;
        }

        /// <summary>Data after "59 02": status mask, then 4 bytes per fault (code, status). Null when it is not that.</summary>
        public static bool? TransportFaultIn(byte[] data)
        {
            if (data.Length < 1 || (data[0] & 1) == 0 || (data.Length - 1) % 4 != 0)
            {
                return null;
            }
            for (int i = 1; i < data.Length; i += 4)
            {
                if (data[i] == 0x02 && data[i + 1] == 0x63 && data[i + 2] == 0x00 && (data[i + 3] & 1) != 0)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>22 F101: BMW SVK (software and hardware units of the head unit, each with main.sub.patch version).</summary>
        public static readonly byte[] ReadSvkRequest = { 0x22, 0xF1, 0x01 };

        /// <summary>Read-only: sends 22 F101 and parses the answer. Never throws: Svk.Error tells what went wrong.</summary>
        public static Svk ReadSvk(string host, int timeoutMs = 3000)
        {
            using var client = new TcpClient();
            NetworkStream? s = Open(client, host, timeoutMs, out string error);
            if (s == null)
            {
                return new Svk { Error = error };
            }
            byte[]? data = ReadDid(s, ReadSvkRequest, out string text);
            if (data == null)
            {
                return new Svk { Error = text };
            }
            return Svk.Parse(data);
        }

        /// <summary>Connects to the HSFZ port; null with the reason when it cannot.</summary>
        private static NetworkStream? Open(TcpClient client, string host, int timeoutMs, out string error)
        {
            try
            {
                if (!client.ConnectAsync(host, Port).Wait(timeoutMs))
                {
                    error = L.T("nessuna connessione a ", "no connection to ") + host + ":" + Port;
                    return null;
                }
            }
            catch (Exception ex)
            {
                error = L.T("nessuna connessione a ", "no connection to ") + host + ":" + Port + " (" + Inner(ex).Message + ")";
                return null;
            }
            error = "";
            client.NoDelay = true;
            NetworkStream s = client.GetStream();
            s.ReadTimeout = timeoutMs;
            s.WriteTimeout = timeoutMs;
            return s;
        }

        /// <summary>Sends one 22 xx xx and returns the data after "62 xx xx", or null with the reason.</summary>
        private static byte[]? ReadDid(NetworkStream s, byte[] request, out string text)
        {
            if (request.Length != 3 || request[0] != 0x22)
            {
                throw new ArgumentException("only ReadDataByIdentifier is allowed");
            }
            return Ask(s, request, 0x62, 2, out text);
        }

        /// <summary>Sends one read request and returns what follows the answer code and its echo bytes, or null with the reason.</summary>
        private static byte[]? Ask(NetworkStream s, byte[] request, byte answer, int echo, out string text)
        {
            try
            {
                s.Write(Frame(request));
                DateTime end = DateTime.UtcNow.AddSeconds(5);
                while (DateTime.UtcNow < end)
                {
                    byte[] uds = ReceiveUds(s, out ushort control);
                    if (control == 0x0002 || uds.Length == 0 || uds[0] == 0x7E)
                    {
                        continue;
                    }
                    if (uds.Length >= 3 && uds[0] == 0x7F && uds[2] == 0x78)
                    {
                        continue;
                    }
                    if (uds.Length > echo && uds[0] == answer && uds.AsSpan(1, echo).SequenceEqual(request.AsSpan(1, echo)))
                    {
                        text = "";
                        return uds.AsSpan(1 + echo).ToArray();
                    }
                    if (uds.Length >= 3 && uds[0] == 0x7F && uds[1] == request[0])
                    {
                        text = L.T("rifiutato, NRC ", "refused, NRC ") + uds[2].ToString("X2") + " (" + BitConverter.ToString(uds).Replace("-", " ") + ")";
                        return null;
                    }
                }
                text = L.T("nessuna risposta", "no answer");
                return null;
            }
            catch (Exception ex)
            {
                text = L.T("errore: ", "error: ") + Inner(ex).Message;
                return null;
            }
        }

        private static Exception Inner(Exception ex)
        {
            return ex is AggregateException a && a.InnerException != null ? a.InnerException : ex;
        }

        /// <summary>Sends one 22 xx xx and returns the first data byte of the positive answer, or null with the reason.</summary>
        private static byte? ReadByte(NetworkStream s, byte[] request, out string text)
        {
            byte[]? data = ReadDid(s, request, out text);
            if (data == null)
            {
                return null;
            }
            if (data.Length == 0)
            {
                text = L.T("risposta senza dati", "answer without data");
                return null;
            }
            byte[] uds = new byte[] { 0x62, request[1], request[2] }.Concat(data).ToArray();
            text = data[0].ToString("X2") + " (" + BitConverter.ToString(uds).Replace("-", " ") + ")";
            return data[0];
        }

        public static byte[] Frame(byte[] uds)
        {
            int len = uds.Length + 2;
            var f = new byte[6 + len];
            f[0] = (byte)(len >> 24);
            f[1] = (byte)(len >> 16);
            f[2] = (byte)(len >> 8);
            f[3] = (byte)len;
            f[4] = 0x00;
            f[5] = 0x01;
            f[6] = Tester;
            f[7] = HeadUnitAddress;
            Array.Copy(uds, 0, f, 8, uds.Length);
            return f;
        }

        private static byte[] ReceiveUds(NetworkStream s, out ushort control)
        {
            byte[] h = ReadExactly(s, 6);
            int len = (h[0] << 24) | (h[1] << 16) | (h[2] << 8) | h[3];
            control = (ushort)((h[4] << 8) | h[5]);
            if (len < 0 || len > 1 << 20)
            {
                throw new IOException("HSFZ frame length " + len);
            }
            byte[] p = ReadExactly(s, len);
            if (p.Length < 2)
            {
                return Array.Empty<byte>();
            }
            return p.AsSpan(2).ToArray();
        }

        private static byte[] ReadExactly(NetworkStream s, int n)
        {
            var b = new byte[n];
            int got = 0;
            while (got < n)
            {
                int k = s.Read(b, got, n - got);
                if (k <= 0)
                {
                    throw new IOException("HSFZ closed");
                }
                got += k;
            }
            return b;
        }
    }
}
