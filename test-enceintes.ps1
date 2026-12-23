# Test : jouer le meme son sur plusieurs sorties audio en meme temps.
# Sans -Sorties : affiche juste la liste des sorties.
# Exemples :
#   .\test-enceintes.ps1 -Sorties "Rebel","EssB"                    (sans correction)
#   .\test-enceintes.ps1 -Sorties "Rebel","EssB" -Retards 120,0     (retards en ms)
#   .\test-enceintes.ps1 -Sorties "Rebel","EssB" -Mesurer           (mesure avec le micro du PC)
# La mesure garde le son en memoire seulement : rien n'est ecrit sur le disque.
param(
    [string[]]$Sorties,
    [int[]]$Retards,
    [switch]$Mesurer,
    [string]$Micro = "seau de micro",
    [int]$Secondes = 20,
    [double]$Volume = 0.25
)

$ErrorActionPreference = "Stop"

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public static class Enceintes
{
    const int Rate = 48000;

    [StructLayout(LayoutKind.Sequential)]
    struct Format {
        public ushort tag, channels;
        public uint rate, bytesPerSec;
        public ushort blockAlign, bits, extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Header {
        public IntPtr data;
        public uint length, recorded;
        public IntPtr user;
        public uint flags, loops;
        public IntPtr next, reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Caps {
        public ushort mid, pid;
        public uint version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name;
        public uint formats;
        public ushort channels, reserved;
        public uint support;
    }

    [DllImport("winmm.dll")] static extern uint waveOutGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int waveOutGetDevCapsW(IntPtr id, out Caps caps, int size);
    [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, uint id, ref Format f, IntPtr cb, IntPtr inst, uint flags);
    [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

    [DllImport("winmm.dll")] static extern uint waveInGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int waveInGetDevCapsW(IntPtr id, out Caps caps, int size);
    [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, uint id, ref Format f, IntPtr cb, IntPtr inst, uint flags);
    [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
    [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);

    public static string[] Liste()
    {
        var noms = new List<string>();
        for (int i = 0; i < waveOutGetNumDevs(); i++) {
            Caps c;
            waveOutGetDevCapsW((IntPtr)i, out c, Marshal.SizeOf(typeof(Caps)));
            noms.Add(c.name);
        }
        return noms.ToArray();
    }

    public static string[] Micros()
    {
        var noms = new List<string>();
        for (int i = 0; i < waveInGetNumDevs(); i++) {
            Caps c;
            waveInGetDevCapsW((IntPtr)i, out c, Marshal.SizeOf(typeof(Caps)));
            noms.Add(c.name);
        }
        return noms.ToArray();
    }

    static void Verifier(int err, string action)
    {
        if (err != 0) throw new Exception(action + " impossible (erreur " + err + ")");
    }

    // Joue un son par sortie (stereo 16 bits, 48 kHz), toutes les sorties demarrant ensemble.
    public static void Jouer(int[] ids, short[][] sons)
    {
        var f = new Format { tag = 1, channels = 2, rate = Rate, bytesPerSec = Rate * 4, blockAlign = 4, bits = 16 };
        int taille = Marshal.SizeOf(typeof(Header));
        var sorties = new List<IntPtr>();
        var headers = new List<IntPtr>();
        var datas = new List<IntPtr>();
        try {
            double limite = 0;
            for (int i = 0; i < ids.Length; i++) {
                IntPtr h;
                Verifier(waveOutOpen(out h, (uint)ids[i], ref f, IntPtr.Zero, IntPtr.Zero, 0), "Ouverture de la sortie " + ids[i]);
                sorties.Add(h);
                IntPtr data = Marshal.AllocHGlobal(sons[i].Length * 2);
                datas.Add(data);
                Marshal.Copy(sons[i], 0, data, sons[i].Length);
                IntPtr p = Marshal.AllocHGlobal(taille);
                headers.Add(p);
                Marshal.StructureToPtr(new Header { data = data, length = (uint)(sons[i].Length * 2) }, p, false);
                Verifier(waveOutPrepareHeader(h, p, taille), "Preparation");
                limite = Math.Max(limite, sons[i].Length / 2.0 / Rate + 5);
            }
            for (int i = 0; i < sorties.Count; i++)
                Verifier(waveOutWrite(sorties[i], headers[i], taille), "Lecture");
            var chrono = System.Diagnostics.Stopwatch.StartNew();
            bool fini = false;
            while (!fini && chrono.Elapsed.TotalSeconds < limite) {
                System.Threading.Thread.Sleep(100);
                fini = true;
                foreach (IntPtr p in headers) {
                    var hdr = (Header)Marshal.PtrToStructure(p, typeof(Header));
                    if ((hdr.flags & 1) == 0) fini = false;
                }
            }
            if (!fini) Console.WriteLine("Attention : une sortie n'a pas fini de jouer (coupure ?)");
        }
        finally {
            for (int i = 0; i < sorties.Count; i++) {
                waveOutReset(sorties[i]);
                if (i < headers.Count) waveOutUnprepareHeader(sorties[i], headers[i], taille);
                waveOutClose(sorties[i]);
            }
            foreach (IntPtr p in headers) Marshal.FreeHGlobal(p);
            foreach (IntPtr p in datas) Marshal.FreeHGlobal(p);
        }
    }

    // Ajoute un silence au debut du son.
    public static short[] Retarder(short[] son, int ms)
    {
        int decalage = ms * Rate / 1000 * 2;
        var r = new short[son.Length + decalage];
        Array.Copy(son, 0, r, decalage, son.Length);
        return r;
    }

    // Un bip court toutes les demi-secondes : un decalage entre enceintes s'entend tout de suite.
    public static short[] Bips(double secondes, double volume)
    {
        int n = (int)(secondes * Rate);
        var son = new short[n * 2];
        double[] notes = { 523.25, 659.25, 783.99, 659.25 };
        for (int i = 0; i < n; i++) {
            int battement = i / (Rate / 2);
            double t = (i % (Rate / 2)) / (double)Rate;
            if (t >= 0.12) continue;
            double enveloppe = Math.Min(1, Math.Min(t / 0.005, (0.12 - t) / 0.02));
            short v = (short)(Math.Sin(2 * Math.PI * notes[battement % 4] * t) * enveloppe * volume * 32767);
            son[2 * i] = v;
            son[2 * i + 1] = v;
        }
        return son;
    }

    // ---- Mesure du decalage ----
    const int Repetitions = 5;
    const double Debut = 1.0, Ecart = 1.2;

    // Balayage de 1000 a 5000 Hz, facile a reconnaitre dans un enregistrement.
    static double[] Signal()
    {
        int n = Rate * 8 / 100;
        var s = new double[n];
        double duree = n / (double)Rate;
        for (int i = 0; i < n; i++) {
            double t = i / (double)Rate;
            double fenetre = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (n - 1));
            s[i] = Math.Sin(2 * Math.PI * (1000 * t + 4000 * t * t / (2 * duree))) * fenetre;
        }
        return s;
    }

    static double Instant(int sortie, int repetition, int nb)
    {
        return Debut + (repetition * nb + sortie) * Ecart;
    }

    // Une piste par sortie : chacune emet son signal a son tour.
    public static short[][] Pistes(int nb, double volume)
    {
        var signal = Signal();
        int frames = (int)((Debut + Repetitions * nb * Ecart + 0.5) * Rate);
        var hasard = new Random(1);
        var pistes = new short[nb][];
        for (int s = 0; s < nb; s++) {
            var piste = new short[frames * 2];
            // Souffle inaudible : evite que l'enceinte se mette en veille entre deux signaux.
            for (int i = 0; i < piste.Length; i++) piste[i] = (short)(volume > 0 ? hasard.Next(-8, 9) : 0);
            for (int r = 0; r < Repetitions; r++) {
                int depart = (int)(Instant(s, r, nb) * Rate);
                for (int i = 0; i < signal.Length; i++) {
                    short v = (short)(signal[i] * volume * 32767);
                    piste[2 * (depart + i)] = v;
                    piste[2 * (depart + i) + 1] = v;
                }
            }
            pistes[s] = piste;
        }
        return pistes;
    }

    // Enregistre le micro (mono, en memoire) pendant que les pistes sont jouees.
    public static short[] Enregistrer(int micro, int[] ids, short[][] pistes)
    {
        var f = new Format { tag = 1, channels = 1, rate = Rate, bytesPerSec = Rate * 2, blockAlign = 2, bits = 16 };
        int taille = Marshal.SizeOf(typeof(Header));
        int echantillons = pistes[0].Length / 2 + Rate * 2;
        IntPtr data = Marshal.AllocHGlobal(echantillons * 2);
        IntPtr p = Marshal.AllocHGlobal(taille);
        IntPtr h = IntPtr.Zero;
        try {
            Verifier(waveInOpen(out h, (uint)micro, ref f, IntPtr.Zero, IntPtr.Zero, 0), "Ouverture du micro");
            Marshal.StructureToPtr(new Header { data = data, length = (uint)(echantillons * 2) }, p, false);
            Verifier(waveInPrepareHeader(h, p, taille), "Preparation du micro");
            Verifier(waveInAddBuffer(h, p, taille), "Preparation du micro");
            Verifier(waveInStart(h), "Enregistrement");
            Jouer(ids, pistes);
            System.Threading.Thread.Sleep(500);
            waveInReset(h);
            var hdr = (Header)Marshal.PtrToStructure(p, typeof(Header));
            var son = new short[hdr.recorded / 2];
            Marshal.Copy(data, son, 0, son.Length);
            return son;
        }
        finally {
            if (h != IntPtr.Zero) {
                waveInReset(h);
                waveInUnprepareHeader(h, p, taille);
                waveInClose(h);
            }
            Marshal.FreeHGlobal(p);
            Marshal.FreeHGlobal(data);
        }
    }

    // Retrouve chaque signal dans l'enregistrement et renvoie le delai de chaque sortie en ms
    // (-1 si la sortie n'a pas ete entendue assez nettement).
    public static double[] Analyser(short[] enregistrement, int nb)
    {
        var signal = Signal();
        var resultats = new double[nb];
        for (int s = 0; s < nb; s++) {
            var delais = new List<double>();
            for (int r = 0; r < Repetitions; r++) {
                int debut = (int)(Instant(s, r, nb) * Rate);
                int fin = Math.Min(debut + (int)(1.15 * Rate), enregistrement.Length - signal.Length);
                double pic = 0, somme = 0;
                int position = -1;
                for (int lag = debut; lag < fin; lag++) {
                    double c = 0;
                    for (int i = 0; i < signal.Length; i++) c += signal[i] * enregistrement[lag + i];
                    c = Math.Abs(c);
                    somme += c;
                    if (c > pic) { pic = c; position = lag; }
                }
                if (position >= 0 && pic > 10 * somme / (fin - debut))
                    delais.Add((position - debut) * 1000.0 / Rate);
            }
            delais.Sort();
            resultats[s] = -1;
            if (delais.Count >= 3) {
                double mediane = delais[delais.Count / 2];
                int proches = delais.FindAll(d => Math.Abs(d - mediane) <= 15).Count;
                if (proches >= 3) resultats[s] = mediane;
            }
        }
        return resultats;
    }
}
'@

$noms = [Enceintes]::Liste()
"Sorties audio actives :"
for ($i = 0; $i -lt $noms.Count; $i++) { "  [$i] $($noms[$i])" }

if (-not $Sorties) { return }

$ids = @()
foreach ($motif in $Sorties) {
    $trouve = @(0..($noms.Count - 1) | Where-Object { $noms[$_] -like "*$motif*" })
    if ($trouve.Count -ne 1) { throw "'$motif' correspond a $($trouve.Count) sortie(s), il en faut exactement une." }
    $ids += $trouve[0]
}

if ($Mesurer) {
    $micros = [Enceintes]::Micros()
    $choix = @(0..($micros.Count - 1) | Where-Object { $micros[$_] -like "*$Micro*" })
    if ($choix.Count -ne 1) { throw "Micro '$Micro' introuvable. Micros : $($micros -join ' / ')" }
    "Mesure avec le micro : $($micros[$choix[0]]) (ne fais pas de bruit)"
    $pistes = [Enceintes]::Pistes($ids.Count, $Volume)
    $enregistrement = [Enceintes]::Enregistrer($choix[0], [int[]]$ids, $pistes)
    $delais = [Enceintes]::Analyser($enregistrement, $ids.Count)
    for ($k = 0; $k -lt $ids.Count; $k++) {
        if ($delais[$k] -lt 0) { throw "$($noms[$ids[$k]]) : pas entendue nettement. Monte le volume ou rapproche l'enceinte du PC." }
    }
    $max = ($delais | Measure-Object -Maximum).Maximum
    $Retards = @($delais | ForEach-Object { [int][Math]::Round($max - $_) })
    for ($k = 0; $k -lt $ids.Count; $k++) { "  $($noms[$ids[$k]]) : retard a ajouter $($Retards[$k]) ms" }
}

if (-not $Retards) {
    $Retards = @($ids | ForEach-Object { 0 })
    foreach ($id in $ids) {
        "Enceinte seule : $($noms[$id])"
        [Enceintes]::Jouer([int[]]@($id), [int16[][]]@(,[Enceintes]::Bips(3, $Volume)))
        Start-Sleep -Milliseconds 700
    }
}
if ($Retards.Count -ne $ids.Count) { throw "Il faut un retard par sortie." }

"Toutes ensemble pendant $Secondes secondes (retards : $($Retards -join ', ') ms)..."
$bips = [Enceintes]::Bips($Secondes, $Volume)
$sons = New-Object 'int16[][]' $ids.Count
for ($k = 0; $k -lt $ids.Count; $k++) { $sons[$k] = [Enceintes]::Retarder($bips, $Retards[$k]) }
[Enceintes]::Jouer([int[]]$ids, $sons)
"Termine."
