using System;
using System.Collections.Generic;
using System.Linq;

namespace NbtCompanion.Core
{
    /// <summary>
    /// Known causes in NBT-AAD's own log (nbt-aad.log, since its last start), in plain words with what to do. Only lines NBT-AAD
    /// writes itself for exactly that cause; no guesses.
    /// </summary>
    public static class LogHints
    {
        public static List<string> Read(string daemonLog)
        {
            var found = new List<string>();
            string[] lines = daemonLog.Split('\n');
            if (lines.Any(l => l.Contains("[KombiNav] Cluster map profile is on but its player", StringComparison.Ordinal)))
            {
                found.Add(L.T("In Android Auto e' scelto un profilo della mappa per il quadro, ma kombi-player non parte: la mappa resta spenta. Reinstalla NBT-AAD dalla pagina 3, oppure metti \"Cluster map profile\" su Off.",
                    "Android Auto has a cluster map profile chosen, but kombi-player cannot run: the map stays off. Install NBT-AAD again from page 3, or set \"Cluster map profile\" to Off."));
            }
            if (lines.Any(l => l.Contains("no Bluetooth audio link to the car (A2DP_SOURCE(0)) and the car has", StringComparison.Ordinal)))
            {
                found.Add(L.T("L'auto rifiuta il collegamento senza fili perche' il telefono ha l'audio Bluetooth spento: in iDrive apri i dispositivi mobili, scegli il telefono e spunta Audio. Non e' un problema di codifica.",
                    "The car refuses the wireless link because the phone has Bluetooth audio off: in iDrive open Mobile devices, choose the phone and tick Audio. It is not a coding problem."));
            }
            return found;
        }
    }
}
