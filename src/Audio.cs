// Moteur audio : capture le son d'une sortie Windows et le redistribue sur plusieurs enceintes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace MultiEnceintes
{
    // ---------------- Interfaces Windows (WASAPI) ----------------
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flux, int etats, out IMMDeviceCollection liste);
        void GetDefaultAudioEndpoint(int flux, int role, out IMMDevice appareil);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice appareil);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        void GetCount(out int nombre);
        void Item(int index, out IMMDevice appareil);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, int contexte, IntPtr parametres, [MarshalAs(UnmanagedType.IUnknown)] out object objet);
        void OpenPropertyStore(int acces, out IPropertyStore magasin);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetState(out int etat);
    }

    [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceTopology
    {
        void GetConnectorCount(out int nombre);
        void GetConnector(int index, out IConnector connecteur);
    }

    [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IConnector
    {
        void GetType(out int type);
        void GetDataFlow(out int flux);
        void ConnectTo(IConnector autre);
        void Disconnect();
        void IsConnected(out int oui);
        void GetConnectedTo(out IConnector autre);
        void GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct KsPropriete { public Guid Jeu; public int Id, Drapeaux; }

    [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IKsControl
    {
        [PreserveSig] int KsProperty(ref KsPropriete propriete, int taille, IntPtr donnees, int tailleDonnees, out int rendu);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PropertyKey { public Guid Format; public int Id; }

    [StructLayout(LayoutKind.Sequential)]
    struct PropVariant { public ushort Type, R1, R2, R3; public IntPtr Valeur, Valeur2; }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        void GetCount(out int nombre);
        void GetAt(int index, out PropertyKey cle);
        void GetValue(ref PropertyKey cle, out PropVariant valeur);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        void Initialize(int mode, uint drapeaux, long duree, long periode, IntPtr format, IntPtr session);
        void GetBufferSize(out int trames);
        void GetStreamLatency(out long latence);
        void GetCurrentPadding(out int trames);
        void IsFormatSupported(int mode, IntPtr format, IntPtr proche);
        void GetMixFormat(out IntPtr format);
        void GetDevicePeriod(out long defaut, out long minimum);
        void Start();
        void Stop();
        void Reset();
        void SetEventHandle(IntPtr evenement);
        void GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioRenderClient
    {
        void GetBuffer(int trames, out IntPtr donnees);
        void ReleaseBuffer(int trames, int drapeaux);
    }

    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        void GetBuffer(out IntPtr donnees, out int trames, out int drapeaux, out long position, out long instant);
        void ReleaseBuffer(int trames);
        void GetNextPacketSize(out int trames);
    }

    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        // Les dix premieres methodes ne servent pas ici : elles gardent juste l'ordre.
        void M1(); void M2(); void M3(); void M4(); void M5();
        void M6(); void M7(); void M8(); void M9(); void M10();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }

    public class Appareil
    {
        public string Id, Nom;
        public bool Presente, Bluetooth;
        public override string ToString() { return Nom; }
    }

    public static class Windows
    {
        public const int Rate = 48000;
        const uint Boucle = 0x00020000, Conversion = 0x80000000, Qualite = 0x08000000;

        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant v);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);

        static IMMDeviceEnumerator Enumerateur() { return (IMMDeviceEnumerator)new MMDeviceEnumeratorCom(); }

        // Identifiant du pilote Bluetooth derriere une sortie (null si ce n'est pas du Bluetooth).
        static string PiloteBluetooth(IMMDevice appareil)
        {
            try
            {
                var iid = typeof(IDeviceTopology).GUID;
                object objet;
                appareil.Activate(ref iid, 23, IntPtr.Zero, out objet);
                IConnector connecteur;
                ((IDeviceTopology)objet).GetConnector(0, out connecteur);
                string id;
                connecteur.GetDeviceIdConnectedTo(out id);
                return id != null && id.ToLowerInvariant().Contains("bth") ? id : null;
            }
            catch (Exception) { return null; }
        }

        // Demande a Windows de reconnecter une enceinte Bluetooth deja appairee.
        public static bool Reconnecter(string id)
        {
            try
            {
                IMMDevice appareil;
                Enumerateur().GetDevice(id, out appareil);
                var pilote = PiloteBluetooth(appareil);
                if (pilote == null) return false;
                IMMDevice filtre;
                Enumerateur().GetDevice(pilote, out filtre);
                var iid = typeof(IKsControl).GUID;
                object objet;
                filtre.Activate(ref iid, 23, IntPtr.Zero, out objet);
                // 0 = KSPROPERTY_ONESHOT_RECONNECT, 1 (drapeau) = lecture.
                var demande = new KsPropriete { Jeu = new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"), Id = 0, Drapeaux = 1 };
                int rendu;
                return ((IKsControl)objet).KsProperty(ref demande, Marshal.SizeOf(demande), IntPtr.Zero, 0, out rendu) >= 0;
            }
            catch (Exception) { return false; }
        }

        public static List<Appareil> Sorties() { return Sorties(false); }

        public static List<Appareil> Sorties(bool avecDebranchees)
        {
            var resultat = new List<Appareil>();
            IMMDeviceCollection liste;
            Enumerateur().EnumAudioEndpoints(0, avecDebranchees ? 1 | 8 : 1, out liste);
            int nombre;
            liste.GetCount(out nombre);
            for (int i = 0; i < nombre; i++)
            {
                IMMDevice appareil;
                liste.Item(i, out appareil);
                string id;
                appareil.GetId(out id);
                IPropertyStore magasin;
                appareil.OpenPropertyStore(0, out magasin);
                var cle = new PropertyKey { Format = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 };
                PropVariant v;
                magasin.GetValue(ref cle, out v);
                int etat;
                appareil.GetState(out etat);
                resultat.Add(new Appareil
                {
                    Id = id, Nom = Marshal.PtrToStringUni(v.Valeur),
                    Presente = etat == 1, Bluetooth = PiloteBluetooth(appareil) != null
                });
                PropVariantClear(ref v);
            }
            return resultat;
        }

        public static string SortieParDefaut()
        {
            try
            {
                IMMDevice appareil;
                Enumerateur().GetDefaultAudioEndpoint(0, 1, out appareil);
                string id;
                appareil.GetId(out id);
                return id;
            }
            catch { return null; }
        }

        // Change la sortie son par defaut de Windows (interface utilisee par le panneau Son).
        public static void ChoisirSortie(string id)
        {
            var type = Type.GetTypeFromCLSID(new Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9"));
            var politique = (IPolicyConfig)Activator.CreateInstance(type);
            politique.SetDefaultEndpoint(id, 0);
            politique.SetDefaultEndpoint(id, 1);
        }

        // Ouvre un flux stereo 48 kHz en virgule flottante ; Windows convertit si besoin.
        internal static IAudioClient Ouvrir(string id, bool capture, long duree)
        {
            IMMDevice appareil;
            Enumerateur().GetDevice(id, out appareil);
            var iid = typeof(IAudioClient).GUID;
            object objet;
            appareil.Activate(ref iid, 23, IntPtr.Zero, out objet);
            var client = (IAudioClient)objet;
            IntPtr format = Marshal.AllocHGlobal(18);
            try
            {
                Marshal.WriteInt16(format, 0, 3);
                Marshal.WriteInt16(format, 2, 2);
                Marshal.WriteInt32(format, 4, Rate);
                Marshal.WriteInt32(format, 8, Rate * 8);
                Marshal.WriteInt16(format, 12, 8);
                Marshal.WriteInt16(format, 14, 32);
                Marshal.WriteInt16(format, 16, 0);
                client.Initialize(0, Conversion | Qualite | (capture ? Boucle : 0), duree, 0, format, IntPtr.Zero);
            }
            finally { Marshal.FreeHGlobal(format); }
            return client;
        }
    }

    // ---------------- Reglages d'une enceinte ----------------
    public class Enceinte
    {
        public string Id, Nom;
        public bool Active, Stereo, Presente, Bluetooth;
        public float X, Y;            // position par rapport a l'auditeur, de -1 a 1 (Y > 0 : devant)
        public int Volume = 80, Basses, Aigus, Retard;
    }

    public class Ambiance
    {
        public int Volume = 100;      // volume general
        public int Arriere = 40;      // force de l'effet arriere
        public int Basses, Aigus;     // ajoutes a ceux de chaque enceinte
    }

    // Filtre en plateau (basses ou aigus).
    class Filtre
    {
        double b0 = 1, b1, b2, a1, a2;
        double x1, x2, y1, y2;
        int gain;

        public void Regler(bool graves, int db)
        {
            if (db == gain) return;
            gain = db;
            double A = Math.Pow(10, db / 40.0);
            double w = 2 * Math.PI * (graves ? 200 : 4000) / Windows.Rate;
            double cos = Math.Cos(w), alpha = Math.Sin(w) / Math.Sqrt(2), r = 2 * Math.Sqrt(A) * alpha;
            double s = graves ? 1 : -1;
            double a0 = (A + 1) + s * (A - 1) * cos + r;
            b0 = A * ((A + 1) - s * (A - 1) * cos + r) / a0;
            b1 = s * 2 * A * ((A - 1) - s * (A + 1) * cos) / a0;
            b2 = A * ((A + 1) - s * (A - 1) * cos - r) / a0;
            a1 = s * -2 * ((A - 1) + s * (A + 1) * cos) / a0;
            a2 = ((A + 1) + s * (A - 1) * cos - r) / a0;
        }

        public float Traiter(float x)
        {
            double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            return (float)y;
        }
    }

    // ---------------- Une enceinte en cours de lecture ----------------
    class Lecteur
    {
        const int Capacite = Windows.Rate * 4;
        const int AvanceMs = 100;

        public readonly Enceinte Enceinte;
        public volatile string Erreur;
        public int Coupures;
        public int RetardImpose = -1;

        readonly float[] anneau = new float[Capacite * 2];
        readonly object verrou = new object();
        long ecrit;
        double lu, moyenne;
        int cible = -1;
        bool attente = true;
        volatile bool arret;
        Thread fil;
        readonly Filtre gravesG = new Filtre(), gravesD = new Filtre(), aigusG = new Filtre(), aigusD = new Filtre();
        float[] bloc = new float[0];

        public Lecteur(Enceinte e) { Enceinte = e; }

        public void Demarrer()
        {
            fil = new Thread(Boucle) { IsBackground = true, Priority = ThreadPriority.Highest };
            fil.Start();
        }

        public void Arreter()
        {
            arret = true;
            if (fil != null) fil.Join(2000);
        }

        // Place le son dans le plan de la chambre puis applique les reglages de l'enceinte.
        public void Recevoir(float[] source, int trames, Ambiance ambiance)
        {
            if (bloc.Length < trames * 2) bloc = new float[trames * 2];
            var e = Enceinte;
            double distance = Math.Sqrt(e.X * e.X + e.Y * e.Y);
            float pan = 0, arriere = 0;
            if (distance > 0.08)
            {
                pan = (float)Math.Max(-1, Math.Min(1, 1.3 * e.X / distance));
                arriere = (float)(Math.Max(0, -e.Y / distance) * ambiance.Arriere / 100.0);
            }
            float gain = e.Volume / 100f * ambiance.Volume / 100f;
            int basses = Math.Max(-12, Math.Min(12, e.Basses + ambiance.Basses));
            int aigus = Math.Max(-12, Math.Min(12, e.Aigus + ambiance.Aigus));
            gravesG.Regler(true, basses); gravesD.Regler(true, basses);
            aigusG.Regler(false, aigus); aigusD.Regler(false, aigus);
            for (int i = 0; i < trames; i++)
            {
                float g = source[2 * i], d = source[2 * i + 1];
                float sg = g, sd = d;
                if (!e.Stereo)
                {
                    float devant = g * (1 - pan) / 2 + d * (1 + pan) / 2;
                    sg = sd = devant * (1 - 0.7f * arriere) + (g - d) * 0.7f * arriere;
                }
                sg = aigusG.Traiter(gravesG.Traiter(sg)) * gain;
                sd = aigusD.Traiter(gravesD.Traiter(sd)) * gain;
                bloc[2 * i] = Math.Max(-1f, Math.Min(1f, sg));
                bloc[2 * i + 1] = Math.Max(-1f, Math.Min(1f, sd));
            }
            Ecrire(bloc, trames);
        }

        public void Ecrire(float[] son, int trames)
        {
            lock (verrou)
            {
                for (int i = 0; i < trames; i++)
                {
                    int p = (int)((ecrit + i) % Capacite) * 2;
                    anneau[p] = son[2 * i];
                    anneau[p + 1] = son[2 * i + 1];
                }
                ecrit += trames;
            }
        }

        // Lit l'anneau avec le retard voulu. La vitesse est ajustee de moins de 0,5 %
        // pour que les horloges des differentes enceintes ne derivent pas.
        void Lire(float[] dest, int trames)
        {
            Array.Clear(dest, 0, trames * 2);
            lock (verrou)
            {
                int retard = RetardImpose >= 0 ? RetardImpose : Enceinte.Retard;
                int voulu = (AvanceMs + retard) * Windows.Rate / 1000;
                if (voulu != cible) { cible = voulu; attente = true; }
                if (attente)
                {
                    if (ecrit - lu < voulu || ecrit < voulu) return;
                    lu = ecrit - voulu;
                    moyenne = voulu;
                    attente = false;
                }
                if (ecrit - lu > voulu + Windows.Rate / 5) lu = ecrit - voulu;
                moyenne += (ecrit - lu - moyenne) * 0.01;
                double vitesse = 1 + Math.Max(-0.004, Math.Min(0.004, (moyenne - voulu) / Windows.Rate * 0.05));
                for (int i = 0; i < trames; i++)
                {
                    long a = (long)lu;
                    if (a + 1 >= ecrit) { attente = true; lu = ecrit; Coupures++; return; }
                    float f = (float)(lu - a);
                    int p = (int)(a % Capacite) * 2, q = (int)((a + 1) % Capacite) * 2;
                    dest[2 * i] = anneau[p] + (anneau[q] - anneau[p]) * f;
                    dest[2 * i + 1] = anneau[p + 1] + (anneau[q + 1] - anneau[p + 1]) * f;
                    lu += vitesse;
                }
            }
        }

        void Boucle()
        {
            IAudioClient client = null;
            try
            {
                client = Windows.Ouvrir(Enceinte.Id, false, 2000000);
                int taille;
                client.GetBufferSize(out taille);
                var iid = typeof(IAudioRenderClient).GUID;
                object service;
                client.GetService(ref iid, out service);
                var rendu = (IAudioRenderClient)service;
                int reserve = Math.Min(taille, Windows.Rate * 60 / 1000);
                var tampon = new float[taille * 2];
                client.Start();
                while (!arret)
                {
                    int occupe;
                    client.GetCurrentPadding(out occupe);
                    int n = reserve - occupe;
                    if (n > 0)
                    {
                        IntPtr donnees;
                        rendu.GetBuffer(n, out donnees);
                        Lire(tampon, n);
                        Marshal.Copy(tampon, 0, donnees, n * 2);
                        rendu.ReleaseBuffer(n, 0);
                    }
                    Thread.Sleep(5);
                }
                client.Stop();
            }
            catch (Exception ex) { Erreur = ex.Message; }
        }
    }

    // ---------------- Diffusion du son du PC ----------------
    public class Moteur
    {
        readonly List<Lecteur> lecteurs = new List<Lecteur>();
        Thread fil;
        volatile bool arret;
        public volatile string Erreur;
        public float Niveau;          // niveau maximal recu depuis la derniere lecture
        public Action<float[], int> Ecoute;   // sert aux verifications

        public bool EnMarche { get { return fil != null; } }

        public void Demarrer(string source, IEnumerable<Enceinte> enceintes, Ambiance ambiance)
        {
            Arreter();
            arret = false;
            Erreur = null;
            foreach (var e in enceintes) lecteurs.Add(new Lecteur(e));
            foreach (var l in lecteurs) l.Demarrer();
            fil = new Thread(() => Capturer(source, ambiance)) { IsBackground = true, Priority = ThreadPriority.Highest };
            fil.Start();
        }

        public void Arreter()
        {
            arret = true;
            if (fil != null) { fil.Join(2000); fil = null; }
            foreach (var l in lecteurs) l.Arreter();
            lecteurs.Clear();
        }

        public List<string> Problemes()
        {
            var p = new List<string>();
            if (Erreur != null) p.Add("Capture : " + Erreur);
            foreach (var l in lecteurs) if (l.Erreur != null) p.Add(l.Enceinte.Nom + " : " + l.Erreur);
            return p;
        }

        public string Bilan()
        {
            var s = "";
            foreach (var l in lecteurs) s += l.Enceinte.Nom + " : coupures=" + l.Coupures + ", erreur=" + (l.Erreur ?? "aucune") + "\r\n";
            return s;
        }

        void Capturer(string source, Ambiance ambiance)
        {
            try
            {
                var client = Windows.Ouvrir(source, true, 2000000);
                var iid = typeof(IAudioCaptureClient).GUID;
                object service;
                client.GetService(ref iid, out service);
                var capture = (IAudioCaptureClient)service;
                var bloc = new float[Windows.Rate * 2];
                client.Start();
                while (!arret)
                {
                    int suivant;
                    capture.GetNextPacketSize(out suivant);
                    while (suivant > 0)
                    {
                        IntPtr donnees;
                        int trames, drapeaux;
                        long position, instant;
                        capture.GetBuffer(out donnees, out trames, out drapeaux, out position, out instant);
                        if (bloc.Length < trames * 2) bloc = new float[trames * 2];
                        if ((drapeaux & 2) != 0) Array.Clear(bloc, 0, trames * 2);
                        else Marshal.Copy(donnees, bloc, 0, trames * 2);
                        capture.ReleaseBuffer(trames);
                        for (int i = 0; i < trames * 2; i++) if (Math.Abs(bloc[i]) > Niveau) Niveau = Math.Abs(bloc[i]);
                        if (Ecoute != null) Ecoute(bloc, trames);
                        foreach (var l in lecteurs) l.Recevoir(bloc, trames, ambiance);
                        capture.GetNextPacketSize(out suivant);
                    }
                    Thread.Sleep(5);
                }
                client.Stop();
            }
            catch (Exception ex) { Erreur = ex.Message; }
        }
    }

    // ---------------- Sons de test et mesure du decalage ----------------
    public static class Essais
    {
        const int Rate = Windows.Rate;
        const int Repetitions = 5;
        const double Debut = 1.0, Ecart = 1.2;

        // Envoie a chaque enceinte sa propre piste (stereo 16 bits), au rythme reel.
        public static void Diffuser(IList<Enceinte> enceintes, short[][] pistes, bool sansRetard)
        {
            var lecteurs = new List<Lecteur>();
            foreach (var e in enceintes) lecteurs.Add(new Lecteur(e) { RetardImpose = sansRetard ? 0 : -1 });
            try
            {
                foreach (var l in lecteurs) l.Demarrer();
                Thread.Sleep(300);
                int total = pistes[0].Length / 2, envoye = 0;
                var bloc = new float[Rate * 2];
                var chrono = Stopwatch.StartNew();
                // Une seconde de silence en plus pour vider les tampons.
                while (chrono.Elapsed.TotalSeconds * Rate < total + Rate * 3 / 2)
                {
                    int n = Math.Min((int)(chrono.Elapsed.TotalSeconds * Rate) - envoye, Rate);
                    if (n > 0)
                    {
                        for (int k = 0; k < lecteurs.Count; k++)
                        {
                            for (int i = 0; i < n * 2; i++)
                            {
                                int p = envoye * 2 + i;
                                bloc[i] = p < pistes[k].Length ? pistes[k][p] / 32768f : 0;
                            }
                            lecteurs[k].Ecrire(bloc, n);
                        }
                        envoye += n;
                    }
                    Thread.Sleep(5);
                }
            }
            finally { foreach (var l in lecteurs) l.Arreter(); }
            foreach (var l in lecteurs)
                if (l.Erreur != null) throw new Exception(l.Enceinte.Nom + " : " + l.Erreur);
        }

        public static short[] Bips(double secondes, double volume)
        {
            int n = (int)(secondes * Rate);
            var son = new short[n * 2];
            double[] notes = { 523.25, 659.25, 783.99, 659.25 };
            for (int i = 0; i < n; i++)
            {
                double t = (i % (Rate / 2)) / (double)Rate;
                if (t >= 0.12) continue;
                double enveloppe = Math.Min(1, Math.Min(t / 0.005, (0.12 - t) / 0.02));
                short v = (short)(Math.Sin(2 * Math.PI * notes[i / (Rate / 2) % 4] * t) * enveloppe * volume * 32767);
                son[2 * i] = son[2 * i + 1] = v;
            }
            return son;
        }

        // Balayage de 1000 a 5000 Hz, facile a reconnaitre dans un enregistrement.
        static double[] Signal()
        {
            int n = Rate * 8 / 100;
            var s = new double[n];
            double duree = n / (double)Rate;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)Rate;
                double fenetre = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (n - 1));
                s[i] = Math.Sin(2 * Math.PI * (1000 * t + 4000 * t * t / (2 * duree))) * fenetre;
            }
            return s;
        }

        static double Instant(int sortie, int repetition, int nombre)
        {
            return Debut + (repetition * nombre + sortie) * Ecart;
        }

        public static short[][] Pistes(int nombre, double volume)
        {
            var signal = Signal();
            int trames = (int)((Debut + Repetitions * nombre * Ecart + 0.5) * Rate);
            var hasard = new Random(1);
            var pistes = new short[nombre][];
            for (int s = 0; s < nombre; s++)
            {
                var piste = new short[trames * 2];
                // Souffle inaudible : evite que l'enceinte se mette en veille entre deux signaux.
                for (int i = 0; i < piste.Length; i++) piste[i] = (short)hasard.Next(-8, 9);
                for (int r = 0; r < Repetitions; r++)
                {
                    int depart = (int)(Instant(s, r, nombre) * Rate);
                    for (int i = 0; i < signal.Length; i++)
                        piste[2 * (depart + i)] = piste[2 * (depart + i) + 1] = (short)(signal[i] * volume * 32767);
                }
                pistes[s] = piste;
            }
            return pistes;
        }

        // Delai de chaque enceinte en ms dans l'enregistrement (-1 : pas entendue nettement).
        public static double[] Analyser(short[] enregistrement, int nombre)
        {
            var signal = Signal();
            var resultats = new double[nombre];
            for (int s = 0; s < nombre; s++)
            {
                var delais = new List<double>();
                for (int r = 0; r < Repetitions; r++)
                {
                    int debut = (int)(Instant(s, r, nombre) * Rate);
                    int fin = Math.Min(debut + (int)(1.19 * Rate), enregistrement.Length - signal.Length);
                    double pic = 0, somme = 0;
                    int position = -1;
                    for (int lag = debut; lag < fin; lag++)
                    {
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
                if (delais.Count >= 3)
                {
                    double mediane = delais[delais.Count / 2];
                    if (delais.FindAll(d => Math.Abs(d - mediane) <= 25).Count >= 3) resultats[s] = mediane;
                }
            }
            return resultats;
        }

        // Mesure avec le micro et renvoie le retard a ajouter a chaque enceinte.
        public static int[] Mesurer(IList<Enceinte> enceintes, int micro)
        {
            var pistes = Pistes(enceintes.Count, 0.35);
            double[] delais;
            using (var enregistreur = new Micro(micro, pistes[0].Length / 2 + Rate * 4))
            {
                Diffuser(enceintes, pistes, true);
                delais = Analyser(enregistreur.Terminer(), enceintes.Count);
            }
            double max = 0;
            for (int i = 0; i < delais.Length; i++)
            {
                if (delais[i] < 0)
                    throw new Exception(enceintes[i].Nom + " : pas entendue nettement. Monte son volume ou rapproche-la du PC, puis recommence.");
                max = Math.Max(max, delais[i]);
            }
            var retards = new int[delais.Length];
            for (int i = 0; i < delais.Length; i++) retards[i] = (int)Math.Round(max - delais[i]);
            return retards;
        }
    }

    // ---------------- Micro (le son reste en memoire) ----------------
    public class Micro : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Format { public ushort tag, channels; public uint rate, bytesPerSec; public ushort blockAlign, bits, extra; }

        [StructLayout(LayoutKind.Sequential)]
        struct Header { public IntPtr data; public uint length, recorded; public IntPtr user; public uint flags, loops; public IntPtr next, reserved; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Caps
        {
            public ushort mid, pid;
            public uint version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name;
            public uint formats;
            public ushort channels, reserved;
        }

        [DllImport("winmm.dll")] static extern uint waveInGetNumDevs();
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int waveInGetDevCapsW(IntPtr id, out Caps caps, int size);
        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, uint id, ref Format f, IntPtr cb, IntPtr inst, uint flags);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);

        IntPtr h, data, header;
        readonly int taille = Marshal.SizeOf(typeof(Header));

        public static string[] Liste()
        {
            var noms = new List<string>();
            for (int i = 0; i < waveInGetNumDevs(); i++)
            {
                Caps c;
                waveInGetDevCapsW((IntPtr)i, out c, Marshal.SizeOf(typeof(Caps)));
                noms.Add(c.name);
            }
            return noms.ToArray();
        }

        public Micro(int index, int echantillons)
        {
            var f = new Format { tag = 1, channels = 1, rate = Windows.Rate, bytesPerSec = Windows.Rate * 2, blockAlign = 2, bits = 16 };
            data = Marshal.AllocHGlobal(echantillons * 2);
            header = Marshal.AllocHGlobal(taille);
            Marshal.StructureToPtr(new Header { data = data, length = (uint)(echantillons * 2) }, header, false);
            if (waveInOpen(out h, (uint)index, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0
                || waveInPrepareHeader(h, header, taille) != 0
                || waveInAddBuffer(h, header, taille) != 0
                || waveInStart(h) != 0)
            {
                Dispose();
                throw new Exception("Impossible d'utiliser le micro. Vérifie l'accès au micro dans les réglages de Windows.");
            }
        }

        public short[] Terminer()
        {
            waveInReset(h);
            var hdr = (Header)Marshal.PtrToStructure(header, typeof(Header));
            var son = new short[hdr.recorded / 2];
            Marshal.Copy(data, son, 0, son.Length);
            return son;
        }

        public void Dispose()
        {
            if (h != IntPtr.Zero)
            {
                waveInReset(h);
                waveInUnprepareHeader(h, header, taille);
                waveInClose(h);
                h = IntPtr.Zero;
            }
            if (header != IntPtr.Zero) { Marshal.FreeHGlobal(header); Marshal.FreeHGlobal(data); header = IntPtr.Zero; }
        }
    }
}
