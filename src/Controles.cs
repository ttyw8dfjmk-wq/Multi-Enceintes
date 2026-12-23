// Elements graphiques du logiciel (theme sombre).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace MultiEnceintes
{
    static class Theme
    {
        public static readonly Color Fond = Color.FromArgb(12, 13, 20);
        public static readonly Color Carte = Color.FromArgb(23, 25, 37);
        public static readonly Color Relief = Color.FromArgb(37, 40, 58);
        public static readonly Color Texte = Color.FromArgb(240, 242, 250);
        public static readonly Color Discret = Color.FromArgb(134, 141, 168);
        public static readonly Color Accent = Color.FromArgb(108, 112, 255);
        public static readonly Color Accent2 = Color.FromArgb(176, 92, 255);
        public static readonly Color Chaud = Color.FromArgb(255, 176, 84);
        public static readonly Color Vert = Color.FromArgb(72, 214, 150);
        public static readonly Color Rouge = Color.FromArgb(255, 104, 112);

        // Pictogrammes de la police Windows "Segoe MDL2 Assets".
        public const string Lecture = "\uE768", Arret = "\uE71A", Reglages = "\uE713", Enceinte = "\uE7F5",
                            Egaliseur = "\uE9E9", Fermer = "\uE711";

        public static GraphicsPath Arrondi(RectangleF r, float rayon)
        {
            var p = new GraphicsPath();
            float d = Math.Max(1, Math.Min(rayon * 2, Math.Min(r.Width, r.Height)));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Remplir(Graphics g, Color couleur, RectangleF r, float rayon)
        {
            using (var p = Arrondi(r, rayon))
            using (var b = new SolidBrush(couleur))
                g.FillPath(b, p);
        }

        public static void Contour(Graphics g, Color couleur, float epaisseur, RectangleF r, float rayon)
        {
            using (var p = Arrondi(r, rayon))
            using (var stylo = new Pen(couleur, epaisseur))
                g.DrawPath(stylo, p);
        }

        public static void Ecrire(Graphics g, string texte, Font police, Color couleur, RectangleF zone,
                                  StringAlignment horizontal = StringAlignment.Near)
        {
            using (var f = new StringFormat(StringFormatFlags.NoWrap))
            using (var b = new SolidBrush(couleur))
            {
                f.Alignment = horizontal;
                f.LineAlignment = StringAlignment.Center;
                f.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(texte, police, b, zone, f);
            }
        }

        public static void Picto(Graphics g, string picto, float taille, Color couleur, RectangleF zone)
        {
            using (var police = new Font("Segoe MDL2 Assets", taille))
                Ecrire(g, picto, police, couleur, zone, StringAlignment.Center);
        }

        public static void Lisser(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }
    }

    // Base des elements dessines a la main.
    class Element : Control
    {
        public Element()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        protected float K(Graphics g) { return g.DpiX / 96f; }

        protected float Echelle() { using (var g = CreateGraphics()) return K(g); }

        protected Color Derriere { get { return Parent == null ? Theme.Fond : Parent.BackColor; } }

        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    }

    class Carte : Panel
    {
        public Carte()
        {
            DoubleBuffered = true;
            BackColor = Theme.Carte;
            ForeColor = Theme.Texte;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Lisser(g);
            g.Clear(Theme.Fond);
            Theme.Remplir(g, BackColor, new RectangleF(0, 0, Width - 1, Height - 1), 18 * g.DpiX / 96f);
        }
    }

    // Element qui reagit au survol de la souris.
    class Cliquable : Element
    {
        protected bool Survol, Appui;

        public Cliquable() { Cursor = Cursors.Hand; }

        protected override void OnMouseEnter(EventArgs e) { Survol = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Survol = Appui = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Appui = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Appui = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    }

    class Bouton : Cliquable
    {
        public string Picto;
        public Color Couleur = Theme.Relief;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Lisser(g);
            g.Clear(Derriere);
            float k = K(g);
            var couleur = !Enabled ? Theme.Relief
                : Appui ? ControlPaint.Dark(Couleur, 0.05f)
                : Survol ? ControlPaint.Light(Couleur, 0.3f) : Couleur;
            Theme.Remplir(g, couleur, new RectangleF(0, 0, Width - 1, Height - 1), Height / 2f);
            var texte = Enabled ? Color.White : Theme.Discret;
            if (Picto == null)
                Theme.Ecrire(g, Text, Font, texte, new RectangleF(0, 0, Width, Height), StringAlignment.Center);
            else if (string.IsNullOrEmpty(Text))
                Theme.Picto(g, Picto, 11f, texte, new RectangleF(0, k, Width, Height));
            else
            {
                Theme.Picto(g, Picto, 11f, texte, new RectangleF(10 * k, k, 24 * k, Height));
                Theme.Ecrire(g, Text, Font, texte, new RectangleF(38 * k, 0, Width - 46 * k, Height));
            }
        }
    }

    // Le gros bouton qui fait tout.
    class BoutonRond : Cliquable
    {
        public bool EnMarche, Occupe;
        public float Phase;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Lisser(g);
            g.Clear(Derriere);
            float k = K(g);
            float cote = Math.Min(Width, Height) - 1;
            var halo = new RectangleF((Width - cote) / 2f, (Height - cote) / 2f, cote, cote);
            var rond = RectangleF.Inflate(halo, -9 * k, -9 * k);
            var debut = Occupe ? Theme.Relief : EnMarche ? Color.FromArgb(52, 56, 80) : Theme.Accent;
            var fin = Occupe ? Theme.Relief : EnMarche ? Color.FromArgb(40, 43, 63) : Theme.Accent2;
            if (Survol && !Occupe) { debut = ControlPaint.Light(debut, 0.25f); fin = ControlPaint.Light(fin, 0.25f); }
            using (var voile = new SolidBrush(Color.FromArgb(Survol ? 60 : 34, EnMarche ? Theme.Vert : Theme.Accent)))
                g.FillEllipse(voile, halo);
            using (var degrade = new LinearGradientBrush(RectangleF.Inflate(rond, 1, 1), debut, fin, 45f))
                g.FillEllipse(degrade, rond);
            if (Occupe)
                using (var stylo = new Pen(Theme.Accent, 4 * k))
                {
                    stylo.StartCap = stylo.EndCap = LineCap.Round;
                    g.DrawArc(stylo, RectangleF.Inflate(halo, -4 * k, -4 * k), Phase * 720, 110);
                }
            else if (EnMarche)
                using (var stylo = new Pen(Theme.Vert, 2.5f * k))
                    g.DrawEllipse(stylo, RectangleF.Inflate(halo, -5 * k, -5 * k));
            float cx = Width / 2f, cy = Height / 2f;
            using (var pinceau = new SolidBrush(Occupe ? Theme.Discret : Color.White))
            {
                if (EnMarche) Theme.Remplir(g, Color.White, new RectangleF(cx - 14 * k, cy - 14 * k, 28 * k, 28 * k), 6 * k);
                else
                    using (var stylo = new Pen(pinceau, 7 * k) { LineJoin = LineJoin.Round })
                    {
                        var triangle = new[] { new PointF(cx - 10 * k, cy - 17 * k), new PointF(cx + 19 * k, cy), new PointF(cx - 10 * k, cy + 17 * k) };
                        g.FillPolygon(pinceau, triangle);
                        g.DrawPolygon(stylo, triangle);
                    }
            }
        }
    }

    class Curseur : Element
    {
        public string Titre = "", Unite = "";
        public int Min, Max = 100, LargeurTitre = 74, LargeurValeur = 56;
        int valeur;
        bool glisse;
        public event Action Changement;    // seulement quand c'est l'utilisateur qui bouge

        public Curseur() { Cursor = Cursors.Hand; }

        public int Valeur
        {
            get { return valeur; }
            set { valeur = Math.Max(Min, Math.Min(Max, value)); Invalidate(); }
        }

        void Saisir(int x)
        {
            float k = Echelle(), a = (LargeurTitre + 8) * k, b = Width - (LargeurValeur + 8) * k;
            Modifier(Min + (int)Math.Round((x - a) / (b - a) * (Max - Min)));
        }

        void Modifier(int v)
        {
            int avant = valeur;
            Valeur = v;
            if (valeur != avant && Changement != null) Changement();
        }

        protected override void OnMouseDown(MouseEventArgs e) { glisse = true; Saisir(e.X); }
        protected override void OnMouseMove(MouseEventArgs e) { if (glisse) Saisir(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { glisse = false; }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Modifier(valeur + Math.Sign(e.Delta) * Math.Max(1, (Max - Min) / 200));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Lisser(g);
            g.Clear(Derriere);
            float k = K(g), a = (LargeurTitre + 8) * k, b = Width - (LargeurValeur + 8) * k, y = Height / 2f;
            float x = a + (b - a) * (valeur - Min) / Math.Max(1, Max - Min);
            Theme.Ecrire(g, Titre, Font, Theme.Discret, new RectangleF(0, 0, LargeurTitre * k, Height));
            Theme.Remplir(g, Theme.Relief, new RectangleF(a, y - 3 * k, b - a, 6 * k), 3 * k);
            float zero = Min < 0 ? (a + b) / 2 : a;
            Theme.Remplir(g, Enabled ? Theme.Accent : Theme.Discret,
                          new RectangleF(Math.Min(zero, x), y - 3 * k, Math.Max(1, Math.Abs(x - zero)), 6 * k), 3 * k);
            using (var blanc = new SolidBrush(Enabled ? Color.White : Theme.Discret))
                g.FillEllipse(blanc, x - 8 * k, y - 8 * k, 16 * k, 16 * k);
            Theme.Ecrire(g, (Min < 0 && valeur > 0 ? "+" : "") + valeur + Unite, Font, Theme.Texte,
                         new RectangleF(Width - LargeurValeur * k, 0, LargeurValeur * k, Height), StringAlignment.Far);
        }
    }

    class Interrupteur : Element
    {
        bool coche;
        public event Action Changement;

        public Interrupteur() { Cursor = Cursors.Hand; }

        public bool Coche { get { return coche; } set { coche = value; Invalidate(); } }

        protected override void OnClick(EventArgs e)
        {
            Coche = !coche;
            if (Changement != null) Changement();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Lisser(g);
            g.Clear(Derriere);
            float k = K(g), y = Height / 2f - 11 * k, x = Width - 41 * k;
            Theme.Ecrire(g, Text, Font, Enabled ? Theme.Texte : Theme.Discret, new RectangleF(0, 0, x - 8 * k, Height));
            Theme.Remplir(g, coche && Enabled ? Theme.Accent : Theme.Relief, new RectangleF(x, y, 40 * k, 22 * k), 11 * k);
            using (var blanc = new SolidBrush(coche ? Color.White : Theme.Discret))
                g.FillEllipse(blanc, x + (coche ? 21 : 3) * k, y + 3 * k, 16 * k, 16 * k);
        }
    }

    // Choix entre quelques options, un seul clic.
    class Segments : Element
    {
        public string[] Choix = new string[0];
        int index;
        public event Action Changement;

        public Segments() { Cursor = Cursors.Hand; }

        public int Index { get { return index; } set { index = value; Invalidate(); } }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            int i = Math.Max(0, Math.Min(Choix.Length - 1, e.X * Choix.Length / Math.Max(1, Width)));
            Index = i;
            if (Changement != null) Changement();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Lisser(g);
            g.Clear(Derriere);
            float k = K(g), l = (Width - 8 * k) / Math.Max(1, Choix.Length);
            Theme.Remplir(g, Theme.Carte, new RectangleF(0, 0, Width - 1, Height - 1), Height / 2f);
            for (int i = 0; i < Choix.Length; i++)
            {
                var zone = new RectangleF(4 * k + i * l, 4 * k, l, Height - 9 * k);
                if (i == index) Theme.Remplir(g, Theme.Accent, zone, zone.Height / 2);
                Theme.Ecrire(g, Choix[i], Font, i == index ? Color.White : Theme.Discret, zone, StringAlignment.Center);
            }
        }
    }

    // Les cartes des enceintes : un clic active ou coupe, l'icone de droite ouvre les reglages.
    class Bandeau : Element
    {
        public List<Enceinte> Elements = new List<Enceinte>();
        public Enceinte Choisie;
        public event Action<Enceinte> Bascule, Details;
        public int Cachees;               // sorties rangees derriere la carte "Ajouter"
        public event Action Ajouter;
        int decalage;

        public Bandeau() { Cursor = Cursors.Hand; }

        // Position de la carte i (en pixels de l'ecran).
        public RectangleF Zone(int i, float k)
        {
            int n = Math.Max(1, Elements.Count);
            float ecart = 10 * k;
            float plus = Cachees > 0 ? 118 * k + ecart : 0;
            float large = Math.Max(200 * k, Math.Min(290 * k, (Width - plus - (n - 1) * ecart) / n));
            float total = n * large + (n - 1) * ecart + plus;
            float debut = total < Width ? (Width - total) / 2 : -decalage;
            return new RectangleF(debut + i * (large + ecart), 0, large - 1, Height - 1);
        }

        RectangleF ZonePlus(float k)
        {
            var dernier = Zone(Math.Max(0, Elements.Count - 1), k);
            float x = Elements.Count == 0 ? (Width - 118 * k) / 2 : dernier.Right + 11 * k;
            return new RectangleF(x, 0, 118 * k - 1, Height - 1);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            float echelle = Echelle();
            var fin = Cachees > 0 ? ZonePlus(echelle) : Zone(Elements.Count - 1, echelle);
            int max = (int)Math.Max(0, fin.Right + decalage - Width);
            decalage = Math.Max(0, Math.Min(max, decalage - e.Delta / 3));
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            float k = Echelle();
            if (Cachees > 0 && ZonePlus(k).Contains(e.X, e.Y)) { if (Ajouter != null) Ajouter(); return; }
            for (int i = 0; i < Elements.Count; i++)
            {
                var z = Zone(i, k);
                if (!z.Contains(e.X, e.Y)) continue;
                if (e.X > z.Right - 40 * k) { if (Details != null) Details(Elements[i]); }
                else if (Bascule != null) Bascule(Elements[i]);
                return;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Lisser(g);
            g.Clear(Derriere);
            float k = K(g);
            if (Cachees > 0)
            {
                var plus = ZonePlus(k);
                Theme.Remplir(g, Theme.Carte, plus, 16 * k);
                Theme.Ecrire(g, "+  Ajouter", Font, Theme.Discret, plus, StringAlignment.Center);
            }
            if (Elements.Count == 0 && Cachees == 0)
                Theme.Ecrire(g, "Allume une enceinte, elle apparaîtra ici", Font, Theme.Discret,
                             new RectangleF(0, 0, Width, Height), StringAlignment.Center);
            using (var gras = new Font("Segoe UI Semibold", 9.5f))
            using (var petit = new Font("Segoe UI", 8.5f))
                for (int i = 0; i < Elements.Count; i++)
                {
                    var s = Elements[i];
                    var z = Zone(i, k);
                    bool allumee = s.Active && s.Presente;
                    Theme.Remplir(g, allumee ? Theme.Relief : Theme.Carte, z, 16 * k);
                    if (s == Choisie) Theme.Contour(g, Theme.Chaud, 2 * k, RectangleF.Inflate(z, -k, -k), 15 * k);
                    var pastille = new RectangleF(z.X + 12 * k, z.Y + z.Height / 2 - 19 * k, 38 * k, 38 * k);
                    using (var b = new SolidBrush(allumee ? Theme.Accent : Theme.Relief)) g.FillEllipse(b, pastille);
                    Theme.Picto(g, Theme.Enceinte, 13f, allumee ? Color.White : Theme.Discret, pastille);
                    var texte = new RectangleF(z.X + 58 * k, z.Y + 14 * k, z.Width - 96 * k, 22 * k);
                    Theme.Ecrire(g, Plan.Court(s), gras, allumee ? Theme.Texte : Theme.Discret, texte);
                    texte.Y += 22 * k;
                    Theme.Ecrire(g, !s.Presente ? "Déconnectée" : s.Active ? "Activée" : "Coupée", petit,
                                 !s.Presente ? Theme.Rouge : s.Active ? Theme.Vert : Theme.Discret, texte);
                    Theme.Picto(g, Theme.Egaliseur, 12f, Theme.Discret, new RectangleF(z.Right - 40 * k, z.Y, 36 * k, z.Height));
                }
        }
    }

    // Menu deroulant sombre.
    class CouleursMenu : ProfessionalColorTable
    {
        public override Color MenuItemSelected { get { return Theme.Accent; } }
        public override Color MenuItemBorder { get { return Theme.Accent; } }
        public override Color MenuBorder { get { return Theme.Relief; } }
        public override Color ToolStripDropDownBackground { get { return Theme.Relief; } }
    }

    // Grande phrase qui dit ou on en est.
    class Statut : Element
    {
        string titre = "", detail = "";
        Color couleur = Theme.Discret;

        public void Afficher(string t, string d, Color c)
        {
            if (t == titre && d == detail && c == couleur) return;
            titre = t;
            detail = d;
            couleur = c;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Lisser(g);
            g.Clear(Derriere);
            float k = K(g);
            using (var gros = new Font("Segoe UI Semibold", 12.5f))
                Theme.Ecrire(g, titre, gros, Theme.Texte, new RectangleF(0, 0, Width, 26 * k), StringAlignment.Center);
            using (var petit = new Font("Segoe UI", 9f))
                Theme.Ecrire(g, detail, petit, couleur, new RectangleF(0, 25 * k, Width, 20 * k), StringAlignment.Center);
        }
    }

    // La chambre vue de dessus.
    class Plan : Element
    {
        public List<Enceinte> Enceintes = new List<Enceinte>();
        public Enceinte Choisie;
        public event Action<Enceinte> Selection;
        public float Niveau;              // 0 = silence
        public bool EnMarche;
        public string Message;            // affiche pendant la mise en place
        public float Phase;
        Enceinte deplacee;
        Point depart;
        bool bouge;

        public static string Court(string nom)
        {
            int a = nom.IndexOf('('), b = nom.LastIndexOf(')');
            return a >= 0 && b > a ? nom.Substring(a + 1, b - a - 1) : nom;
        }

        // Nom d'une enceinte : deux sorties filaires d'une meme carte son restent distinctes.
        public static string Court(Enceinte s)
        {
            if (s.Bluetooth) return Court(s.Nom);
            int a = s.Nom.IndexOf(" (", StringComparison.Ordinal);
            var debut = a > 0 ? s.Nom.Substring(0, a) : s.Nom;
            return debut == "Haut-parleurs" ? "Haut-parleurs du PC" : debut == "Casque" ? "Prise casque du PC" : debut;
        }

        public PointF Ecran(float x, float y) { return new PointF(Width * (0.5f + x * 0.42f), Height * (0.52f - y * 0.36f)); }

        IEnumerable<Enceinte> Visibles() { return Enceintes.Where(x => x.Active); }

        Enceinte Sous(Point point)
        {
            float k = Echelle();
            return Visibles().Reverse().FirstOrDefault(s =>
            {
                var p = Ecran(s.X, s.Y);
                return Math.Abs(point.X - p.X) < 34 * k && Math.Abs(point.Y - p.Y) < 34 * k;
            });
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Lisser(g);
            float k = K(g);
            g.Clear(Derriere);
            var fond = new RectangleF(0, 0, Width - 1, Height - 1);
            var centre = Ecran(0, 0);

            using (var forme = Theme.Arrondi(fond, 22 * k))
            {
                using (var degrade = new LinearGradientBrush(ClientRectangle, Color.FromArgb(30, 32, 52), Color.FromArgb(19, 20, 31), 90f))
                    g.FillPath(degrade, forme);
                var etat = g.Save();
                g.SetClip(forme);
                using (var lueur = new GraphicsPath())
                {
                    float r = Height * 0.62f;
                    lueur.AddEllipse(centre.X - r, centre.Y - r, 2 * r, 2 * r);
                    using (var pinceau = new PathGradientBrush(lueur))
                    {
                        int force = EnMarche ? 58 + (int)Math.Min(60, Niveau * 140) : 46;
                        pinceau.CenterColor = Color.FromArgb(force, Theme.Accent);
                        pinceau.SurroundColors = new[] { Color.FromArgb(0, Theme.Accent) };
                        g.FillPath(pinceau, lueur);
                    }
                }
                using (var trait = new Pen(Color.FromArgb(34, 255, 255, 255), k))
                    foreach (float t in new[] { 0.5f, 1f })
                        g.DrawEllipse(trait, centre.X - Width * 0.42f * t, centre.Y - Height * 0.36f * t, Width * 0.84f * t, Height * 0.72f * t);
                g.Restore(etat);
            }

            using (var petit = new Font("Segoe UI", 8f))
            {
                var tele = new RectangleF(Width / 2f - 80 * k, 10 * k, 160 * k, 17 * k);
                Theme.Remplir(g, Theme.Relief, tele, 6 * k);
                Theme.Ecrire(g, "ÉCRAN", petit, Theme.Discret, tele, StringAlignment.Center);
                Theme.Ecrire(g, "derrière toi", petit, Theme.Discret, new RectangleF(16 * k, Height - 28 * k, 140 * k, 18 * k));
            }

            // Toi, sur ton canape, face a l'ecran.
            var canape = Color.FromArgb(82, 88, 128);
            Theme.Remplir(g, canape, new RectangleF(centre.X - 40 * k, centre.Y - 2 * k, 15 * k, 32 * k), 7 * k);
            Theme.Remplir(g, canape, new RectangleF(centre.X + 25 * k, centre.Y - 2 * k, 15 * k, 32 * k), 7 * k);
            Theme.Remplir(g, canape, new RectangleF(centre.X - 30 * k, centre.Y + 10 * k, 60 * k, 22 * k), 9 * k);
            using (var tete = new SolidBrush(Theme.Texte))
                g.FillEllipse(tete, centre.X - 13 * k, centre.Y - 12 * k, 26 * k, 26 * k);
            using (var gras = new Font("Segoe UI Semibold", 8.5f))
                Theme.Ecrire(g, "toi", gras, Theme.Discret, new RectangleF(centre.X - 40 * k, centre.Y + 33 * k, 80 * k, 18 * k), StringAlignment.Center);

            using (var nom = new Font("Segoe UI Semibold", 8.75f))
                foreach (var s in Visibles())
                {
                    var p = Ecran(s.X, s.Y);
                    var couleur = !s.Presente ? Theme.Discret : s == Choisie ? Theme.Chaud : Theme.Accent;
                    if (EnMarche && s.Presente && Niveau > 0.002f)
                        for (int i = 0; i < 3; i++)
                        {
                            float t = (Phase + i / 3f) % 1;
                            float r = (28 + 36 * t) * k;
                            int alpha = (int)(160 * (1 - t) * Math.Min(1, 0.35f + Niveau * 3));
                            using (var onde = new Pen(Color.FromArgb(alpha, couleur), 2 * k))
                                g.DrawEllipse(onde, p.X - r, p.Y - r, r * 2, r * 2);
                        }
                    float grossi = s == deplacee ? 32 * k : 28 * k;
                    var rond = new RectangleF(p.X - grossi, p.Y - grossi, 2 * grossi, 2 * grossi);
                    using (var ombre = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                        g.FillEllipse(ombre, rond.X, rond.Y + 5 * k, rond.Width, rond.Height);
                    using (var b = new SolidBrush(couleur)) g.FillEllipse(b, rond);
                    Theme.Picto(g, Theme.Enceinte, 19f, Color.White, new RectangleF(rond.X, rond.Y + k, rond.Width, rond.Height));
                    var texte = Court(s);
                    float large = Math.Min(180 * k, g.MeasureString(texte, nom).Width + 14 * k);
                    var etiquette = new RectangleF(p.X - large / 2, p.Y + 33 * k, large, 19 * k);
                    Theme.Remplir(g, Color.FromArgb(190, Theme.Fond), etiquette, 9 * k);
                    Theme.Ecrire(g, texte, nom, Theme.Texte, etiquette, StringAlignment.Center);
                }

            if (Message != null)
            {
                using (var voile = new SolidBrush(Color.FromArgb(150, Theme.Fond)))
                using (var forme = Theme.Arrondi(fond, 22 * k))
                    g.FillPath(voile, forme);
                using (var gros = new Font("Segoe UI Semibold", 17f))
                {
                    float large = g.MeasureString(Message, gros).Width + 56 * k;
                    var bulle = new RectangleF((Width - large) / 2, Height / 2f - 32 * k, large, 64 * k);
                    Theme.Remplir(g, Theme.Relief, bulle, 32 * k);
                    Theme.Ecrire(g, Message, gros, Theme.Texte, bulle, StringAlignment.Center);
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Message != null) return;
            deplacee = Sous(e.Location);
            depart = e.Location;
            bouge = false;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (deplacee == null)
            {
                Cursor = Message == null && Sous(e.Location) != null ? Cursors.Hand : Cursors.Default;
                return;
            }
            if (!bouge && Math.Abs(e.X - depart.X) + Math.Abs(e.Y - depart.Y) < 6) return;
            bouge = true;
            deplacee.X = Math.Max(-1, Math.Min(1, (e.X / (float)Width - 0.5f) / 0.42f));
            deplacee.Y = Math.Max(-1, Math.Min(1, (0.52f - e.Y / (float)Height) / 0.36f));
            Invalidate();
        }

        // Un simple clic ouvre les reglages ; glisser deplace.
        protected override void OnMouseUp(MouseEventArgs e)
        {
            var s = deplacee;
            deplacee = null;
            Invalidate();
            if (s != null && !bouge && Selection != null) Selection(s);
        }
    }
}
