using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("My Drivers")]
[assembly: AssemblyProduct("My Drivers")]
[assembly: AssemblyDescription("Détecte les composants du PC et met à jour leurs pilotes")]
[assembly: AssemblyVersion("2.3.0.0")]
[assembly: AssemblyFileVersion("2.3.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace MesPilotes
{
    static class Programme
    {
        [STAThread]
        static void Main(string[] args)
        {
            int r = Array.IndexOf(args, "--rapport");
            if (r >= 0 && r + 1 < args.Length)
            {
                // Sans fenêtre : analyse seule, rien n'est installé.
                var a = Moteur.Detecter(x => { });
                Moteur.ChercherMises(a, x => { });
                File.WriteAllText(args[r + 1], Moteur.Rapport(a), new UTF8Encoding(true));
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Contains("--verifier") && !Veille.Verifier()) return;
            Veille.RafraichirCopie();
            int p = Array.IndexOf(args, "--captures");
            var f = new Fenetre(p >= 0 || args.Contains("--demo"));
            if (p >= 0 && p + 1 < args.Length) f.Captures(args[p + 1]);
            Application.Run(f);
        }
    }

    /// <summary>Bouton dessiné par-dessus le décor : plein (action) ou lien (texte souligné). Reste un vrai bouton pour le clavier.</summary>
    class Bouton : Button
    {
        public enum Genre { Plein, Lien, Reduire, Fermer }
        public Genre Style = Genre.Lien;
        public Color Teinte = Decor.Rose, Encre = Color.FromArgb(28, 5, 16);
        public Action<Graphics, Control> Derriere;   // peint ce qu'il y a sous le bouton
        readonly float ech;
        bool survol;

        public Bouton(float ech, Genre style, string texte)
        {
            this.ech = ech; Style = style; Text = texte; AccessibleName = texte;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand; UseMnemonic = false; FlatStyle = FlatStyle.Flat; BackColor = Decor.Bord;
            Mesurer();
            TextChanged += (s, e) => { AccessibleName = Text; Mesurer(); };
            MouseEnter += (s, e) => { survol = true; Invalidate(); };
            MouseLeave += (s, e) => { survol = false; Invalidate(); };
        }

        Font Police { get { return Style == Genre.Plein ? Polices.F("Barlow SemiBold", 19 * ech) : Polices.F("Barlow", 15.5f * ech); } }

        void Mesurer()
        {
            if (Style == Genre.Reduire || Style == Genre.Fermer) { Size = new Size((int)(44 * ech), (int)(44 * ech)); return; }
            using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                float l = g.MeasureString(Text, Police, 9999, StringFormat.GenericTypographic).Width;
                Size = Style == Genre.Plein ? new Size((int)(l + 56 * ech), (int)(55 * ech)) : new Size((int)(l + 12 * ech), (int)(44 * ech));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (Derriere != null) Derriere(g, this); else g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
            Color encre = Style == Genre.Plein ? Encre : ForeColor;
            if (!Enabled) encre = Color.FromArgb(110, encre);
            if (Style == Genre.Plein)
            {
                float r = 4 * ech, l = Width - 1, h = Height - 1;
                using (var p = new GraphicsPath())
                {
                    p.AddArc(0, 0, 2 * r, 2 * r, 180, 90); p.AddArc(l - 2 * r, 0, 2 * r, 2 * r, 270, 90); p.AddArc(l - 2 * r, h - 2 * r, 2 * r, 2 * r, 0, 90); p.AddArc(0, h - 2 * r, 2 * r, 2 * r, 90, 90); p.CloseFigure();
                    using (var b = new SolidBrush(!Enabled ? Color.FromArgb(70, 85, 90) : survol ? Decor.Mel(Teinte, Color.White, 0.18f) : Teinte)) g.FillPath(b, p);
                }
            }
            else if (survol) using (var b = new SolidBrush(Color.FromArgb(28, ForeColor))) g.FillRectangle(b, ClientRectangle);

            if (Style == Genre.Reduire || Style == Genre.Fermer)
            {
                float c = Width / 2f, d = 6 * ech;
                using (var s = new Pen(encre, 1.5f * ech))
                    if (Style == Genre.Reduire) g.DrawLine(s, c - d, c, c + d, c);
                    else { g.DrawLine(s, c - d, c - d, c + d, c + d); g.DrawLine(s, c + d, c - d, c - d, c + d); }
            }
            else
                using (var b = new SolidBrush(encre))
                {
                    var t = g.MeasureString(Text, Police, 9999, StringFormat.GenericTypographic);
                    float x = (Width - t.Width) / 2, y = (Height - t.Height) / 2;
                    g.DrawString(Text, Police, b, x, y, StringFormat.GenericTypographic);
                    if (Style == Genre.Lien) using (var s = new Pen(encre, Math.Max(1, ech))) g.DrawLine(s, x, y + t.Height, x + t.Width, y + t.Height);
                }
            if (Focused && ShowFocusCues) using (var s = new Pen(Style == Genre.Plein ? Encre : ForeColor, 1.5f * ech) { DashStyle = DashStyle.Dot }) g.DrawRectangle(s, 3 * ech, 3 * ech, Width - 7 * ech, Height - 7 * ech);
        }
    }

    /// <summary>Une ligne à cocher de l'écran « Choisir ».</summary>
    class Ligne : CheckBox
    {
        readonly float ech;
        readonly string change, source;
        public Ligne(float ech, string nom, string change, string source, bool coche)
        {
            this.ech = ech; this.change = change; this.source = source;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Text = nom; AccessibleName = nom + ", " + change + ", " + source; Checked = coche; AutoSize = false; UseMnemonic = false; Cursor = Cursors.Hand;
            Height = (int)(54 * ech); BackColor = Decor.Bord; ForeColor = Decor.Ivoire; Margin = new Padding(0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
            float c = 20 * ech, y = (Height - c) / 2, l = Width;
            if (Checked)
            {
                using (var b = new SolidBrush(Decor.Rose)) g.FillRectangle(b, 1, y, c, c);
                using (var s = new Pen(Color.FromArgb(28, 5, 16), 2.4f * ech)) g.DrawLines(s, new[] { new PointF(1 + c * .22f, y + c * .52f), new PointF(1 + c * .43f, y + c * .73f), new PointF(1 + c * .8f, y + c * .28f) });
            }
            else using (var s = new Pen(Color.FromArgb(169, 185, 187), 1.6f * ech)) g.DrawRectangle(s, 2, y, c - 1, c - 1);
            Fenetre.Mots(g, Text, Polices.F("Barlow SemiBold", 17 * ech), ForeColor, new RectangleF(40 * ech, 0, l * .46f - 44 * ech, Height));
            Fenetre.Mots(g, change, Polices.F("Barlow", 15 * ech), Color.FromArgb(255, 184, 214), new RectangleF(l * .46f, 0, l * .27f, Height));
            Fenetre.Mots(g, source, Polices.F("Barlow", 15 * ech), Color.FromArgb(169, 185, 187), new RectangleF(l * .75f, 0, l * .25f, Height));
            using (var s = new Pen(Color.FromArgb(31, 48, 54))) g.DrawLine(s, 0, Height - 1, l, Height - 1);
            if (Focused && ShowFocusCues) using (var s = new Pen(ForeColor) { DashStyle = DashStyle.Dot }) g.DrawRectangle(s, 0, 1, l - 2, Height - 4);
        }
    }

    class Fenetre : Form
    {
        static readonly Color Clair = Color.FromArgb(195, 208, 207), Gris = Color.FromArgb(159, 176, 179), RoseClair = Color.FromArgb(255, 184, 214),
            Orange = Color.FromArgb(255, 178, 122), Vert = Color.FromArgb(143, 214, 196), EncreJour = Color.FromArgb(11, 32, 40);

        class Colonne { public string Type = "", Nom = "", Etat = ""; public Color Teinte = Gris; }

        readonly float ech;
        readonly bool demo;
        readonly Decor decor;
        readonly Musique musique = new Musique();
        readonly Bitmap trame;                       // la fenêtre telle qu'affichée ; les boutons s'en servent comme fond
        readonly System.Windows.Forms.Timer images = new System.Windows.Forms.Timer { Interval = 33 };
        readonly Bouton principal, second, analyser, aide, sante, details, options, son, page, reduire, fermer;
        readonly Panel choix = new Panel();
        Action actionPrincipale, actionSeconde;

        // Ce que montre l'écran
        string titre = "", texte = "", pied = "";
        List<Colonne> colonnes = new List<Colonne>();
        float progres = -1, jour = 0, jourVise = 0;
        const double Repos = 0.21;
        double route = Repos, vitesse = 0, arret = -1, freinage = 1;
        bool roule;
        DateTime derniere = DateTime.Now;

        Analyse analyse;
        string dernierBilan = "";
        Cliche essai;                                // état du PC avant la dernière installation
        List<Souci> perdus = new List<Souci>();
        bool occupe, installationEnCours, sonSuspendu;

        int P(float px) { return (int)Math.Round(px * ech); }
        Font F(string famille, float taille) { return Polices.F(famille, taille * ech); }

        public Fenetre(bool demo)
        {
            this.demo = demo;
            using (var g = CreateGraphics()) ech = g.DpiX / 96f;
            var ecran = Screen.PrimaryScreen.WorkingArea;
            ech = Math.Max(0.6f, Math.Min(ech, Math.Min((ecran.Width - 16) / (float)Decor.L, (ecran.Height - 16) / (float)Decor.H)));
            AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterScreen;
            Text = "My Drivers"; BackColor = Decor.Bord; ForeColor = Decor.Ivoire; Font = new Font("Segoe UI", 15 * ech, GraphicsUnit.Pixel);
            ClientSize = new Size(P(Decor.L), P(Decor.H));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            decor = new Decor(ech);
            trame = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);

            principal = Creer(Bouton.Genre.Plein, "Tout mettre à jour", () => { if (actionPrincipale != null) actionPrincipale(); });
            second = Creer(Bouton.Genre.Lien, "Choisir", () => { if (actionSeconde != null) actionSeconde(); });
            details = Creer(Bouton.Genre.Lien, "Lire la suite", () => MessageBox.Show(this, texte, Text));
            analyser = Creer(Bouton.Genre.Lien, "Analyser de nouveau", Lancer);
            aide = Creer(Bouton.Genre.Lien, "Aide", EcranAide);
            sante = Creer(Bouton.Genre.Lien, "Santé du PC", EcranSante);
            options = Creer(Bouton.Genre.Lien, "Options", Options);
            page = Creer(Bouton.Genre.Lien, "Nightcall", () => { try { Moteur.Ouvrir(new Outil { Programme = "explorer.exe", Arguments = Musique.PageNightcall }); } catch (Exception e) { MessageBox.Show(this, e.Message, Text); } });
            page.AccessibleName = "Ouvrir la page de Nightcall";
            son = Creer(Bouton.Genre.Lien, "Musique", Son);
            reduire = Creer(Bouton.Genre.Reduire, "Réduire", () => WindowState = FormWindowState.Minimized);
            fermer = Creer(Bouton.Genre.Fermer, "Fermer", Close);
            choix.Visible = false; choix.BackColor = Decor.Bord; choix.Bounds = new Rectangle(0, P(168), ClientSize.Width, ClientSize.Height - P(168));
            Controls.Add(choix);
            Placer();

            images.Tick += (s, e) => Avancer();
            Shown += (s, e) => { Activate(); Lancer(); };
            Resize += (s, e) => { if (WindowState != FormWindowState.Minimized && IsHandleCreated) { derniere = DateTime.Now; Rafraichir(); } };
            FormClosing += (s, e) =>
            {
                if (occupe && installationEnCours && e.CloseReason == CloseReason.UserClosing)
                {
                    MessageBox.Show(this, "Une installation est en cours. Attends la fin avant de fermer.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    e.Cancel = true;
                }
                else { images.Stop(); musique.Arreter(); }
            };
        }

        Bouton Creer(Bouton.Genre genre, string texte, Action clic)
        {
            var b = new Bouton(ech, genre, texte) { ForeColor = Decor.Ivoire };
            b.Derriere = (g, c) => g.DrawImage(trame, new Rectangle(0, 0, c.Width, c.Height), new Rectangle(c.Left, c.Top, c.Width, c.Height), GraphicsUnit.Pixel);
            b.Click += (s, e) => clic();
            Controls.Add(b);
            return b;
        }

        // ---------------------------------------------------------------- Fenêtre sans cadre

        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.Style |= 0x20000 | 0x80000; p.ClassStyle |= 0x20000; return p; }   // réduire depuis la barre des tâches, ombre
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr h, int attribut, ref int valeur, int taille);
        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr h, string theme, string ids);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int rond = 2; DwmSetWindowAttribute(Handle, 33, ref rond, 4); } catch (Exception) { }   // coins ronds de Windows 11
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x84 && (int)m.Result == 1)   // tenir la fenêtre par le haut pour la déplacer
            {
                int y = (short)((m.LParam.ToInt64() >> 16) & 0xFFFF);
                if (PointToClient(new Point(0, y)).Y < P(80)) m.Result = (IntPtr)2;
            }
        }

        // ---------------------------------------------------------------- Dessin

        /// <summary>Écrit sur une ligne centrée en hauteur, avec « … » si ça dépasse.</summary>
        public static void Mots(Graphics g, string s, Font f, Color c, RectangleF r)
        {
            using (var fmt = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center })
            using (var b = new SolidBrush(c))
            { fmt.FormatFlags = StringFormatFlags.NoWrap; g.DrawString(s, f, b, r, fmt); }
        }

        void Avancer()
        {
            var t = DateTime.Now; double dt = Math.Min(0.1, (t - derniere).TotalSeconds); derniere = t;
            if (WindowState == FormWindowState.Minimized) return;
            if (roule) { arret = -1; vitesse += (0.85 - vitesse) * Math.Min(1, dt * 1.6); route += vitesse * dt; }
            else if (vitesse > 0)
            {
                // On freine pour s'arrêter toujours au même endroit entre deux lampadaires.
                if (arret < 0) { arret = Math.Ceiling(route + 0.3 - Repos) + Repos; freinage = vitesse / (arret - route); }
                route += (arret - route) * Math.Min(1, dt * freinage);
                vitesse = (arret - route) * freinage;
                if (arret - route < 0.004) { route = arret; vitesse = 0; }
            }
            bool lumiere = jour != jourVise;
            if (lumiere)
            {
                float pas = (float)dt * 0.4f;
                jour = Math.Abs(jourVise - jour) <= pas ? jourVise : jour + Math.Sign(jourVise - jour) * pas;
            }
            if (lumiere) Rafraichir(); else Composer(true);
            if (vitesse == 0 && !roule && jour == jourVise) images.Stop();
        }

        void Bouger() { derniere = DateTime.Now; if (!images.Enabled) images.Start(); }

        void Rafraichir()
        {
            Composer(false);
            foreach (Control c in Controls) if (c is Bouton) { Teinter((Bouton)c); c.Invalidate(); }
        }

        void Teinter(Bouton b)
        {
            bool haut = b == son || b == page || b == reduire || b == fermer, matin = jour > 0.5f && !choix.Visible;
            if (haut || b == second || b == details) b.ForeColor = matin && haut ? EncreJour : Decor.Ivoire;
            if (b == principal) { b.Teinte = matin ? EncreJour : Decor.Rose; b.Encre = matin ? Color.FromArgb(255, 243, 226) : Color.FromArgb(28, 5, 16); }
        }

        /// <summary>Recompose la fenêtre. scene : seulement la partie où la route défile.</summary>
        void Composer(bool scene)
        {
            var zone = scene ? new Rectangle(P(420), 0, ClientSize.Width - P(420), P(490)) : new Rectangle(Point.Empty, trame.Size);
            using (var g = Graphics.FromImage(trame))
            {
                g.SetClip(zone);
                decor.Dessiner(g, choix.Visible ? 0 : jour, route, choix.Visible ? 196 : 0);
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
                bool nuit = choix.Visible;
                float j = nuit ? 0 : jour;
                using (var b = new SolidBrush(Decor.Mel(Decor.Rose, Color.FromArgb(140, 18, 73), j))) g.DrawString("My Drivers", F("Yellowtail", 38), b, P(38), P(12), StringFormat.GenericTypographic);
                if (!nuit) Textes(g, scene);
                else using (var b = new SolidBrush(Decor.Bord)) g.FillRectangle(b, 0, P(168), ClientSize.Width, ClientSize.Height);
            }
            Invalidate(zone, false);
            if (scene) { Update(); foreach (var b in new[] { page, son, reduire, fermer }) { b.Invalidate(); b.Update(); } }
        }

        void Textes(Graphics g, bool scene)
        {
            // L'encre passe du clair au foncé pendant que le jour se lève.
            int force = (int)(255 * Math.Min(1, Math.Abs(jour - 0.5f) * 3));
            Color fort = Color.FromArgb(force, jour < 0.5f ? Decor.Ivoire : EncreJour), doux = Color.FromArgb(force, jour < 0.5f ? Color.FromArgb(214, 224, 222) : Color.FromArgb(23, 51, 59));
            using (var b = new SolidBrush(fort))
            {
                int l = 0;
                foreach (var s in titre.Split('\n')) g.DrawString(s, F("Barlow Medium", 58), b, P(40), P(92 + 61 * l++), StringFormat.GenericTypographic);
            }
            using (var b = new SolidBrush(doux))
            using (var fmt = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisWord })
            {
                fmt.FormatFlags = StringFormatFlags.LineLimit;
                g.DrawString(texte, F("Barlow", 18), b, new RectangleF(P(40), P(228), P(450), P(132)), fmt);
            }
            if (scene) return;
            for (int i = 0; i < colonnes.Count; i++)
            {
                var c = colonnes[i]; float x = P(40 + 246 * i), l = P(222);
                Mots(g, c.Type, F("Barlow", 15), Gris, new RectangleF(x, P(500), l, P(22)));
                Mots(g, c.Nom, F("Barlow SemiBold", 20), Decor.Ivoire, new RectangleF(x, P(523), l, P(27)));
                Mots(g, c.Etat, F("Barlow", 16), c.Teinte, new RectangleF(x, P(552), l, P(23)));
            }
            Mots(g, pied, F("Barlow", 15), Gris, new RectangleF(P(40), P(624), P(480), P(44)));
            if (progres >= 0)
            {
                using (var b = new SolidBrush(Color.FromArgb(38, 54, 59))) g.FillRectangle(b, P(40), P(645), P(960), P(3));
                using (var b = new SolidBrush(Decor.Rose)) g.FillRectangle(b, P(40), P(645), P(960) * Math.Min(1, progres), P(3));
            }
        }

        bool TexteTropLong()
        {
            using (var g = CreateGraphics()) return g.MeasureString(texte, F("Barlow", 18), P(450), StringFormat.GenericTypographic).Height > P(132);
        }

        protected override void OnPaint(PaintEventArgs e) { e.Graphics.DrawImage(trame, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel); }
        protected override void OnPaintBackground(PaintEventArgs e) { }

        void Placer()
        {
            fermer.Location = new Point(ClientSize.Width - P(16) - fermer.Width, P(13));
            reduire.Location = new Point(fermer.Left - reduire.Width, P(13));
            son.Location = new Point(reduire.Left - P(12) - son.Width, P(13));
            page.Location = new Point(son.Left - P(8) - page.Width, P(13));
            principal.Location = new Point(P(40), P(372));
            int x = principal.Visible ? principal.Right + P(18) : P(34);
            second.Location = new Point(x, P(378)); if (second.Visible) x = second.Right + P(12);
            details.Location = new Point(x, P(378));
            aide.Location = new Point(P(1006) - aide.Width, P(624));
            analyser.Location = new Point(aide.Left - P(12) - analyser.Width, P(624));
            options.Location = new Point(analyser.Left - P(12) - options.Width, P(624));
            sante.Location = new Point(options.Left - P(12) - sante.Width, P(624));
        }

        /// <summary>Change tout l'écran d'un coup. Un bouton sans texte est caché.</summary>
        void Montrer(string titre, string texte, string bouton, Action action, string autre, Action actionAutre)
        {
            this.titre = titre; this.texte = texte;
            choix.Visible = false;
            principal.Visible = bouton != null; if (bouton != null) principal.Text = bouton; actionPrincipale = action;
            second.Visible = autre != null; if (autre != null) second.Text = autre; actionSeconde = actionAutre;
            details.Visible = TexteTropLong();
            analyser.Visible = !occupe; aide.Visible = !occupe && analyse != null; sante.Visible = aide.Visible && analyse.Sante.Count > 0; options.Visible = !occupe;
            options.Text = analyse != null && analyse.NouvelleVersion != "" ? "Nouvelle version" : "Options";
            Placer(); Rafraichir(); Bouger();
        }

        // ---------------------------------------------------------------- Musique

        void Son()
        {
            if (musique.EnLecture) { musique.Coupee = true; musique.Arreter(); EtatSon(); return; }
            var m = new ContextMenuStrip { Font = Font };
            if (musique.Fichier != "") m.Items.Add("Lancer « " + Path.GetFileNameWithoutExtension(musique.Fichier).Replace("&", "&&") + " »", null, (s, e) => Jouer(true));
            m.Items.Add(musique.Fichier == "" ? "Choisir un fichier audio…" : "Choisir un autre fichier…", null, (s, e) => ChoisirMusique());
            m.Closed += (s, e) => BeginInvoke((Action)(() => m.Dispose()));
            m.Show(son, 0, son.Height);
        }

        void ChoisirMusique()
        {
            using (var d = new OpenFileDialog { Title = "Choisir la musique de My Drivers", Filter = "Musique|*.mp3;*.m4a;*.wav;*.wma;*.flac;*.aac|Tous les fichiers|*.*", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                musique.Fichier = d.FileName;
                Jouer(true);
            }
        }

        void Jouer(bool demande)
        {
            if (demande) musique.Coupee = false;
            if (musique.Coupee || musique.Fichier == "") return;
            bool ok = musique.Jouer();
            EtatSon();
            if (!ok) { if (demande) MessageBox.Show(this, "Le lecteur audio de Windows est introuvable. Installe « Lecteur Windows Media » dans les fonctionnalités facultatives de Windows.", Text); return; }
            var verif = new System.Windows.Forms.Timer { Interval = 3000 };
            verif.Tick += (s, e) =>
            {
                verif.Dispose();
                if (!musique.Refuse()) return;
                musique.Arreter(); EtatSon();
                if (demande) MessageBox.Show(this, "Windows n'arrive pas à lire ce fichier. Essaie un MP3.", Text);
            };
            verif.Start();
        }

        void EtatSon() { son.Text = musique.EnLecture ? "Couper le son" : "Musique"; Placer(); Rafraichir(); }

        // ---------------------------------------------------------------- Travail en arrière-plan

        void EnFond(Action travail, Action fini)
        {
            var t = new Thread(() =>
            {
                Exception erreur = null;
                try { travail(); } catch (Exception e) { erreur = e; }
                Sur(() =>
                {
                    if (erreur == null) { fini(); return; }
                    Libre(0);
                    Montrer("On a calé", "Quelque chose a bloqué : " + Moteur.Message(erreur), "Réessayer", Lancer, null, null);
                });
            });
            t.SetApartmentState(ApartmentState.MTA); // les objets Windows Update doivent survivre à ce fil
            t.IsBackground = true;
            t.Start();
        }

        void Sur(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch (InvalidOperationException) { } }
        void Dire(string s) { Sur(() => { texte = s; Rafraichir(); }); }

        void Occupe() { occupe = true; roule = true; jourVise = 0; pied = ""; progres = -1; }
        void Libre(float lumiere) { occupe = false; installationEnCours = false; roule = false; jourVise = lumiere; progres = -1; pied = ""; }

        void Lancer()
        {
            Occupe(); colonnes = new List<Colonne>();
            Montrer("J'allume\nles phares", "Lecture des composants…", null, null, null, null);
            EnFond(() =>
            {
                Analyse a = demo ? Demo.Creer() : Moteur.Detecter(Dire);
                if (!demo) { Moteur.ChercherMises(a, Dire); a.NouvelleVersion = Veille.NouvelleVersion(); } else Thread.Sleep(2500);
                Cliche avant = demo ? null : Epreuve.EnAttente();   // une installation attendait ce redémarrage
                List<Souci> soucis = avant == null ? new List<Souci>() : Epreuve.Tester(avant);
                Sur(() => { analyse = a; essai = avant; perdus = soucis; });
            }, () => { if (perdus.Count > 0) MontrerSoucis(essai, perdus); else Accueil(); perdus = new List<Souci>(); essai = null; });
        }

        void Accueil()
        {
            var normales = analyse.Mises.Where(m => !m.APart).ToList();
            int n = normales.Count, recents = analyse.Mises.Count(m => m.Recent && !m.Firmware && !m.Retire), f = analyse.Mises.Count - n - recents, p = analyse.Composants.Count(c => c.Etat == Etat.Probleme);
            bool souci = analyse.ErreurWindowsUpdate != "" || analyse.Avertissements.Count > 0 || p > 0;
            var s = new List<string>();
            bool logiciels = normales.Any(m => m.Mode == ModeInstall.Logiciel);
            if (essai != null && Epreuve.Bilan(essai) != "") s.Add(Epreuve.Bilan(essai));
            if (n > 0) s.Add((logiciels ? "Ferme tes jeux et tes logiciels avant." : "Ferme tes jeux avant.") + " L'écran, le son ou le réseau peuvent couper un instant.");
            else if (!souci && recents == 0) s.Add("Aucune mise à jour n'a été trouvée.");
            if (analyse.ErreurWindowsUpdate != "") s.Add(analyse.ErreurWindowsUpdate);
            foreach (var t in analyse.Avertissements) s.Add(t + ".");
            if (p > 0) s.Add(p == 1 ? "1 périphérique ne fonctionne pas correctement." : p + " périphériques ne fonctionnent pas correctement.");
            string etat = Sante.Phrase(analyse.Sante); if (etat != "") s.Add(etat);
            if (recents > 0) s.Add((recents == 1 ? "1 pilote vient de sortir" : recents + " pilotes viennent de sortir") + " : j'attends une semaine, au cas où.");
            if (f > 0) s.Add((f == 1 ? "1 autre est à cocher toi-même" : f + " autres sont à cocher toi-même") + ", dans « Choisir ».");
            if (analyse.NouvelleVersion != "") s.Add("My Drivers " + analyse.NouvelleVersion + " est sortie.");
            Libre(n == 0 && !souci ? 1 : 0);
            pied = n > 0 ? "Installer vaut accord avec les licences." : "";
            colonnes = n > 0 ? Colonnes(normales, -1, null) : Resume();
            string titre = n == 0 ? "Rien à\ninstaller" : (n == 1 ? "1 " : n + " ") + (logiciels ? (n == 1 ? "mise\nà jour" : "mises\nà jour") : (n == 1 ? "pilote" : "pilotes") + "\nà changer");
            Montrer(titre, string.Join("\n", s), n > 0 ? "Tout mettre à jour" : "Voir mon PC", n > 0 ? (Action)(() => MettreAJour(normales)) : Choisir, n > 0 ? "Choisir" : null, Choisir);
        }

        static string Court(string s) { return s.Replace("(R)", "").Replace("(TM)", "").Replace("NVIDIA GeForce", "GeForce").Replace("  ", " ").Trim(); }

        string Changement(MajPilote m, Composant c)
        {
            if (c != null && c.Etat == Etat.Probleme) return m.Version == "" ? c.Detail : "Version " + m.Version;
            if (m.Version == "") return "Nouvelle version";
            if (m.Avant != "") return m.Avant + " vers " + m.Version;
            return c == null || c.Version == "" ? "Version " + m.Version : c.Version + " vers " + m.Version;
        }

        /// <summary>Les quatre places du tableau de bord. enCours : numéro du pilote en train de s'installer, -1 avant de partir.</summary>
        List<Colonne> Colonnes(List<MajPilote> liste, int enCours, List<ResultatMaj> bilan)
        {
            var r = new List<Colonne>();
            int debut = enCours < 0 ? 0 : Math.Max(0, Math.Min(enCours - 1, liste.Count - 4)), place = enCours < 0 && liste.Count > 4 ? 3 : 4;
            for (int i = debut; i < liste.Count && r.Count < place; i++)
            {
                var m = liste[i]; var c = Moteur.Cibles(analyse, m).FirstOrDefault();
                var k = new Colonne { Type = c == null ? m.Source : c.Categorie, Nom = Court(c == null ? m.Titre : c.Nom), Etat = Changement(m, c), Teinte = c != null && c.Etat == Etat.Probleme ? Orange : RoseClair };
                if (bilan != null)
                {
                    var b = i < bilan.Count ? bilan[i] : null;
                    bool fait = b != null && (i < enCours || enCours >= liste.Count);
                    k.Etat = b == null ? (enCours >= liste.Count ? "Pas installé" : "Ensuite") : !fait ? "En cours" : b.Ok ? "Installé" : "Échec";
                    k.Teinte = b == null ? Gris : !fait ? RoseClair : b.Ok ? Vert : Orange;
                }
                r.Add(k);
            }
            if (liste.Count > 4 && enCours < 0) r.Add(new Colonne { Type = "Et aussi", Nom = (liste.Count - 3) + " autres", Etat = "La liste est dans « Choisir »" });
            return r;
        }

        List<Colonne> Resume()
        {
            return analyse.Composants.OrderBy(c => c.Etat == Etat.Probleme ? 0 : c.Etat == Etat.Info ? 2 : 1).Take(4)
                .Select(c => new Colonne { Type = c.Categorie, Nom = Court(c.Nom), Etat = c.Etat == Etat.Info ? c.Version : Moteur.TexteEtat(c), Teinte = Teinte(c) }).ToList();
        }

        static Color Teinte(Composant c) { return c.Etat == Etat.Probleme || c.Etat == Etat.AVerifier ? Orange : c.Etat == Etat.AJour ? Vert : c.Etat == Etat.MiseAJour ? RoseClair : Clair; }

        // ---------------------------------------------------------------- Installation

        void Attendre(string titre, string texte, List<MajPilote> liste, string forcer)
        {
            Libre(0); colonnes = Colonnes(liste, -1, null);
            Montrer(titre, texte, "C'est fait", () => MettreAJour(liste, false), forcer ?? "Plus tard", forcer == null ? (Action)Accueil : () => MettreAJour(liste, true));
        }

        void MettreAJour(List<MajPilote> liste, bool malgreJeu = false)
        {
            if (liste == null || liste.Count == 0) return;
            string jeu = demo || malgreJeu ? "" : Calme.Jeu();
            if (!demo && Calme.SurBatterie()) { Attendre("Branche\nle chargeur", "Une batterie vide au milieu d'une installation peut abîmer Windows. Rien n'a été installé.", liste, null); return; }
            if (jeu != "") { Attendre("Finis\nta partie", "Un jeu est ouvert : " + jeu + ". L'écran ou le son pourrait couper. Rien n'a été installé.", liste, "Installer quand même"); return; }
            Occupe(); installationEnCours = true; Moteur.Arreter = false;
            colonnes = Colonnes(liste, 0, new List<ResultatMaj>()); progres = 0;
            Montrer("Laisse-moi\nconduire", "Création d'un point de restauration…", null, null, null, null);
            Jouer(false);
            bool point = false;
            EnFond(() => point = demo || Moteur.PointDeRestauration(), () =>
            {
                if (!point && MessageBox.Show(this,
                    "Windows n'a pas pu créer de point de restauration (la protection du système est sans doute désactivée).\n\nSans lui, revenir en arrière sera plus compliqué. Installer quand même ?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                { musique.Arreter(); EtatSon(); Accueil(); return; }
                Installer(liste, malgreJeu);
            });
        }

        void Installer(List<MajPilote> liste, bool malgreJeu)
        {
            var soucis = new List<Souci>(); Cliche avant = null;
            var bilan = new List<ResultatMaj>();
            bool redemarrer = false;
            if (liste.Count > 1) Montrer(titre, texte, null, null, "Arrêter après celui-ci", () => { Moteur.Arreter = true; second.Enabled = false; second.Text = "Arrêt après celui-ci"; });
            EnFond(() =>
            {
                Action<string, int> dire = (t, pc) =>
                {
                    var copie = bilan.ToList();
                    Sur(() =>
                    {
                        if (!occupe) return;
                        int i = Math.Max(0, copie.Count - 1);
                        // Le pilote du son s'installe mieux si rien ne joue : on coupe, puis on reprend.
                        bool audio = Moteur.Cibles(analyse, liste[i]).Any(c => c.Categorie == "Son");
                        if (audio && musique.EnLecture) { sonSuspendu = true; musique.Arreter(); EtatSon(); }
                        else if (!audio) ReprendreSon();
                        texte = t + "\nGarde le PC allumé."; progres = pc / 100f; jourVise = 0.3f * pc / 100f;
                        colonnes = Colonnes(liste, i, copie);
                        Rafraichir();
                    });
                };
                if (demo) SimulerInstallation(liste, bilan, dire);
                else
                {
                    try { avant = Epreuve.Photographier(); } catch (Exception) { }
                    redemarrer = Moteur.Installer(liste, bilan, dire, !malgreJeu);
                    if (avant != null && bilan.Any(b => b.Ok))
                        if (redemarrer) try { Epreuve.Garder(avant); } catch (Exception) { }
                        else { dire("Je vérifie que le son, le réseau et le Bluetooth répondent", 100); soucis = Epreuve.Tester(avant); }
                }
            }, () => { second.Enabled = true; ReprendreSon(); Arrivee(liste, bilan, redemarrer); if (soucis.Count > 0) MontrerSoucis(avant, soucis); else if (avant != null && !redemarrer && bilan.Any(b => b.Ok)) { texte += "\n" + Epreuve.Bilan(avant); Rafraichir(); } });
        }

        void ReprendreSon() { if (sonSuspendu) { sonSuspendu = false; Jouer(false); } }

        static void SimulerInstallation(List<MajPilote> liste, List<ResultatMaj> bilan, Action<string, int> dire)
        {
            for (int i = 0; i < liste.Count && !Moteur.Arreter; i++)
            {
                bilan.Add(new ResultatMaj { Titre = liste[i].Titre });
                for (int k = 0; k < 20; k++) { dire((k < 10 ? "Téléchargement" : "Installation") + " (" + (i + 1) + "/" + liste.Count + ") : " + liste[i].Titre, (i * 20 + k) * 100 / (liste.Count * 20)); Thread.Sleep(100); }
                bilan[i].Ok = true;
            }
        }

        void Arrivee(List<MajPilote> liste, List<ResultatMaj> bilan, bool redemarrer)
        {
            int ok = bilan.Count(b => b.Ok), reste = liste.Count - bilan.Count;
            var s = new List<string> { ok + " sur " + liste.Count + (liste.Any(m => m.Mode == ModeInstall.Logiciel) ? (liste.Count > 1 ? " mises à jour installées." : " mise à jour installée.") : liste.Count > 1 ? " pilotes installés." : " pilote installé.") };
            if (reste > 0) s.Add(Moteur.Interrompu != "" ? Moteur.Interrompu : "Arrêté à ta demande.");
            foreach (var b in bilan.Where(b => !b.Ok)) s.Add("Échec : " + b.Titre + ". " + b.Erreur);
            dernierBilan = string.Join("\r\n", s);
            if (redemarrer) s.Insert(1, "Enregistre ton travail, puis redémarre. Rouvre ensuite My Drivers : je vérifierai que tout répond.");
            Libre(ok == liste.Count ? 1 : ok > 0 ? 0.25f : 0);
            colonnes = Colonnes(liste, liste.Count, bilan);
            string titre = ok == liste.Count ? "C'est bon,\ntu peux y aller" : ok > 0 ? "Presque\narrivé" : reste == liste.Count ? "On n'est\npas parti" : "Ça n'a pas\nmarché";
            if (redemarrer) Montrer(titre, string.Join("\n", s), "Redémarrer", Redemarrer, null, null);
            else Montrer(titre, string.Join("\n", s), "Vérifier", Lancer, ok > 0 && Anciens().Any(x => !x.Remis) ? "Revenir en arrière" : null, EcranRetour);
            analyser.Visible = !redemarrer;   // avant le redémarrage, l'analyse verrait encore les anciennes versions
            ActiveControl = aide;             // pas de redémarrage sur un appui involontaire
        }

        void Redemarrer()
        {
            if (demo) { Lancer(); return; }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("shutdown.exe", "/r /t 5") { UseShellExecute = false, CreateNoWindow = true });
        }

        // ---------------------------------------------------------------- Options et retour en arrière

        void Options()
        {
            var m = new ContextMenuStrip { Font = Font };
            if (analyse != null && analyse.NouvelleVersion != "") m.Items.Add("Télécharger My Drivers " + analyse.NouvelleVersion, null, (s, e) => Essayer(() => Moteur.Ouvrir(new Outil { Programme = "explorer.exe", Arguments = "\"" + Veille.Telechargement + "\"" })));
            bool active = !demo && Veille.Active();
            var mois = new ToolStripMenuItem("Chercher des mises à jour chaque mois") { Checked = active, Enabled = !demo };
            mois.Click += (s, e) => Essayer(() =>
            {
                if (active) { Veille.Couper(); return; }
                Veille.Activer();
                MessageBox.Show(this, "C'est réglé. Une fois par mois, My Drivers cherchera tout seul et te préviendra s'il y a du nouveau. Il n'installera rien sans toi.", Text);
            });
            m.Items.Add(mois);
            m.Items.Add(new ToolStripMenuItem("Revenir en arrière…", null, (s, e) => EcranRetour()) { Enabled = Anciens().Count > 0 });
            m.Items.Add(new ToolStripMenuItem("Historique…", null, (s, e) => EcranHistorique()) { Enabled = demo || Historique.Lire().Count > 0 });
            m.Closed += (s, e) => BeginInvoke((Action)(() => m.Dispose()));
            m.Show(options, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
        }

        void Essayer(Action a) { try { a(); } catch (Exception e) { MessageBox.Show(this, Moteur.Message(e), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); } }

        List<Sauvegarde> Anciens() { return demo ? Demo.Anciens() : Retour.Lire(); }

        /// <summary>Un écran avec un titre, une liste qui défile, une note et « Retour ».</summary>
        FlowLayoutPanel Ecran(string titre, string note, params Bouton[] actions)
        {
            while (choix.Controls.Count > 0) choix.Controls[0].Dispose();
            var t = Texte(titre, "Barlow Medium", 34, Decor.Ivoire, 0); t.Location = new Point(P(36), P(18)); choix.Controls.Add(t);
            var bas = P(512) - P(76);
            var liste = Defile(P(40), P(84), P(960), bas - P(84)); choix.Controls.Add(liste);
            var n = Texte(note, "Barlow", 15, Gris, P(560)); n.Location = new Point(P(36), bas + P(30)); choix.Controls.Add(n);
            int x = P(1006);
            foreach (var b in new[] { Lien("Retour", () => { choix.Visible = false; Rafraichir(); }) }.Concat(actions))
            {
                x -= b.Width; b.Location = new Point(x, bas + P(18)); x -= P(12); choix.Controls.Add(b);
            }
            choix.Visible = true; choix.BringToFront();
            Rafraichir();
            return liste;
        }

        Bouton Lien(string texte, Action clic)
        {
            var b = new Bouton(ech, Bouton.Genre.Lien, texte) { ForeColor = Decor.Ivoire };
            b.Click += (o, e) => clic();
            return b;
        }

        /// <summary>Un titre, une phrase et parfois un bouton à droite.</summary>
        void Rangee(FlowLayoutPanel liste, string nom, string texte, Color teinte, Bouton bouton)
        {
            var ligne = new Panel { BackColor = Decor.Bord, Margin = new Padding(0) };
            var n = Texte(nom, "Barlow SemiBold", 17, Decor.Ivoire, P(bouton == null ? 920 : 720)); n.Location = new Point(0, P(6)); ligne.Controls.Add(n);
            var t = Texte(texte, "Barlow", 15, teinte, P(bouton == null ? 920 : 720)); t.Location = new Point(0, P(30)); ligne.Controls.Add(t);
            ligne.Size = new Size(P(930), P(30) + t.PreferredHeight + P(12));
            if (bouton != null) { bouton.AccessibleName = bouton.Text + " : " + nom; bouton.Location = new Point(ligne.Width - bouton.Width - P(6), P(9)); ligne.Controls.Add(bouton); }
            liste.Controls.Add(ligne);
        }

        void EcranRetour()
        {
            var liste = Ecran("Remettre un ancien pilote", "L'ancien pilote est gardé sur ce PC. Internet n'est pas nécessaire.");
            foreach (var x in Anciens())
            {
                var s = x;
                Rangee(liste, Court(s.Nom), (s.Remis ? "Version " + s.Avant + " remise" : (s.Apres == "" ? "Remettre la version " + s.Avant : s.Apres + " vers " + s.Avant)) + ", mise à jour du " + s.Date,
                    s.Remis ? Vert : RoseClair, s.Remis ? null : Lien("Remettre", () => Reculer(s)));
            }
        }

        void EcranSante()
        {
            var liste = Ecran("Santé du PC", "My Drivers regarde, mais ne répare rien tout seul.");
            foreach (var x in analyse.Sante)
            {
                var c = x;
                Rangee(liste, c.Titre, c.Texte, c.Niveau == Niveau.Grave || c.Niveau == Niveau.Attention ? Orange : c.Niveau == Niveau.Bon ? Vert : Gris,
                    c.Outil == null ? null : Lien(c.Outil.Bouton, () => Essayer(() => Moteur.Ouvrir(c.Outil))));
            }
        }

        void EcranHistorique()
        {
            var liste = Ecran("Historique", "Gardé sur ce PC seulement.");
            foreach (var e in demo ? Demo.Histoire() : Historique.Lire()) Rangee(liste, Court(e.Nom), Historique.Phrase(e), e.Ok ? Vert : Orange, null);
        }

        void EcranAide()
        {
            string resume = Aide.Resume(analyse, dernierBilan, demo ? Demo.Histoire() : Historique.Lire());
            var copier = Lien("Copier", null); var fichier = Lien("Enregistrer", () => Enregistrer(resume));
            copier.Click += (s, e) => Essayer(() => { Clipboard.SetText(resume); copier.Text = "Copié"; });
            var liste = Ecran("Besoin d'aide ?", "Rien n'est envoyé tout seul. Ton nom est masqué, relis quand même avant d'envoyer.", copier, fichier);
            liste.Controls.Add(Texte("Copie ce résumé et envoie-le à la personne qui t'aide.", "Barlow", 18, Clair, P(920)));
            liste.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Text = resume, Font = Font, BackColor = Color.FromArgb(16, 27, 31), ForeColor = Clair, BorderStyle = BorderStyle.None, Size = new Size(P(930), P(300)), Margin = new Padding(0, P(14), 0, 0), AccessibleName = "Résumé" });
        }

        // ---------------------------------------------------------------- Après l'installation : tout marche encore ?

        /// <summary>Quelque chose ne répond plus : on propose de remettre les pilotes qui viennent de changer.</summary>
        void MontrerSoucis(Cliche avant, List<Souci> soucis)
        {
            var remedes = demo ? Demo.Anciens().Take(1).ToList() : Epreuve.Remedes(avant, soucis, Retour.Lire());
            Libre(0); colonnes = new List<Colonne>();
            string texte = string.Join("\n", soucis.Select(s => s.Texte)) + "\n" + (remedes.Count > 0 ? "Je peux remettre l'ancien pilote." : "Redémarre le PC. Si ça continue, le bouton « Aide » prépare un résumé à envoyer.");
            Montrer("Ça marchait\nmieux avant", texte, remedes.Count > 0 ? "Revenir en arrière" : "Redémarrer", remedes.Count == 1 ? (Action)(() => Reculer(remedes[0])) : remedes.Count > 0 ? (Action)EcranRetour : Redemarrer, "Laisser comme ça", Lancer);
        }

        void Reculer(Sauvegarde s)
        {
            if (MessageBox.Show(this, "Remettre la version " + s.Avant + " pour « " + Court(s.Nom) + " » ?\n\nL'écran, le son ou le réseau peuvent couper un instant.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Occupe(); installationEnCours = true; colonnes = new List<Colonne>();
            Montrer("Marche\narrière", "Je remets l'ancien pilote. Garde le PC allumé.", null, null, null, null);
            bool redemarrer = false;
            EnFond(() => { if (demo) Thread.Sleep(2000); else redemarrer = Retour.Remettre(s); }, () =>
            {
                Libre(1); colonnes = new List<Colonne> { new Colonne { Type = "Remis", Nom = Court(s.Nom), Etat = "Version " + s.Avant, Teinte = Vert } };
                string texte = "L'ancien pilote est revenu. My Drivers ne reproposera pas cette mise à jour d'office.";
                if (redemarrer) { Montrer("C'est\nremis", texte + "\nRedémarre pour terminer.", "Redémarrer", Redemarrer, null, null); analyser.Visible = false; ActiveControl = aide; }
                else Montrer("C'est\nremis", texte, "Vérifier", Lancer, null, null);
            });
        }

        // ---------------------------------------------------------------- Écran « Choisir » : tout le PC

        Label Texte(string s, string famille, float taille, Color c, int largeur)
        {
            return new Label { Text = s, Font = F(famille, taille), ForeColor = c, BackColor = Decor.Bord, AutoSize = true, MaximumSize = new Size(largeur, 0), Margin = new Padding(0), UseMnemonic = false, UseCompatibleTextRendering = true };
        }

        FlowLayoutPanel Defile(int x, int y, int l, int h)
        {
            var p = new FlowLayoutPanel { Bounds = new Rectangle(x, y, l, h), FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Decor.Bord };
            p.HandleCreated += (s, e) => { try { SetWindowTheme(p.Handle, "DarkMode_Explorer", null); } catch (Exception) { } };
            return p;
        }

        void Choisir()
        {
            while (choix.Controls.Count > 0) choix.Controls[0].Dispose();
            bool rien = analyse.Mises.Count == 0;
            var t = Texte(rien ? "Ton PC" : "Décoche ce que tu ne veux pas", "Barlow Medium", 34, Decor.Ivoire, 0); t.Location = new Point(P(36), P(18)); choix.Controls.Add(t);
            var pc = Texte(analyse.Ordinateur + "\n" + analyse.Windows, "Barlow", 15, Gris, P(330)); pc.Location = new Point(P(690), P(22)); choix.Controls.Add(pc);

            var lignes = new List<Ligne>();
            var bas = P(512) - P(76);
            var installer = new Bouton(ech, Bouton.Genre.Plein, "Installer") { Visible = !rien };
            if (!rien)
            {
                var gauche = Defile(P(40), P(84), P(610), bas - P(84));
                foreach (var m in analyse.Mises)
                {
                    var c = Moteur.Cibles(analyse, m).FirstOrDefault();
                    var l = new Ligne(ech, Court(m.Firmware || c == null ? m.Titre : c.Nom), m.Firmware ? "Firmware : avancé" : m.Retire ? "Retiré par toi" : m.Recent ? "Sorti le " + m.Sortie.Value.ToString("dd/MM") : Changement(m, c), (m.Source == "Catalogue Microsoft" ? "Microsoft" : m.Source) + (m.Taille > 1000000 ? ", " + Moteur.Octets(m.Taille) : ""), !m.APart) { Width = P(588), Tag = m };
                    l.CheckedChanged += (s, e) => installer.Enabled = lignes.Any(x => x.Checked);
                    lignes.Add(l); gauche.Controls.Add(l);
                }
                if (analyse.Mises.Any(m => m.Firmware)) { var n = Texte("Laisse un firmware décoché si tu ne sais pas ce que c'est : une erreur peut bloquer le PC.", "Barlow", 15, Orange, P(580)); n.Margin = new Padding(0, P(12), 0, 0); gauche.Controls.Add(n); }
                installer.Enabled = lignes.Any(x => x.Checked);
                choix.Controls.Add(gauche);
            }
            int large = rien ? P(920) : P(300);
            var droite = Defile(rien ? P(40) : P(690), P(84), large + P(24), bas - P(84));
            foreach (var c in analyse.Composants.Where(c => c.Etat != Etat.MiseAJour))
            {
                droite.Controls.Add(Texte(c.Categorie, "Barlow", 14, Gris, large));
                droite.Controls.Add(Texte(Court(c.Nom), "Barlow SemiBold", 16, Decor.Ivoire, large));
                string v = string.Join(", ", new[] { c.Version, Moteur.TexteDate(c), Moteur.TexteEtat(c) }.Where(x => x != ""));
                if (v != "") droite.Controls.Add(Texte(v, "Barlow", 15, Teinte(c), large));
                droite.Controls[droite.Controls.Count - 1].Margin = new Padding(0, 0, 0, P(12));
            }
            if (analyse.Outils.Count > 0) { var o = Texte("Pour ce qui est « Non vérifié »", "Barlow SemiBold", 17, Orange, large); o.Margin = new Padding(0, P(8), 0, P(8)); droite.Controls.Add(o); }
            foreach (var o in analyse.Outils)
            {
                var outil = o;
                droite.Controls.Add(Texte(o.Titre, "Barlow SemiBold", 16, Decor.Ivoire, large));
                droite.Controls.Add(Texte(o.Explication, "Barlow", 15, Clair, large));
                var b = new Bouton(ech, Bouton.Genre.Lien, o.Bouton) { ForeColor = RoseClair, Margin = new Padding(0, 0, 0, P(8)) };
                b.AccessibleName = o.Bouton + " : " + o.Titre;
                b.Click += (s, e) => { try { Moteur.Ouvrir(outil); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); } };
                droite.Controls.Add(b);
            }
            choix.Controls.Add(droite);

            var retour = new Bouton(ech, Bouton.Genre.Lien, "Retour") { ForeColor = Decor.Ivoire };
            retour.Click += (s, e) => { choix.Visible = false; Rafraichir(); };
            installer.Location = new Point(P(1000) - installer.Width, bas + P(12));
            retour.Location = new Point((rien ? P(1006) : installer.Left - P(18)) - retour.Width, bas + P(18));
            installer.Click += (s, e) => MettreAJour(lignes.Where(x => x.Checked).Select(x => (MajPilote)x.Tag).ToList());
            var accord = Texte(rien ? "" : "Installer vaut accord avec les licences.", "Barlow", 15, Gris, 0); accord.Location = new Point(P(36), bas + P(30)); choix.Controls.Add(accord);
            choix.Controls.Add(retour); choix.Controls.Add(installer);
            choix.Visible = true; choix.BringToFront();
            Rafraichir();
        }

        void Enregistrer(string resume)
        {
            using (var d = new SaveFileDialog { FileName = "Résumé My Drivers.txt", Filter = "Fichier texte|*.txt", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, resume, new UTF8Encoding(true)); }
                catch (Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        // ---------------------------------------------------------------- Images des écrans (MyDrivers.exe --captures dossier), avec la démo

        public void Captures(string dossier)
        {
            Directory.CreateDirectory(dossier);
            var t0 = DateTime.Now; int etape = 0;
            var t = new System.Windows.Forms.Timer { Interval = 100 };
            Action<string> photo = nom => { using (var b = new Bitmap(Width, Height)) { DrawToBitmap(b, new Rectangle(0, 0, Width, Height)); b.Save(Path.Combine(dossier, nom), System.Drawing.Imaging.ImageFormat.Png); } etape++; };
            t.Tick += (s, e) =>
            {
                if ((DateTime.Now - t0).TotalSeconds > 60) Environment.Exit(3);
                if (etape == 0 && occupe && vitesse > 0.5) photo("0-analyse.png");
                else if (etape == 1 && !occupe && !images.Enabled) { photo("1-avant.png"); Choisir(); }
                else if (etape == 2) { photo("2-choisir.png"); EcranRetour(); photo("5-retour.png"); EcranSante(); photo("6-sante.png"); EcranAide(); photo("7-aide.png"); EcranHistorique(); photo("8-historique.png"); etape = 3; choix.Visible = false; actionPrincipale(); }
                else if (etape == 3 && progres > 0.4f) photo("3-pendant.png");
                else if (etape == 4 && !occupe && !images.Enabled) { photo("4-fin.png"); MontrerSoucis(null, new List<Souci> { new Souci { Texte = "Le son ne répond plus (Realtek High Definition Audio)." } }); photo("9-souci.png"); t.Stop(); Close(); }
            };
            t.Start();
        }
    }

    /// <summary>Données fictives pour voir l'interface sans toucher au PC (MyDrivers.exe --demo).</summary>
    public static class Demo
    {
        public static List<Sauvegarde> Anciens()
        {
            return new List<Sauvegarde>
            {
                new Sauvegarde { Id = "1", Nom = "NVIDIA GeForce RTX 3060", Avant = "561.09", Apres = "621.47", Date = "25/12/2026 15:10" },
                new Sauvegarde { Id = "2", Nom = "Intel(R) Wi-Fi 6 AX201", Avant = "22.80.1.1", Apres = "23.170.0.1", Date = "25/12/2026 15:12", Remis = true }
            };
        }

        public static List<Evenement> Histoire()
        {
            return new List<Evenement>
            {
                new Evenement { Date = "25/12/2026 15:12", Nom = "Intel(R) Wi-Fi 6 AX201", Avant = "23.170.0.1", Apres = "22.80.1.1", Resultat = "ancien pilote remis", Ok = true },
                new Evenement { Date = "25/12/2026 15:10", Nom = "NVIDIA GeForce RTX 3060", Avant = "561.09", Apres = "621.47", Resultat = "installé", Ok = true },
                new Evenement { Date = "25/12/2026 15:08", Nom = "VLC media player", Avant = "3.0.20", Apres = "3.0.23", Resultat = "échec : Ferme ce logiciel, puis réessaie." }
            };
        }

        public static Analyse Creer()
        {
            var a = new Analyse { Ordinateur = "PC de démonstration", Windows = "Microsoft Windows 11 Famille (26200)" };
            Action<string, string, string, string, string, Etat, string, string> c = (cat, nom, four, ver, date, etat, detail, id) =>
                a.Composants.Add(new Composant { Categorie = cat, Nom = nom, Fournisseur = four, Version = ver, Date = Moteur.DateWmi(date), Etat = etat, Detail = detail, Ids = new List<string> { id } });
            c("Processeur", "Intel(R) Core(TM) i5-12400F", "", "", "", Etat.Info, "", "");
            c("Carte mère", "Micro-Star International Co., Ltd. B660M (exemple)", "", "", "", Etat.Info, "", "");
            c("BIOS", "American Megatrends International, LLC.", "", "1.50", "20230612", Etat.Info, "", "");
            c("Mémoire", "16 Go (2 barrettes, 3200 MHz)", "", "", "", Etat.Info, "", "");
            c("Disque", "SSD NVMe (931 Go)", "", "", "", Etat.Info, "", "");
            c("Carte graphique", "NVIDIA GeForce RTX 3060", "NVIDIA", "561.09", "20240905", Etat.Rien, "", "GPU");
            c("Réseau", "Intel(R) Wi-Fi 6 AX201", "Intel", "22.80.1.1", "20210920", Etat.Rien, "", "WIFI");
            c("Réseau", "Realtek PCIe GbE Family Controller", "Realtek", "10.50.511.2021", "20210511", Etat.Rien, "", "LAN");
            c("Son", "Realtek High Definition Audio", "Realtek", "6.0.9235.1", "20210915", Etat.Rien, "", "SON");
            c("Chipset et carte mère", "INTEL (23 éléments)", "INTEL", "10.1.18836.8283", "19680718", Etat.Rien, "", "");
            c("Autre", "Contrôleur SM Bus", "", "", "", Etat.Probleme, "Aucun pilote installé", "SMB");
            Action<string, string, string, string, long> f = (titre, source, version, id, taille) =>
                a.Mises.Add(new MajPilote { Titre = titre, Source = source, Version = version, Mode = ModeInstall.Programme, Taille = taille, Ids = new List<string> { id } });
            f("Carte graphique NVIDIA 621.47", "NVIDIA", "621.47", "GPU", 0);
            f("Realtek High Definition Audio 6.0.9900.1", "Catalogue Microsoft", "6.0.9900.1", "SON", 41000000);
            f("Intel Wireless Wi-Fi 23.170.0.1", "Intel", "23.170.0.1", "WIFI", 0);
            a.Mises.Add(new MajPilote { Titre = "INTEL - System - 10.1.42.8", HardwareId = "SMB", Taille = 90000 });
            a.Mises.Add(new MajPilote { Titre = "Exemple - Firmware - 1.60", Classe = "Firmware", Taille = 16000000 });
            a.Mises.Add(new MajPilote { Titre = "Mozilla Firefox", UpdateId = "Mozilla.Firefox", Source = "Logiciel", Mode = ModeInstall.Logiciel, Avant = "144.0", Version = "146.0" });
            a.Mises.Add(new MajPilote { Titre = "Python 3.13", UpdateId = "Python.Python.3.13", Source = "Logiciel", Mode = ModeInstall.Logiciel, Avant = "3.13.1", Version = "3.13.9", ACocher = true });
            a.Sante = new List<Constat>
            {
                Sante.Place("C:", 38L << 30, 931L << 30, true), Sante.Plantages(new List<string> { "0x00000116" }, new DateTime(2026, 12, 18), 0),
                Sante.Disque("SSD NVMe", 0, 7, 0, false), Sante.Chaleur("Carte graphique", 46, 87), Sante.Ram(16600000, 8100000)
            };
            a.AJour.Add("LAN");
            a.Outils = Moteur.OutilsPour("Micro-Star International Co., Ltd.", "MS-7D43", "Micro-Star International Co., Ltd.", "B660M (exemple)", "Intel(R) Core(TM) i5-12400F", a.Composants);
            Moteur.Marquer(a);
            return a;
        }
    }
}
