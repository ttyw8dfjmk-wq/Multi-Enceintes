// Fenetre du logiciel : un bouton pour tout lancer, la chambre, les enceintes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MultiEnceintes
{
    class Fenetre : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribut, ref int valeur, int taille);

        // Basses, aigus et effet arriere de chaque ambiance.
        static readonly int[][] Ambiances = { new[] { 0, 0, 40 }, new[] { 4, 1, 100 }, new[] { 2, 2, 20 } };

        readonly Moteur moteur = new Moteur();
        readonly Ambiance ambiance = new Ambiance();
        readonly List<Enceinte> enceintes = new List<Enceinte>();   // affichees
        readonly List<Enceinte> connues = new List<Enceinte>();     // memorisees
        readonly HashSet<string> vues = new HashSet<string>();       // cartes affichees depuis l'ouverture
        readonly string fichier = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "reglages.txt");

        readonly Plan plan = new Plan();
        readonly Bandeau bandeau = new Bandeau();
        readonly Carte volet = new Carte();
        readonly Curseur volume = new Curseur(), basses = new Curseur(), aigus = new Curseur(), retard = new Curseur();
        readonly Curseur general = new Curseur();
        readonly Segments styles = new Segments();
        readonly Interrupteur utiliser = new Interrupteur(), stereo = new Interrupteur();
        readonly Bouton tester = new Bouton(), fermer = new Bouton(), reglages = new Bouton();
        readonly BoutonRond marche = new BoutonRond();
        readonly Statut statut = new Statut();
        readonly Label titreVolet = new Label();
        readonly System.Windows.Forms.Timer animation = new System.Windows.Forms.Timer { Interval = 40 };

        string idSource, nomMicro, sortieAvant, sorties = "", note;
        Enceinte choisie;
        bool occupe, sortiePrise, auto = true;
        int silence, tics, noteTics;

        public Fenetre()
        {
            SuspendLayout();
            Text = "Multi-Enceintes";
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Fond;
            ForeColor = Theme.Texte;
            ClientSize = new Size(980, 716);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (ArgumentException) { }

            Ajouter(this, reglages, 838, 16, 122, 36);
            reglages.Picto = Theme.Reglages;
            reglages.Text = "Réglages";
            Ajouter(this, plan, 20, 68, 940, 408);
            Ajouter(this, bandeau, 20, 488, 940, 72);

            // Volet des reglages d'une enceinte, cache tant qu'on n'en choisit pas une.
            Ajouter(this, volet, 680, 68, 280, 408);
            volet.Visible = false;
            Ajouter(volet, titreVolet, 18, 16, 206, 26);
            titreVolet.Font = new Font("Segoe UI Semibold", 11.5f);
            titreVolet.AutoEllipsis = true;
            titreVolet.UseMnemonic = false;
            Ajouter(volet, fermer, 232, 14, 30, 30);
            fermer.Picto = Theme.Fermer;
            Ajouter(volet, utiliser, 18, 60, 244, 30);
            utiliser.Text = "Utiliser cette enceinte";
            Curseur(volet, volume, "Volume", 0, 100, " %", 18, 108, 244);
            Curseur(volet, basses, "Basses", -12, 12, " dB", 18, 146, 244);
            Curseur(volet, aigus, "Aigus", -12, 12, " dB", 18, 184, 244);
            Curseur(volet, retard, "Décalage", 0, 1000, " ms", 18, 222, 244);
            Ajouter(volet, stereo, 18, 276, 244, 30);
            stereo.Text = "Enceinte stéréo";
            Ajouter(volet, tester, 18, 346, 244, 42);
            tester.Text = "Écouter cette enceinte";

            Curseur(this, general, "Volume", 0, 100, " %", 28, 608, 310);
            general.LargeurTitre = 58;
            Ajouter(this, marche, 437, 566, 106, 106);
            Ajouter(this, styles, 664, 601, 296, 42);
            styles.Choix = new[] { "Normal", "Cinéma", "Musique" };
            Ajouter(this, statut, 140, 668, 700, 46);

            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ResumeLayout(false);
            PerformLayout();

            Charger();
            general.Valeur = ambiance.Volume;
            Actualiser();
            MajBouton();

            bandeau.Bascule += Basculer;
            bandeau.Details += Ouvrir;
            bandeau.Ajouter += ProposerAjout;
            plan.Selection += Ouvrir;
            fermer.Click += delegate { Ouvrir(null); };
            utiliser.Changement += delegate
            {
                if (choisie != null && choisie.Active != utiliser.Coche) Basculer(choisie);
            };
            volume.Changement += Appliquer;
            basses.Changement += Appliquer;
            aigus.Changement += Appliquer;
            retard.Changement += Appliquer;
            stereo.Changement += Appliquer;
            general.Changement += delegate { ambiance.Volume = general.Valeur; };
            styles.Changement += delegate
            {
                var a = Ambiances[styles.Index];
                ambiance.Basses = a[0];
                ambiance.Aigus = a[1];
                ambiance.Arriere = a[2];
                Sauver();
            };
            marche.Click += delegate { Basculement(); };
            KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Space) { e.Handled = true; Basculement(); } };
            tester.Click += delegate { Tester(); };
            reglages.Click += delegate { OuvrirReglages(); };
            animation.Tick += delegate { Battement(); };
            animation.Start();
            FormClosing += delegate { animation.Stop(); Stopper(); Sauver(); };
            MajEtat();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int oui = 1;
            DwmSetWindowAttribute(Handle, 20, ref oui, 4);   // barre de titre sombre
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Lisser(g);
            float k = g.DpiX / 96f;
            var logo = new RectangleF(20 * k, 14 * k, 40 * k, 40 * k);
            using (var degrade = new LinearGradientBrush(logo, Theme.Accent, Theme.Accent2, 45f))
            using (var forme = Theme.Arrondi(logo, 12 * k))
                g.FillPath(degrade, forme);
            Theme.Picto(g, Theme.Enceinte, 15f, Color.White, logo);
            using (var titre = new Font("Segoe UI Semibold", 15f))
                Theme.Ecrire(g, "Multi-Enceintes", titre, Theme.Texte, new RectangleF(70 * k, 19 * k, 320 * k, 30 * k));
        }

        static void Ajouter(Control parent, Control c, int x, int y, int l, int h)
        {
            c.SetBounds(x, y, l, h);
            parent.Controls.Add(c);
        }

        static void Curseur(Control parent, Curseur c, string titre, int min, int max, string unite, int x, int y, int l)
        {
            c.Titre = titre;
            c.Min = min;
            c.Max = max;
            c.Unite = unite;
            Ajouter(parent, c, x, y, l, 30);
        }

        // ---------------- Enceintes ----------------
        void Placer(Enceinte s)
        {
            var places = new[] { new PointF(-0.6f, 0.6f), new PointF(0.6f, 0.6f), new PointF(-0.6f, -0.6f),
                                 new PointF(0.6f, -0.6f), new PointF(0f, 0.8f) };
            var autres = connues.Where(c => c != s && c.Active).ToList();
            Func<PointF, bool> libre = p => !autres.Any(c => Math.Abs(c.X - p.X) < 0.25f && Math.Abs(c.Y - p.Y) < 0.25f);
            if (libre(new PointF(s.X, s.Y)) && (s.X != 0 || s.Y != 0)) return;
            foreach (var p in places)
                if (libre(p)) { s.X = p.X; s.Y = p.Y; return; }
        }

        static bool Virtuelle(Appareil a) { return a.Nom.Contains("Steam Streaming") || a.Nom.Contains("CABLE ") || a.Nom.Contains("Sonar"); }

        void Actualiser()
        {
            var appareils = Windows.Sorties(true);
            var presents = appareils.Where(a => a.Presente).ToList();
            sorties = string.Join("|", presents.Select(a => a.Id).OrderBy(x => x));

            var source = presents.FirstOrDefault(a => a.Id == idSource)
                ?? presents.FirstOrDefault(a => a.Nom.Contains("Steam Streaming Speakers"))
                ?? presents.FirstOrDefault(a => a.Nom.Contains("CABLE Input"));
            idSource = source == null ? null : source.Id;

            enceintes.Clear();
            foreach (var a in appareils)
            {
                if (a.Id == idSource || Virtuelle(a)) continue;
                var s = connues.FirstOrDefault(c => c.Id == a.Id);
                if (s == null)
                {
                    if (!a.Presente) continue;
                    // Une nouvelle enceinte Bluetooth est utilisee d'office.
                    s = new Enceinte { Id = a.Id, Active = a.Bluetooth };
                    connues.Add(s);
                    if (s.Active) Placer(s);
                }
                s.Nom = a.Nom;
                s.Presente = a.Presente;
                s.Bluetooth = a.Bluetooth;
                if (s.Presente || s.Active) enceintes.Add(s);
            }
            // Ordre stable : une carte ne saute pas de place quand on la coupe.
            var tri = enceintes.OrderByDescending(s => s.Bluetooth).ThenBy(s => s.Nom).ToList();
            enceintes.Clear();
            enceintes.AddRange(tri);
            plan.Enceintes = enceintes;
            MajBandeau();
            Ouvrir(choisie != null && enceintes.Contains(choisie) ? choisie : null, false);
        }

        // Les sorties filaires jamais utilisees restent rangees, pour garder l'ecran simple.
        void MajBandeau()
        {
            foreach (var s in enceintes.Where(s => s.Active)) vues.Add(s.Id);
            var montrees = enceintes.Where(s => s.Bluetooth || vues.Contains(s.Id)).ToList();
            bandeau.Elements = montrees;
            bandeau.Cachees = enceintes.Count - montrees.Count;
            bandeau.Invalidate();
        }

        void ProposerAjout()
        {
            var menu = new ContextMenuStrip
            {
                Font = Font, ShowImageMargin = false, BackColor = Theme.Relief, ForeColor = Theme.Texte,
                Renderer = new ToolStripProfessionalRenderer(new CouleursMenu())
            };
            foreach (var s in enceintes.Where(s => !bandeau.Elements.Contains(s)).ToList())
            {
                var choix = s;
                menu.Items.Add(Plan.Court(s), null, delegate { Basculer(choix); });
            }
            menu.Show(Cursor.Position);
        }

        void Ouvrir(Enceinte s) { Ouvrir(s, true); }

        // Affiche le volet d'une enceinte ; un second clic sur la meme le referme.
        void Ouvrir(Enceinte s, bool basculer)
        {
            if (occupe) s = null;
            else if (basculer && s != null && s == choisie) s = null;
            choisie = s;
            plan.Choisie = bandeau.Choisie = s;
            volet.Visible = s != null;
            using (var g = CreateGraphics())
                plan.Width = (int)((s == null ? 940 : 648) * g.DpiX / 96f);
            if (s != null)
            {
                titreVolet.Text = Plan.Court(s);
                utiliser.Coche = s.Active;
                volume.Valeur = s.Volume;
                basses.Valeur = s.Basses;
                aigus.Valeur = s.Aigus;
                retard.Valeur = s.Retard;
                stereo.Coche = s.Stereo;
                tester.Enabled = s.Presente;
            }
            bandeau.Invalidate();
            plan.Invalidate();
        }

        void Basculer(Enceinte s)
        {
            if (occupe) return;
            s.Active = !s.Active;
            if (s.Active) Placer(s);
            if (s == choisie) utiliser.Coche = s.Active;
            if (moteur.EnMarche) Relancer();
            Sauver();
            MajBandeau();
            plan.Invalidate();
            MajEtat();
        }

        void Appliquer()
        {
            var s = choisie;
            if (s == null) return;
            s.Volume = volume.Valeur;
            s.Basses = basses.Valeur;
            s.Aigus = aigus.Valeur;
            s.Retard = retard.Valeur;
            s.Stereo = stereo.Coche;
        }

        List<Enceinte> Actives() { return enceintes.Where(s => s.Active && s.Presente).ToList(); }

        static string Nombre(int n) { return n + (n > 1 ? " enceintes" : " enceinte"); }

        // ---------------- Marche et arret ----------------
        void Basculement()
        {
            if (occupe) return;
            if (moteur.EnMarche) { note = null; Stopper(); MajEtat(); }
            else Demarrer();
        }

        void Rediriger()
        {
            // Le son du PC doit partir dans la sortie que le logiciel ecoute.
            sortiePrise = true;
            var courante = Windows.SortieParDefaut();
            if (courante == idSource) return;
            sortieAvant = courante;
            Windows.ChoisirSortie(idSource);
        }

        // Remet la sortie d'avant, ou les haut-parleurs du PC si c'etait une sortie virtuelle.
        void RendreSortie()
        {
            if (!sortiePrise) return;
            sortiePrise = false;
            if (idSource == null || Windows.SortieParDefaut() != idSource) return;
            var appareils = Windows.Sorties();
            var cible = appareils.FirstOrDefault(a => a.Id == sortieAvant && !Virtuelle(a))
                ?? appareils.FirstOrDefault(a => a.Nom.StartsWith("Haut-parleurs") && !Virtuelle(a))
                ?? appareils.FirstOrDefault(a => !Virtuelle(a));
            if (cible != null) Windows.ChoisirSortie(cible.Id);
        }

        void Relancer()
        {
            var actives = Actives();
            if (actives.Count == 0) { Stopper(); return; }
            Rediriger();
            moteur.Demarrer(idSource, actives, ambiance);
            silence = 0;
            MajBouton();
        }

        void Stopper()
        {
            moteur.Arreter();
            RendreSortie();
            MajBouton();
        }

        void MajBouton()
        {
            marche.EnMarche = moteur.EnMarche;
            marche.Occupe = occupe;
            plan.EnMarche = moteur.EnMarche;
            marche.Invalidate();
            plan.Invalidate();
        }

        void Bloquer(bool oui)
        {
            occupe = oui;
            if (oui) Ouvrir(null, false);
            else plan.Message = null;
            foreach (Control c in new Control[] { bandeau, reglages, styles }) c.Enabled = !oui;
            MajBouton();
        }

        void Etape(string message, string detail)
        {
            plan.Message = message;
            plan.Invalidate();
            statut.Afficher("Un instant...", detail, Theme.Chaud);
        }

        // Execute une action dans la fenetre depuis une tache de fond.
        void DansFenetre(Action action) { Invoke(action); }

        void EnFond(Action travail)
        {
            var fil = new Thread(() =>
            {
                try { travail(); }
                catch (Exception ex)
                {
                    try
                    {
                        DansFenetre(delegate
                        {
                            Bloquer(false);
                            if (!moteur.EnMarche) RendreSortie();
                            Signaler(ex.Message);
                            MajEtat();
                        });
                    }
                    catch (InvalidOperationException) { }   // fenetre fermee entre-temps
                }
            }) { IsBackground = true };
            fil.Start();
        }

        // Tout se met en place : enceintes, sortie du PC, decalage, lecture.
        void Demarrer()
        {
            Actualiser();
            note = null;
            if (idSource == null)
            {
                Signaler("Il manque la sortie virtuelle : installe Steam ou VB-CABLE.");
                MajEtat();
                return;
            }
            var voulues = enceintes.Where(s => s.Active).ToList();
            if (voulues.Count == 0)
            {
                Signaler("Allume une enceinte, puis active-la en cliquant sur sa carte.");
                MajEtat();
                return;
            }
            bool regler = auto;
            int micro = Array.IndexOf(Micro.Liste(), nomMicro);
            Bloquer(true);
            Etape("Connexion des enceintes", regler ? "Étape 1 sur 3" : "Étape 1 sur 2");

            EnFond(delegate
            {
                var absentes = voulues.Where(s => !s.Presente).ToList();
                foreach (var s in absentes) Windows.Reconnecter(s.Id);
                var chrono = Stopwatch.StartNew();
                while (absentes.Count > 0 && chrono.Elapsed.TotalSeconds < 10)
                {
                    Thread.Sleep(500);
                    var la = Windows.Sorties().Select(a => a.Id).ToList();
                    absentes.RemoveAll(s => la.Contains(s.Id));
                }
                Thread.Sleep(1200);   // le temps que Windows finisse de les brancher

                List<Enceinte> actives = null;
                DansFenetre(delegate
                {
                    Actualiser();
                    actives = Actives();
                    if (actives.Count == 0) return;
                    Etape("Préparation du son", regler ? "Étape 2 sur 3" : "Étape 2 sur 2");
                    Rediriger();
                });
                if (actives.Count == 0)
                    throw new Exception("Aucune enceinte connectée. Allume-les, puis réessaie.");
                var manquantes = voulues.Where(s => !s.Presente).Select(s => Plan.Court(s)).ToList();
                Thread.Sleep(600);

                string probleme = null;
                int[] retards = null;
                if (regler && actives.Count > 1)
                {
                    DansFenetre(delegate { Etape("Chut... je synchronise", "Étape 3 sur 3 · le micro écoute"); });
                    if (micro < 0) probleme = "Pas de micro : synchronisation ignorée.";
                    else
                    {
                        try { retards = Essais.Mesurer(actives, micro); }
                        catch (Exception ex) { probleme = "Synchronisation ratée. " + ex.Message; }
                    }
                }

                DansFenetre(delegate
                {
                    if (retards != null)
                        for (int i = 0; i < actives.Count; i++) actives[i].Retard = Math.Min(1000, retards[i]);
                    Bloquer(false);
                    Relancer();
                    Sauver();
                    if (manquantes.Count > 0) probleme = "Introuvable : " + string.Join(", ", manquantes) + ". " + probleme;
                    Signaler(probleme);
                    MajEtat();
                });
            });
        }

        void Recaler()
        {
            var actives = Actives();
            int micro = Array.IndexOf(Micro.Liste(), nomMicro);
            if (actives.Count < 2) { Signaler("Il faut au moins deux enceintes pour les synchroniser."); MajEtat(); return; }
            if (micro < 0) { Signaler("Aucun micro détecté."); MajEtat(); return; }
            bool reprendre = moteur.EnMarche;
            moteur.Arreter();   // la sortie du PC reste en place : la musique ne part pas ailleurs
            Bloquer(true);
            Etape("Chut... je synchronise", "Le micro écoute");
            EnFond(delegate
            {
                string probleme = null;
                int[] retards = null;
                try { retards = Essais.Mesurer(actives, micro); }
                catch (Exception ex) { probleme = ex.Message; }
                DansFenetre(delegate
                {
                    if (retards != null)
                        for (int i = 0; i < actives.Count; i++) actives[i].Retard = Math.Min(1000, retards[i]);
                    Bloquer(false);
                    if (reprendre) Relancer();
                    Sauver();
                    Signaler(probleme ?? "C'est synchronisé.");
                    MajEtat();
                });
            });
        }

        void Tester()
        {
            var s = choisie;
            if (s == null || !s.Presente || occupe) return;
            double niveau = 0.35 * s.Volume / 100.0 * ambiance.Volume / 100.0;
            bool reprendre = moteur.EnMarche;
            moteur.Arreter();
            Bloquer(true);
            statut.Afficher("Écoute bien...", "Bips sur " + Plan.Court(s), Theme.Chaud);
            EnFond(delegate
            {
                Essais.Diffuser(new[] { s }, new[] { Essais.Bips(3, niveau) }, false);
                DansFenetre(delegate
                {
                    Bloquer(false);
                    if (reprendre) Relancer();
                    Ouvrir(s, false);
                    MajEtat();
                });
            });
        }

        // ---------------- Suivi ----------------
        void Signaler(string message)
        {
            note = message;
            noteTics = 250;   // 10 secondes
        }

        void Battement()
        {
            tics++;
            plan.Niveau = Math.Max(moteur.Niveau, plan.Niveau * 0.88f);
            silence = moteur.Niveau > 0.001f ? 0 : silence + 1;
            moteur.Niveau = 0;
            plan.Phase = (plan.Phase + 0.028f) % 1;
            if (moteur.EnMarche) plan.Invalidate();
            if (occupe)
            {
                marche.Phase = (marche.Phase + 0.028f) % 1;
                marche.Invalidate();
                return;
            }
            if (noteTics > 0 && --noteTics == 0) note = null;
            if (tics % 50 == 0) Surveiller();
            if (tics % 10 == 0) MajEtat();
        }

        // Une enceinte apparait ou disparait : on met la liste a jour toute seule.
        void Surveiller()
        {
            var maintenant = string.Join("|", Windows.Sorties().Select(a => a.Id).OrderBy(x => x));
            if (maintenant == sorties) return;
            bool enMarche = moteur.EnMarche;
            Actualiser();
            if (enMarche)
            {
                Relancer();
                Signaler("Les enceintes ont changé. En cas d'écho : Réglages, puis Resynchroniser.");
            }
        }

        void MajEtat()
        {
            var problemes = moteur.EnMarche ? moteur.Problemes() : new List<string>();
            int n = Actives().Count;
            string titre, detail;
            var couleur = Theme.Discret;
            if (!moteur.EnMarche)
            {
                titre = n == 0 ? "Allume une enceinte" : "Appuie pour lancer";
                detail = n == 0 ? "Elle apparaîtra toute seule" : Nombre(n) + (n > 1 ? " prêtes" : " prête");
            }
            else
            {
                titre = "Ça joue sur " + Nombre(n);
                couleur = Theme.Vert;
                if (silence < 75) detail = "Tout va bien";
                else if (Windows.SortieParDefaut() != idSource) { detail = "La sortie Windows a changé : arrête puis relance"; couleur = Theme.Chaud; }
                else detail = "Lance ta musique ou ta vidéo";
            }
            if (note != null) { detail = note; couleur = Theme.Chaud; }
            if (problemes.Count > 0) { detail = string.Join(" / ", problemes); couleur = Theme.Rouge; }
            statut.Afficher(titre, detail, couleur);
        }

        // ---------------- Reglages avances ----------------
        void OuvrirReglages()
        {
            bool recaler = false;
            using (var f = new Form())
            {
                f.SuspendLayout();
                f.Text = "Réglages";
                f.Font = Font;
                f.BackColor = Theme.Carte;
                f.ForeColor = Theme.Texte;
                f.ClientSize = new Size(440, 408);
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.StartPosition = FormStartPosition.CenterParent;
                var synchro = new Interrupteur { Text = "Synchroniser à chaque démarrage (micro)", Coche = auto };
                var maintenant = new Bouton { Text = "Resynchroniser maintenant", Couleur = Theme.Accent };
                var arriere = new Curseur { Titre = "Effet arrière", Unite = " %", LargeurTitre = 90, Valeur = ambiance.Arriere };
                var source = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                                            BackColor = Theme.Relief, ForeColor = Theme.Texte };
                var micro = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                                           BackColor = Theme.Relief, ForeColor = Theme.Texte };
                var bluetooth = new Bouton { Text = "Bluetooth de Windows" };
                var son = new Bouton { Text = "Son de Windows" };
                Ajouter(f, synchro, 18, 18, 404, 32);
                Ajouter(f, maintenant, 18, 60, 404, 40);
                Ajouter(f, arriere, 18, 118, 404, 30);
                Ajouter(f, new Label { Text = "Micro pour synchroniser" }, 18, 166, 400, 20);
                Ajouter(f, micro, 18, 188, 404, 26);
                Ajouter(f, new Label { Text = "Sortie virtuelle écoutée par le logiciel" }, 18, 230, 400, 20);
                Ajouter(f, source, 18, 252, 404, 26);
                Ajouter(f, bluetooth, 18, 344, 196, 40);
                Ajouter(f, son, 226, 344, 196, 40);
                f.AutoScaleDimensions = new SizeF(96f, 96f);
                f.AutoScaleMode = AutoScaleMode.Dpi;
                f.ResumeLayout(false);
                f.HandleCreated += delegate { int oui = 1; DwmSetWindowAttribute(f.Handle, 20, ref oui, 4); };

                arriere.Valeur = ambiance.Arriere;
                arriere.Changement += delegate { ambiance.Arriere = arriere.Valeur; };
                synchro.Changement += delegate { auto = synchro.Coche; };
                maintenant.Click += delegate { recaler = true; f.Close(); };
                foreach (var a in Windows.Sorties()) source.Items.Add(a);
                source.SelectedItem = source.Items.Cast<Appareil>().FirstOrDefault(a => a.Id == idSource);
                foreach (var m in Micro.Liste()) micro.Items.Add(m);
                micro.SelectedItem = nomMicro;
                bluetooth.Click += delegate { Process.Start("ms-settings:bluetooth"); };
                son.Click += delegate { Process.Start("ms-settings:sound"); };
                f.ShowDialog(this);

                if (micro.SelectedItem != null) nomMicro = (string)micro.SelectedItem;
                var choix = source.SelectedItem as Appareil;
                if (choix != null && choix.Id != idSource)
                {
                    Stopper();
                    idSource = choix.Id;
                    Actualiser();
                }
                Sauver();
                MajEtat();
            }
            if (recaler) Recaler();
        }

        // ---------------- Sauvegarde des reglages ----------------
        void Sauver()
        {
            var c = CultureInfo.InvariantCulture;
            var t = new StringBuilder();
            t.AppendLine(string.Join("\t", new[] { "general", ambiance.Volume.ToString(), ambiance.Arriere.ToString(), idSource,
                nomMicro, auto.ToString(), styles.Index.ToString() }));
            foreach (var s in connues)
                t.AppendLine(string.Join("\t", new[] { "enceinte", s.Id, s.Active.ToString(), s.Stereo.ToString(),
                    s.X.ToString(c), s.Y.ToString(c), s.Volume.ToString(), s.Basses.ToString(), s.Aigus.ToString(),
                    s.Retard.ToString(), s.Nom }));
            try { File.WriteAllText(fichier, t.ToString(), Encoding.UTF8); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        void Charger()
        {
            var c = CultureInfo.InvariantCulture;
            if (File.Exists(fichier))
                foreach (var ligne in File.ReadAllLines(fichier, Encoding.UTF8))
                {
                    var p = ligne.Split('\t');
                    try
                    {
                        if (p[0] == "general")
                        {
                            ambiance.Volume = int.Parse(p[1]);
                            ambiance.Arriere = int.Parse(p[2]);
                            idSource = p[3];
                            nomMicro = p[4];
                            if (p.Length > 5) auto = bool.Parse(p[5]);
                            if (p.Length > 6)
                            {
                                styles.Index = Math.Max(0, Math.Min(Ambiances.Length - 1, int.Parse(p[6])));
                                ambiance.Basses = Ambiances[styles.Index][0];
                                ambiance.Aigus = Ambiances[styles.Index][1];
                            }
                        }
                        else if (p[0] == "enceinte")
                            connues.Add(new Enceinte
                            {
                                Id = p[1], Nom = p.Length > 10 ? p[10] : "", Active = bool.Parse(p[2]), Stereo = bool.Parse(p[3]),
                                X = float.Parse(p[4], c), Y = float.Parse(p[5], c), Volume = int.Parse(p[6]),
                                Basses = int.Parse(p[7]), Aigus = int.Parse(p[8]), Retard = int.Parse(p[9])
                            });
                    }
                    catch (FormatException) { }
                    catch (IndexOutOfRangeException) { }
                }
            var micros = Micro.Liste();
            if (!micros.Contains(nomMicro))
                nomMicro = micros.FirstOrDefault(m => m.Contains("seau de micro")) ?? micros.FirstOrDefault();
        }
    }

    static class Programme
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            SetProcessDPIAware();
            Windows.timeBeginPeriod(1);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Une seule fenetre a la fois.
            bool premier;
            using (var unique = new Mutex(true, "Multi-Enceintes", out premier))
            {
                if (!premier)
                {
                    MessageBox.Show("Multi-Enceintes est déjà ouvert.", "Multi-Enceintes");
                    return;
                }
                Application.Run(new Fenetre());
            }
        }
    }
}
