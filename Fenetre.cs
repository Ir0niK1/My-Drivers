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
[assembly: AssemblyDescription("Updates the drivers and apps of a Windows PC")]
[assembly: AssemblyVersion("2.6.0.0")]
[assembly: AssemblyFileVersion("2.6.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace MesPilotes
{
    static class Programme
    {
        [STAThread]
        static void Main(string[] args)
        {
            int lg = Array.IndexOf(args, "--langue");
            if (lg >= 0 && lg + 1 < args.Length) L.Anglais = args[lg + 1] == "en";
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
            if (args.Contains("--nouvelle")) new Thread(() => Veille.Nettoyer(Application.ExecutablePath)) { IsBackground = true }.Start();
            int p = Array.IndexOf(args, "--captures");
            var f = new Fenetre(p >= 0 || args.Contains("--demo"));
            if (p >= 0 && p + 1 < args.Length) f.Captures(args[p + 1]);
            // Une erreur imprévue s'affiche dans notre style, avec quoi faire, au lieu de la boîte technique de Windows.
            Application.ThreadException += (s, e) => { try { f.Demander(L.T("Un imprévu", "Something unexpected"), Moteur.Message(e.Exception) + L.T("\n\nTu peux continuer. Si ça recommence, le bouton « Aide » prépare un résumé à envoyer.", "\n\nYou can carry on. If it happens again, the “Help” button prepares a summary to send.")); } catch (Exception) { } };
            Application.Run(f);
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
                using (var p = Bouton.Gelule(new RectangleF(1, y, c, c), 5 * ech)) using (var b = new SolidBrush(Decor.Rose)) g.FillPath(b, p);
                using (var s = new Pen(Color.FromArgb(28, 5, 16), 2.4f * ech)) g.DrawLines(s, new[] { new PointF(1 + c * .22f, y + c * .52f), new PointF(1 + c * .43f, y + c * .73f), new PointF(1 + c * .8f, y + c * .28f) });
            }
            else using (var p = Bouton.Gelule(new RectangleF(2, y, c - 1, c - 1), 5 * ech)) using (var s = new Pen(Color.FromArgb(169, 185, 187), 1.6f * ech)) g.DrawPath(s, p);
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
            Orange = Color.FromArgb(255, 178, 122), Rouge = Color.FromArgb(255, 118, 104), Vert = Color.FromArgb(143, 214, 196), EncreJour = Color.FromArgb(11, 32, 40);

        class Colonne { public string Type = "", Nom = "", Etat = ""; public Color Teinte = Gris; }

        float ech; readonly float echFenetre;
        readonly bool demo;
        Decor decor;
        readonly Musique musique = new Musique();
        Toile toile;
        Bitmap trame { get { return toile.Image; } }                       // la fenêtre telle qu'affichée ; les boutons s'en servent comme fond
        readonly System.Windows.Forms.Timer images = new System.Windows.Forms.Timer { Interval = 30 };   // Windows arrondit à 31 ms : 32 images par seconde, régulières
        readonly Bouton principal, second, analyser, aide, sante, details, options, son, page, reduire, agrandir, fermer;
        bool plein;                                  // plein écran
        Rectangle avantPlein;
        bool depuisOptions;                          // « Retour » ramène alors aux options
        Action ecran;                                // refait l'écran ouvert dans « choix »
        Dictionary<MajPilote, bool> coches = new Dictionary<MajPilote, bool>();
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
        /// <summary>Place en plus par rapport au dessin de 1040 x 680, en plein écran.</summary>
        int Extra { get { return ClientSize.Width - P(Decor.L); } }
        int Descente { get { return Math.Max(0, (ClientSize.Height - P(Decor.H)) / 2); } }
        int Y(float px) { return P(px) + Descente; }
        Font F(string famille, float taille) { return Polices.F(famille, taille * ech); }

        public Fenetre(bool demo)
        {
            this.demo = demo;
            using (var g = CreateGraphics()) ech = g.DpiX / 96f;
            var ecran = Screen.PrimaryScreen.WorkingArea;
            ech = Math.Max(0.6f, Math.Min(ech, Math.Min((ecran.Width - 16) / (float)Decor.L, (ecran.Height - 16) / (float)Decor.H)));
            echFenetre = ech; KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterScreen;
            Text = "My Drivers"; BackColor = Decor.Bord; ForeColor = Decor.Ivoire; Font = new Font("Segoe UI", 15 * ech, GraphicsUnit.Pixel);
            ClientSize = new Size(P(Decor.L), P(Decor.H));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
            decor = new Decor(ech, ClientSize.Width, ClientSize.Height);
            toile = new Toile(ClientSize.Width, ClientSize.Height);

            principal = Creer(Bouton.Genre.Plein, L.T("Tout mettre à jour", "Update everything"), () => { if (actionPrincipale != null) actionPrincipale(); });
            second = Creer(Bouton.Genre.Contour, L.T("Choisir", "Choose"), () => { if (actionSeconde != null) actionSeconde(); });
            details = Creer(Bouton.Genre.Contour, L.T("Lire la suite", "Read more"), () => Demander(titre.Replace("\n", " "), texte));
            analyser = Creer(Bouton.Genre.Touche, L.T("Analyser de nouveau", "Scan again"), Lancer, Icone.Analyse);
            aide = Creer(Bouton.Genre.Touche, L.T("Aide", "Help"), EcranAide, Icone.Aide);
            sante = Creer(Bouton.Genre.Touche, L.T("Santé du PC", "PC health"), EcranSante, Icone.Sante);
            options = Creer(Bouton.Genre.Touche, "Options", Options, Icone.Reglages);
            page = Creer(Bouton.Genre.Contour, "Nightcall", () => { Essayer(() => Moteur.Ouvrir(new Outil { Programme = "explorer.exe", Arguments = Musique.PageNightcall })); });
            page.AccessibleName = L.T("Ouvrir la page de Nightcall", "Open the Nightcall page");
            son = Creer(Bouton.Genre.Contour, L.T("Musique", "Music"), Son, Icone.Note);
            reduire = Creer(Bouton.Genre.Reduire, L.T("Réduire", "Minimize"), () => WindowState = FormWindowState.Minimized);
            agrandir = Creer(Bouton.Genre.Agrandir, L.T("Plein écran", "Full screen"), () => PleinEcran(!plein));
            fermer = Creer(Bouton.Genre.Fermer, L.T("Fermer", "Close"), Close);
            choix.Visible = false; choix.BackColor = Decor.Bord; choix.Bounds = new Rectangle(0, P(168), ClientSize.Width, ClientSize.Height - P(168));
            Controls.Add(choix);
            KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.F11 && !(e.KeyCode == Keys.Escape && plein)) return;
                e.Handled = e.SuppressKeyPress = true; PleinEcran(!plein);
            };
            Placer();

            images.Tick += (s, e) => Avancer();
            Shown += (s, e) => { Activate(); if (demo || L.Reglage("Accueil") == "1") Lancer(); else Bienvenue(); };
            Resize += (s, e) => { if (WindowState != FormWindowState.Minimized && IsHandleCreated) { derniere = DateTime.Now; Rafraichir(); } };
            FormClosing += (s, e) =>
            {
                if (occupe && installationEnCours && e.CloseReason == CloseReason.UserClosing)
                {
                    Demander(L.T("Pas tout de suite", "Not yet"), L.T("Une installation est en cours. Attends la fin avant de fermer.", "An installation is running. Wait until it finishes before closing."));
                    e.Cancel = true;
                }
                else { images.Stop(); musique.Arreter(); }
            };
        }

        /// <summary>Passe en plein écran sur l'écran où se trouve la fenêtre, ou revient à sa taille.</summary>
        void PleinEcran(bool oui)
        {
            if (oui == plein) return;
            plein = oui;
            if (oui)
            {
                avantPlein = Bounds; var e = Screen.FromControl(this).Bounds;
                ech = Math.Max(0.6f, Math.Min(echFenetre * 1.8f, Math.Min(e.Width / (float)Decor.L, e.Height / (float)Decor.H)));   // au-delà, les textes deviennent énormes
                Bounds = e;
            }
            else { ech = echFenetre; Bounds = avantPlein; }
            Coins();
            var ancienDecor = decor; var ancienneToile = toile;
            decor = new Decor(ech, ClientSize.Width, ClientSize.Height); toile = new Toile(ClientSize.Width, ClientSize.Height);
            ancienDecor.Dispose(); ancienneToile.Dispose();
            Font = new Font("Segoe UI", 15 * ech, GraphicsUnit.Pixel);
            foreach (Control c in Controls) if (c is Bouton) ((Bouton)c).Echelle = ech;
            agrandir.PleinEcran = plein; agrandir.AccessibleName = plein ? L.T("Quitter le plein écran", "Leave full screen") : L.T("Plein écran", "Full screen");
            choix.Bounds = new Rectangle(0, P(168), ClientSize.Width, ClientSize.Height - P(168));
            details.Visible = principal.Visible && TexteTropLong();
            Placer();
            if (choix.Visible && ecran != null) ecran(); else Rafraichir();
        }

        void Coins() { try { int rond = plein ? 1 : 2; DwmSetWindowAttribute(Handle, 33, ref rond, 4); } catch (Exception) { } }   // coins ronds de Windows 11

        Bouton Creer(Bouton.Genre genre, string texte, Action clic, Icone icone = Icone.Aucune)
        {
            var b = new Bouton(ech, genre, texte, icone) { ForeColor = Decor.Ivoire };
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
            Coins();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0xA3) { PleinEcran(!plein); return; }   // double-clic sur le haut
            base.WndProc(ref m);
            if (m.Msg == 0x84 && (int)m.Result == 1 && !plein)   // tenir la fenêtre par le haut pour la déplacer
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
            bool haut = b == son || b == page || b == reduire || b == agrandir || b == fermer, matin = jour > 0.5f && !choix.Visible;
            if (haut || b == second || b == details) b.ForeColor = matin && haut ? EncreJour : Decor.Ivoire;
            if (b == principal) { b.Teinte = matin ? EncreJour : Decor.Rose; b.Encre = matin ? Color.FromArgb(255, 243, 226) : Color.FromArgb(28, 5, 16); }
        }

        /// <summary>Recompose la fenêtre. scene : seulement la partie où la route défile.</summary>
        void Composer(bool scene)
        {
            var zone = scene ? decor.Scene : new Rectangle(Point.Empty, trame.Size);
            if (scene && choix.Visible) zone.Height = P(168);
            using (var g = Graphics.FromImage(trame))
            {
                g.SetClip(zone);
                decor.Dessiner(g, toile, choix.Visible ? 0 : jour, route, choix.Visible ? 196 : 0);
                if (scene) goto Fini;   // le logo et les textes sont hors de la partie qui bouge
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
                bool nuit = choix.Visible;
                float j = nuit ? 0 : jour;
                using (var b = new SolidBrush(Decor.Mel(Decor.Rose, Color.FromArgb(140, 18, 73), j))) g.DrawString("My Drivers", F("Yellowtail", 38), b, P(38), P(12), StringFormat.GenericTypographic);
                if (!nuit) Textes(g);
                else using (var b = new SolidBrush(Decor.Bord)) g.FillRectangle(b, 0, P(168), ClientSize.Width, ClientSize.Height);
            Fini: ;
            }
            Invalidate(zone, false);
            if (scene) { Update(); foreach (var b in new[] { page, son, reduire, agrandir, fermer }) { b.Invalidate(); b.Update(); } }
        }

        void Textes(Graphics g)
        {
            // L'encre passe du clair au foncé pendant que le jour se lève.
            int force = (int)(255 * Math.Min(1, Math.Abs(jour - 0.5f) * 3));
            Color fort = Color.FromArgb(force, jour < 0.5f ? Decor.Ivoire : EncreJour), doux = Color.FromArgb(force, jour < 0.5f ? Color.FromArgb(214, 224, 222) : Color.FromArgb(23, 51, 59));
            using (var b = new SolidBrush(fort))
            {
                int l = 0;
                foreach (var s in titre.Split('\n')) g.DrawString(s, F("Barlow Medium", 58), b, P(40), Y(92 + 61 * l++), StringFormat.GenericTypographic);
            }
            using (var b = new SolidBrush(doux))
            using (var fmt = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisWord })
            {
                fmt.FormatFlags = StringFormatFlags.LineLimit;
                g.DrawString(texte, F("Barlow", 18), b, new RectangleF(P(40), Y(228), P(450), P(132)), fmt);
            }
            for (int i = 0; i < colonnes.Count; i++)
            {
                var c = colonnes[i]; float pas = P(246) + Extra / 4f, x = P(40) + pas * i, l = pas - P(24);
                Mots(g, c.Type, F("Barlow", 15), Gris, new RectangleF(x, Y(500), l, P(22)));
                Mots(g, c.Nom, F("Barlow SemiBold", 20), Decor.Ivoire, new RectangleF(x, Y(523), l, P(27)));
                Mots(g, c.Etat, F("Barlow", 16), c.Teinte, new RectangleF(x, Y(552), l, P(23)));
            }
            Mots(g, pied, F("Barlow", 15), Gris, new RectangleF(P(40), Y(618), P(400), P(44)));
            if (progres >= 0)
            {
                using (var b = new SolidBrush(Color.FromArgb(38, 54, 59))) g.FillRectangle(b, P(40), Y(645), P(960) + Extra, P(3));
                using (var b = new SolidBrush(Decor.Rose)) g.FillRectangle(b, P(40), Y(645), (P(960) + Extra) * Math.Min(1, progres), P(3));
            }
        }

        bool TexteTropLong()
        {
            using (var g = CreateGraphics()) return g.MeasureString(texte, F("Barlow", 18), P(450), StringFormat.GenericTypographic).Height > P(132);
        }

        protected override void OnPaint(PaintEventArgs e) { toile.Montrer(e.Graphics, e.ClipRectangle); }
        protected override void OnPaintBackground(PaintEventArgs e) { }

        void Placer()
        {
            fermer.Location = new Point(ClientSize.Width - P(16) - fermer.Width, P(13));
            agrandir.Location = new Point(fermer.Left - agrandir.Width, P(13));
            reduire.Location = new Point(agrandir.Left - reduire.Width, P(13));
            son.Location = new Point(reduire.Left - P(12) - son.Width, P(13));
            page.Location = new Point(son.Left - P(8) - page.Width, P(13));
            principal.Location = new Point(P(40) - principal.Marge, Y(372) - principal.Marge);
            int x = principal.Visible ? principal.Right - principal.Marge + P(16) : P(40);
            second.Location = new Point(x, Y(377)); if (second.Visible) x = second.Right + P(12);
            details.Location = new Point(x, Y(377));
            aide.Location = new Point(P(1000) + Extra - aide.Width, Y(618));
            analyser.Location = new Point(aide.Left - P(8) - analyser.Width, Y(618));
            options.Location = new Point(analyser.Left - P(8) - options.Width, Y(618));
            sante.Location = new Point(options.Left - P(8) - sante.Width, Y(618));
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
            options.Text = analyse != null && analyse.NouvelleVersion != "" ? L.T("Nouvelle version", "New version") : "Options";
            Placer(); Rafraichir(); Bouger();
        }

        // ---------------------------------------------------------------- Musique

        void Son()
        {
            if (musique.EnLecture) { musique.Coupee = true; musique.Arreter(); EtatSon(); }
            else if (musique.Fichier != "") Jouer(true);
            else ChoisirMusique();
        }

        bool ChoisirMusique()
        {
            using (var d = new OpenFileDialog { Title = L.T("Choisir la musique de My Drivers", "Choose the music for My Drivers"), Filter = L.T("Musique|*.mp3;*.m4a;*.wav;*.wma;*.flac;*.aac|Tous les fichiers|*.*", "Music|*.mp3;*.m4a;*.wav;*.wma;*.flac;*.aac|All files|*.*"), InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return false;
                musique.Fichier = d.FileName;
                Jouer(true);
                return true;
            }
        }

        void Jouer(bool demande)
        {
            if (demande) musique.Coupee = false;
            if (musique.Coupee || musique.Fichier == "") return;
            bool ok = musique.Jouer();
            EtatSon();
            if (!ok) { if (demande) Demander(L.T("Pas de musique", "No music"), L.T("Le lecteur audio de Windows est introuvable. Installe « Lecteur Windows Media » dans les fonctionnalités facultatives de Windows.", "The Windows audio player is missing. Install “Windows Media Player” from Windows optional features.")); return; }
            var verif = new System.Windows.Forms.Timer { Interval = 3000 };
            verif.Tick += (s, e) =>
            {
                verif.Dispose();
                if (!musique.Refuse()) return;
                musique.Arreter(); EtatSon();
                if (demande) Demander(L.T("Pas de musique", "No music"), L.T("Windows n'arrive pas à lire ce fichier. Essaie un MP3.", "Windows can't play this file. Try an MP3."));
            };
            verif.Start();
        }

        void EtatSon() { son.Text = musique.EnLecture ? L.T("Couper le son", "Mute") : L.T("Musique", "Music"); Placer(); Rafraichir(); }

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
                    Montrer(L.T("On a calé", "We stalled"), L.T("Quelque chose a bloqué : ", "Something went wrong: ") + Moteur.Message(erreur), L.T("Réessayer", "Try again"), Lancer, null, null);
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
            Montrer(L.T("J'allume\nles phares", "Headlights\non"), L.T("Lecture des composants…", "Reading components…"), null, null, null, null);
            EnFond(() =>
            {
                Analyse a = demo ? Demo.Creer() : Moteur.Detecter(Dire);
                if (!demo) { Moteur.ChercherMises(a, Dire); a.NouvelleVersion = Veille.NouvelleVersion(); } else Thread.Sleep(2500);
                Cliche avant = demo ? null : Epreuve.EnAttente();   // une installation attendait ce redémarrage
                List<Souci> soucis = avant == null ? new List<Souci>() : Epreuve.Tester(avant);
                Sur(() => { analyse = a; essai = avant; perdus = soucis; });
            }, () => { if (perdus.Count > 0) MontrerSoucis(essai, perdus); else Accueil(); perdus = new List<Souci>(); essai = null; });
        }

        /// <summary>Premier lancement : ce qui va se passer, avant de lire quoi que ce soit.</summary>
        void Bienvenue()
        {
            Libre(0); colonnes = new List<Colonne>();
            Montrer(L.T("Bienvenue\nà bord", "Welcome\naboard"),
                L.T("My Drivers cherche des mises à jour pour ton PC, surtout chez les fabricants, et regarde sa santé.\nRien ne s'installe sans ton clic.\nSi un nouveau pilote pose problème, l'ancien se remet en un clic tant qu'il est gardé sur le PC.",
                    "My Drivers looks for updates for your PC, mostly from the manufacturers, and checks its health.\nNothing is installed without your click.\nIf a new driver causes trouble, the older one comes back in one click as long as it's kept on the PC."),
                L.T("C'est parti", "Let's go"), () => { L.Regler("Accueil", "1"); Lancer(); }, L.Anglais ? "Français" : "English", () => { ChangerLangue(); Bienvenue(); });
            analyser.Visible = options.Visible = false;
        }

        void ChangerLangue()
        {
            L.Choisir(!L.Anglais);
            details.Text = L.T("Lire la suite", "Read more"); analyser.Text = L.T("Analyser de nouveau", "Scan again"); aide.Text = L.T("Aide", "Help"); sante.Text = L.T("Santé du PC", "PC health");
            reduire.AccessibleName = L.T("Réduire", "Minimize"); fermer.AccessibleName = L.T("Fermer", "Close"); agrandir.AccessibleName = plein ? L.T("Quitter le plein écran", "Leave full screen") : L.T("Plein écran", "Full screen"); page.AccessibleName = L.T("Ouvrir la page de Nightcall", "Open the Nightcall page");
            EtatSon();
        }

        void Accueil()
        {
            var normales = analyse.Mises.Where(m => !m.APart).ToList();
            int n = normales.Count, recents = analyse.Mises.Count(m => m.Recent && !m.Firmware && !m.Retire), f = analyse.Mises.Count - n - recents, p = analyse.Composants.Count(c => c.Etat == Etat.Probleme);
            bool souci = analyse.ErreurWindowsUpdate != "" || analyse.Avertissements.Count > 0 || p > 0;
            var s = new List<string>();
            bool logiciels = normales.Any(m => m.Mode == ModeInstall.Logiciel);
            if (essai != null && Epreuve.Bilan(essai) != "") s.Add(Epreuve.Bilan(essai));
            if (n > 0) s.Add((logiciels ? L.T("Ferme tes jeux et tes logiciels avant.", "Close your games and apps first.") : L.T("Ferme tes jeux avant.", "Close your games first.")) + L.T(" L'écran, le son ou le réseau peuvent couper un instant.", " The screen, sound or network may cut out for a moment."));
            else if (!souci && recents == 0) s.Add(L.T("Aucune mise à jour n'a été trouvée.", "No updates were found."));
            if (analyse.ErreurWindowsUpdate != "") s.Add(analyse.ErreurWindowsUpdate);
            foreach (var t in analyse.Avertissements) s.Add(t + ".");
            if (p > 0) s.Add(p == 1 ? L.T("1 périphérique ne fonctionne pas correctement.", "1 device isn't working properly.") : p + L.T(" périphériques ne fonctionnent pas correctement.", " devices aren't working properly."));
            string etat = Sante.Phrase(analyse.Sante); if (etat != "") s.Add(etat);
            if (recents > 0) s.Add((recents == 1 ? L.T("1 pilote vient de sortir", "1 driver has just come out") : recents + L.T(" pilotes viennent de sortir", " drivers have just come out")) + L.T(" : j'attends une semaine, au cas où.", ": I'm waiting a week, just in case."));
            if (f > 0) s.Add((f == 1 ? L.T("1 autre est à cocher toi-même", "1 more can be ticked by hand") : f + L.T(" autres sont à cocher toi-même", " more can be ticked by hand")) + L.T(", dans « Choisir ».", " in “Choose”."));
            if (analyse.NouvelleVersion != "") s.Add("My Drivers " + analyse.NouvelleVersion + L.T(" est sortie.", " is out."));
            Libre(n == 0 && !souci ? 1 : 0);
            pied = n > 0 ? L.T("Installer vaut accord avec les licences.", "Installing means you accept the licenses.") : "";
            colonnes = n > 0 ? Colonnes(normales, -1, null) : Resume();
            string titre = n == 0 ? L.T("Rien à\ninstaller", "Nothing\nto install") : (n == 1 ? "1 " : n + " ") + (logiciels ? (n == 1 ? L.T("mise\nà jour", "update\nready") : L.T("mises\nà jour", "updates\nready")) : (n == 1 ? L.T("pilote", "driver") : L.T("pilotes", "drivers")) + L.T("\nà changer", "\nto update"));
            Montrer(titre, string.Join("\n", s), n > 0 ? L.T("Tout mettre à jour", "Update everything") : L.T("Voir mon PC", "See my PC"), n > 0 ? (Action)(() => MettreAJour(normales)) : Choisir, n > 0 ? L.T("Choisir", "Choose") : null, Choisir);
        }

        static string Court(string s) { return s.Replace("(R)", "").Replace("(TM)", "").Replace("NVIDIA GeForce", "GeForce").Replace("  ", " ").Trim(); }

        string Changement(MajPilote m, Composant c)
        {
            if (c != null && c.Etat == Etat.Probleme) return m.Version == "" ? c.Detail : "Version " + m.Version;
            if (m.Version == "") return L.T("Nouvelle version", "New version");
            if (m.Avant != "") return m.Avant + L.T(" vers ", " to ") + m.Version;
            string v = m.Appareils.Count > 0 && m.Source != "NVIDIA" ? m.Appareils[0].Version : c == null ? "" : c.Version;
            return v == "" ? "Version " + m.Version : v + L.T(" vers ", " to ") + m.Version;
        }

        /// <summary>Nom du périphérique visé, ou « INTEL (3 éléments) » quand la mise à jour n'en change que quelques-uns.</summary>
        string NomDe(MajPilote m)
        {
            var c = Moteur.Cibles(analyse, m).FirstOrDefault();
            if (c == null) return Court(m.Titre);
            int n = m.Appareils.Count;
            if (n == 0 || c.Membres.Count < 2 || c.Membres.Select(x => x.Nom).Distinct().Count() == 1) return Court(c.Nom);
            return n == 1 ? Court(m.Appareils[0].Nom) : c.Fournisseur + " (" + n + L.T(" éléments)", " items)");
        }

        /// <summary>Les quatre places du tableau de bord. enCours : numéro du pilote en train de s'installer, -1 avant de partir.</summary>
        List<Colonne> Colonnes(List<MajPilote> liste, int enCours, List<ResultatMaj> bilan)
        {
            var r = new List<Colonne>();
            int debut = enCours < 0 ? 0 : Math.Max(0, Math.Min(enCours - 1, liste.Count - 4)), place = enCours < 0 && liste.Count > 4 ? 3 : 4;
            for (int i = debut; i < liste.Count && r.Count < place; i++)
            {
                var m = liste[i]; var c = Moteur.Cibles(analyse, m).FirstOrDefault();
                var k = new Colonne { Type = L.Nom(c == null ? m.Source : c.Categorie), Nom = NomDe(m), Etat = Changement(m, c), Teinte = c != null && c.Etat == Etat.Probleme ? Orange : RoseClair };
                if (bilan != null)
                {
                    var b = i < bilan.Count ? bilan[i] : null;
                    bool fait = b != null && (i < enCours || enCours >= liste.Count);
                    k.Etat = b == null ? (enCours >= liste.Count ? L.T("Pas installé", "Not installed") : m.Pret ? L.T("Téléchargé", "Downloaded") : L.T("Ensuite", "Next")) : !fait ? L.T("En cours", "In progress") : b.Ok ? L.T("Installé", "Installed") : L.T("Échec", "Failed");
                    k.Teinte = b == null ? Gris : !fait ? RoseClair : b.Ok ? Vert : Orange;
                }
                r.Add(k);
            }
            if (liste.Count > 4 && enCours < 0) r.Add(new Colonne { Type = L.T("Et aussi", "And also"), Nom = (liste.Count - 3) + L.T(" autres", " more"), Etat = L.T("La liste est dans « Choisir »", "The list is in “Choose”") });
            return r;
        }

        List<Colonne> Resume()
        {
            return analyse.Composants.OrderBy(c => c.Etat == Etat.Probleme ? 0 : c.Etat == Etat.Info ? 2 : 1).Take(4)
                .Select(c => new Colonne { Type = L.Nom(c.Categorie), Nom = Court(c.Nom), Etat = c.Etat == Etat.Info ? c.Version : Moteur.TexteEtat(c), Teinte = Teinte(c) }).ToList();
        }

        static Color Teinte(Composant c) { return c.Etat == Etat.Probleme || c.Etat == Etat.AVerifier ? Orange : c.Etat == Etat.AJour ? Vert : c.Etat == Etat.MiseAJour ? RoseClair : Clair; }

        // ---------------------------------------------------------------- Installation

        void Attendre(string titre, string texte, List<MajPilote> liste, string forcer)
        {
            Libre(0); colonnes = Colonnes(liste, -1, null);
            Montrer(titre, texte, L.T("C'est fait", "Done"), () => MettreAJour(liste, false), forcer ?? L.T("Plus tard", "Later"), forcer == null ? (Action)Accueil : () => MettreAJour(liste, true));
        }

        void MettreAJour(List<MajPilote> liste, bool malgreJeu = false)
        {
            if (liste == null || liste.Count == 0) return;
            string jeu = demo || malgreJeu ? "" : Calme.Jeu();
            if (!demo && Calme.SurBatterie()) { Attendre(L.T("Branche\nle chargeur", "Plug in\nthe charger"), L.T("Une batterie vide au milieu d'une installation peut abîmer Windows. Rien n'a été installé.", "Running out of battery during an installation can damage Windows. Nothing was installed."), liste, null); return; }
            if (jeu != "") { Attendre(L.T("Finis\nta partie", "Finish\nyour game"), L.T("Un jeu est ouvert : ", "A game is open: ") + jeu + L.T(". L'écran ou le son pourrait couper. Rien n'a été installé.", ". The screen or sound could cut out. Nothing was installed."), liste, L.T("Installer quand même", "Install anyway")); return; }
            Occupe(); installationEnCours = true; Moteur.Arreter = false;
            colonnes = Colonnes(liste, 0, new List<ResultatMaj>()); progres = 0;
            Montrer(L.T("Laisse-moi\nconduire", "Let me\ndrive"), L.T("Création d'un point de restauration…", "Creating a restore point…"), null, null, null, null);
            Jouer(false);
            bool point = false;
            EnFond(() => point = demo || Moteur.PointDeRestauration(), () =>
            {
                if (!point && !Demander(L.T("Continuer sans filet ?", "Go without a safety net?"),
                    L.T("Windows n'a pas pu créer de point de restauration (la protection du système est sans doute désactivée).\n\nLes anciens pilotes sont quand même gardés quand c'est possible, mais revenir en arrière peut être plus compliqué.", "Windows couldn't create a restore point (System Protection is probably off).\n\nOlder drivers are still kept when possible, but going back may be harder."),
                    L.T("Installer", "Install"), L.T("Annuler", "Cancel")))
                { musique.Arreter(); EtatSon(); Accueil(); return; }
                Installer(liste, malgreJeu);
            });
        }

        void Installer(List<MajPilote> liste, bool malgreJeu)
        {
            var soucis = new List<Souci>(); Cliche avant = null;
            var bilan = new List<ResultatMaj>();
            bool redemarrer = false;
            if (liste.Count > 1) Montrer(titre, texte, null, null, L.T("Arrêter après celui-ci", "Stop after this one"), () => { Moteur.Arreter = true; second.Enabled = false; second.Text = L.T("Arrêt après celui-ci", "Stopping after this one"); });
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
                        texte = t + L.T("\nGarde le PC allumé.", "\nKeep the PC on."); progres = pc / 100f; jourVise = 0.3f * pc / 100f;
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
                        else { dire(L.T("Je vérifie que le son, le réseau et le Bluetooth répondent", "Checking that sound, network and Bluetooth still respond"), 100); soucis = Epreuve.Tester(avant); }
                }
            }, () => { second.Enabled = true; ReprendreSon(); Arrivee(liste, bilan, redemarrer); if (soucis.Count > 0) MontrerSoucis(avant, soucis); else if (avant != null && !redemarrer && bilan.Any(b => b.Ok)) { texte += "\n" + Epreuve.Bilan(avant); Rafraichir(); } });
        }

        void ReprendreSon() { if (sonSuspendu) { sonSuspendu = false; Jouer(false); } }

        static void SimulerInstallation(List<MajPilote> liste, List<ResultatMaj> bilan, Action<string, int> dire)
        {
            for (int i = 0; i < liste.Count && !Moteur.Arreter; i++)
            {
                bilan.Add(new ResultatMaj { Titre = liste[i].Titre });
                for (int k = 0; k < 20; k++) { dire((k < 10 ? L.T("Téléchargement", "Downloading") : L.T("Installation", "Installing")) + " (" + (i + 1) + "/" + liste.Count + ") : " + liste[i].Titre, (i * 20 + k) * 100 / (liste.Count * 20)); Thread.Sleep(100); }
                bilan[i].Ok = true;
            }
        }

        void Arrivee(List<MajPilote> liste, List<ResultatMaj> bilan, bool redemarrer)
        {
            if (!demo) Moteur.Actualiser(analyse, bilan);
            int ok = bilan.Count(b => b.Ok), reste = liste.Count - bilan.Count;
            var s = new List<string> { ok + L.T(" sur ", " of ") + liste.Count + (liste.Any(m => m.Mode == ModeInstall.Logiciel) ? (liste.Count > 1 ? L.T(" mises à jour installées.", " updates installed.") : L.T(" mise à jour installée.", " update installed.")) : liste.Count > 1 ? L.T(" pilotes installés.", " drivers installed.") : L.T(" pilote installé.", " driver installed.")) };
            if (reste > 0) s.Add(Moteur.Interrompu != "" ? Moteur.Interrompu : L.T("Arrêté à ta demande.", "Stopped at your request."));
            foreach (var b in bilan.Where(b => !b.Ok)) s.Add(L.T("Échec : ", "Failed: ") + b.Titre + ". " + b.Erreur);
            dernierBilan = string.Join("\r\n", s);
            if (redemarrer) s.Insert(1, L.T("Enregistre ton travail, puis redémarre. Rouvre ensuite My Drivers : je vérifierai que tout répond.", "Save your work, then restart. Open My Drivers again afterwards: I'll check that everything responds."));
            Libre(ok == liste.Count ? 1 : ok > 0 ? 0.25f : 0);
            colonnes = Colonnes(liste, liste.Count, bilan);
            string titre = ok == liste.Count ? L.T("C'est bon,\ntu peux y aller", "All set,\noff you go") : ok > 0 ? L.T("Presque\narrivé", "Almost\nthere") : reste == liste.Count ? L.T("On n'est\npas parti", "We didn't\nset off") : L.T("Ça n'a pas\nmarché", "That didn't\nwork");
            if (redemarrer) Montrer(titre, string.Join("\n", s), L.T("Redémarrer", "Restart"), Redemarrer, null, null);
            else Montrer(titre, string.Join("\n", s), L.T("Vérifier", "Check"), Lancer, ok > 0 && Anciens().Any(x => !x.Remis) ? L.T("Revenir en arrière", "Go back") : null, EcranRetour);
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
            depuisOptions = false; ecran = Options;
            var liste = Ecran("Options", "My Drivers " + Veille.Version);
            if (analyse != null && analyse.NouvelleVersion != "")
                Rangee(liste, "My Drivers " + analyse.NouvelleVersion + L.T(" est sortie", " is out"), L.T("My Drivers la télécharge, prend la place de l'ancienne et se rouvre.", "My Drivers downloads it, replaces the old one and reopens."), RoseClair,
                    Lien(L.T("Mettre à jour", "Update"), Renouveler));
            var mois = new Bascule(ech, !demo && Veille.Active()) { Enabled = !demo };
            mois.Click += (s, e) => { Essayer(() => { if (mois.Checked) Veille.Activer(); else Veille.Couper(); }); mois.Checked = Veille.Active(); };
            Rangee(liste, L.T("Chercher tout seul chaque mois", "Look by itself every month"), L.T("Windows te prévient s'il y a du nouveau. Rien ne s'installe sans toi.", "Windows tells you if there's anything new. Nothing is installed without you."), Clair, mois);
            var ecranPlein = new Bascule(ech, plein);
            ecranPlein.Click += (s, e) => BeginInvoke((Action)(() => PleinEcran(!plein)));
            Rangee(liste, L.T("Plein écran", "Full screen"), L.T("Aussi avec la touche F11 ou un double-clic en haut de la fenêtre.", "Also with F11 or a double-click at the top of the window."), Clair, ecranPlein);
            Rangee(liste, L.T("Musique", "Music"), musique.Fichier == "" ? L.T("Aucun fichier choisi. Elle se lance pendant les mises à jour.", "No file chosen. It plays during updates.") : Path.GetFileNameWithoutExtension(musique.Fichier), Clair,
                Lien(L.T("Choisir un fichier", "Choose a file"), () => { if (ChoisirMusique()) Options(); }));
            Rangee(liste, L.T("Langue", "Language"), L.T("My Drivers est en français.", "My Drivers is in English."), Clair, Lien(L.Anglais ? "Français" : "English", () => { ChangerLangue(); Fermer(); Lancer(); }));
            if (Anciens().Count > 0) Rangee(liste, L.T("Revenir en arrière", "Go back"), L.T("Remettre un ancien pilote gardé sur ce PC.", "Restore an older driver kept on this PC."), Clair, Lien(L.T("Voir", "View"), () => { depuisOptions = true; EcranRetour(); }));
            if (demo || Historique.Lire().Count > 0) Rangee(liste, L.T("Historique", "History"), L.T("Tout ce que My Drivers a installé ou remis.", "Everything My Drivers has installed or restored."), Clair, Lien(L.T("Voir", "View"), () => { depuisOptions = true; EcranHistorique(); }));
        }

        void Renouveler()
        {
            string version = analyse.NouvelleVersion;
            Fermer(); Occupe(); installationEnCours = true; colonnes = new List<Colonne>(); progres = 0;
            Montrer(L.T("Je change\nde voiture", "Switching\ncars"), L.T("Téléchargement de My Drivers ", "Downloading My Drivers ") + version, null, null, null, null);
            string echec = "";
            EnFond(() =>
            {
                if (demo) { Thread.Sleep(2000); return; }
                try { Veille.Renouveler(version, (r, t) => Sur(() => { if (t > 0) progres = (float)r / t; Rafraichir(); })); } catch (Exception e) { echec = Moteur.Message(e); }
            }, () =>
            {
                Libre(0);
                if (echec == "" && !demo) { Close(); return; }   // la nouvelle version est déjà ouverte
                Accueil();
                if (echec != "") Demander(L.T("My Drivers n'a pas changé", "My Drivers hasn't changed"), echec);
            });
        }

        /// <summary>Un message, ou une question quand « non » est donné.</summary>
        public bool Demander(string titre, string texte, string oui = null, string non = null) { return Boite.Montrer(this, echFenetre, titre, texte, oui ?? L.T("D'accord", "OK"), non); }

        void Essayer(Action a) { try { a(); } catch (Exception e) { Demander(L.T("Ça n'a pas marché", "That didn't work"), Moteur.Message(e)); } }

        List<Sauvegarde> Anciens() { return demo ? Demo.Anciens() : Retour.Lire(); }

        /// <summary>Un écran avec un titre, une liste qui défile, une note et « Retour ».</summary>
        FlowLayoutPanel Ecran(string titre, string note, params Bouton[] actions)
        {
            while (choix.Controls.Count > 0) choix.Controls[0].Dispose();
            var t = Texte(titre, "Barlow Medium", 34, Decor.Ivoire, 0); t.Location = new Point(P(36), P(18)); choix.Controls.Add(t);
            var bas = choix.Height - P(76);
            var liste = Defile(P(40), P(84), P(960) + Extra, bas - P(84)); choix.Controls.Add(liste);
            var n = Texte(note, "Barlow", 15, Gris, P(560)); n.Location = new Point(P(36), bas + P(30)); choix.Controls.Add(n);
            int x = P(1000) + Extra;
            foreach (var b in new[] { Lien(L.T("Retour", "Back"), depuisOptions ? (Action)Options : Fermer, Icone.Retour) }.Concat(actions))
            {
                x -= b.Width; b.Location = new Point(x, bas + P(16)); x -= P(10); choix.Controls.Add(b);
            }
            choix.Visible = true; choix.BringToFront();
            Rafraichir();
            return liste;
        }

        void Fermer() { choix.Visible = false; ecran = null; depuisOptions = false; coches.Clear(); Rafraichir(); }

        Bouton Lien(string texte, Action clic, Icone icone = Icone.Aucune)
        {
            var b = new Bouton(ech, Bouton.Genre.Contour, texte, icone) { ForeColor = Decor.Ivoire };
            if (clic != null) b.Click += (o, e) => clic();
            return b;
        }

        /// <summary>Un titre, une phrase et parfois une commande à droite, dans une carte.</summary>
        void Rangee(FlowLayoutPanel liste, string nom, string texte, Color teinte, Control commande)
        {
            var ligne = new Carte(ech) { Margin = new Padding(0, 0, 0, P(10)), Trait = teinte == Clair ? Color.Empty : teinte, Width = P(930) + Extra };
            int large = ligne.Width - P(44) - (commande == null ? 0 : commande.Width + P(24));
            var n = Texte(nom, "Barlow SemiBold", 17, Decor.Ivoire, large); n.BackColor = Carte.Fond; n.Location = new Point(P(20), P(13)); ligne.Controls.Add(n);
            var t = Texte(texte, "Barlow", 15, teinte == Clair ? Clair : teinte, large); t.BackColor = Carte.Fond; t.Location = new Point(P(20), P(13) + n.PreferredHeight + P(2)); ligne.Controls.Add(t);
            ligne.Height = t.Top + t.PreferredHeight + P(13);
            if (commande != null) { commande.BackColor = Carte.Fond; commande.AccessibleName = (commande.Text == "" ? "" : commande.Text + L.T(" : ", ": ")) + nom; commande.Location = new Point(ligne.Width - commande.Width - P(16), (ligne.Height - commande.Height) / 2); ligne.Controls.Add(commande); }
            liste.Controls.Add(ligne);
        }

        void EcranRetour()
        {
            ecran = EcranRetour;
            var liste = Ecran(L.T("Remettre un ancien pilote", "Restore an older driver"), L.T("L'ancien pilote est gardé sur ce PC. Internet n'est pas nécessaire.", "The older driver is kept on this PC. No internet needed."));
            foreach (var x in Anciens())
            {
                var s = x;
                Rangee(liste, Court(s.Nom), (s.Remis ? "Version " + s.Avant + L.T(" remise", " restored") : (s.Apres == "" ? L.T("Remettre la version ", "Restore version ") + s.Avant : s.Apres + L.T(" vers ", " to ") + s.Avant)) + L.T(", mise à jour du ", ", updated on ") + s.Date,
                    s.Remis ? Vert : RoseClair, s.Remis ? null : Lien(L.T("Remettre", "Restore"), () => Reculer(s)));
            }
        }

        void EcranSante()
        {
            ecran = EcranSante;
            int soucis = analyse.Sante.Count(c => c.Niveau == Niveau.Grave || c.Niveau == Niveau.Attention);
            var liste = Ecran(soucis == 0 ? L.T("Tout roule", "All good") : soucis == 1 ? L.T("1 point à regarder", "1 thing to look at") : soucis + L.T(" points à regarder", " things to look at"), L.T("My Drivers regarde, mais ne répare rien tout seul.", "My Drivers looks, but doesn't fix anything by itself."));
            liste.FlowDirection = FlowDirection.LeftToRight; liste.WrapContents = true;
            int parLigne = liste.Width / ech > 1080 ? 3 : 2, large = (liste.Width - P(26)) / parLigne - P(14);
            var cartes = analyse.Sante.Select(x =>
            {
                var c = x;
                return new Cadran(ech, c, c.Niveau == Niveau.Grave ? Rouge : c.Niveau == Niveau.Attention ? Orange : c.Niveau == Niveau.Bon ? Vert : Gris, large,
                    c.Outil == null ? null : Lien(c.Outil.Bouton, () => Essayer(() => Moteur.Ouvrir(c.Outil))));
            }).ToList();
            for (int i = 0; i < cartes.Count; i += parLigne) { int h = cartes.Skip(i).Take(parLigne).Max(c => c.Height); foreach (var c in cartes.Skip(i).Take(parLigne)) c.Height = h; }
            liste.Controls.AddRange(cartes.ToArray());
        }

        void EcranHistorique()
        {
            ecran = EcranHistorique;
            var liste = Ecran(L.T("Historique", "History"), L.T("Gardé sur ce PC seulement.", "Kept on this PC only."));
            foreach (var e in demo ? Demo.Histoire() : Historique.Lire()) Rangee(liste, Court(e.Nom), Historique.Phrase(e), e.Ok ? Vert : Orange, null);
        }

        void EcranAide()
        {
            ecran = EcranAide;
            string resume = Aide.Resume(analyse, dernierBilan, demo ? Demo.Histoire() : Historique.Lire());
            var copier = Lien(L.T("Copier", "Copy"), null); var fichier = Lien(L.T("Enregistrer", "Save"), () => Enregistrer(resume));
            copier.Click += (s, e) => Essayer(() => { Clipboard.SetText(resume); copier.Text = L.T("Copié", "Copied"); });
            var liste = Ecran(L.T("Besoin d'aide ?", "Need help?"), L.T("Rien n'est envoyé tout seul. Ton nom est masqué, relis quand même avant d'envoyer.", "Nothing is sent by itself. Your name is hidden, but read it through before sending."), copier, fichier);
            liste.Controls.Add(Texte(L.T("Copie ce résumé et envoie-le à la personne qui t'aide.", "Copy this summary and send it to the person helping you."), "Barlow", 18, Clair, P(920)));
            liste.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Text = resume, Font = Font, BackColor = Color.FromArgb(16, 27, 31), ForeColor = Clair, BorderStyle = BorderStyle.None, Size = new Size(P(930) + Extra, choix.Height - P(212)), Margin = new Padding(0, P(14), 0, 0), AccessibleName = L.T("Résumé", "Summary") });
        }

        // ---------------------------------------------------------------- Après l'installation : tout marche encore ?

        /// <summary>Quelque chose ne répond plus : on propose de remettre les pilotes qui viennent de changer.</summary>
        void MontrerSoucis(Cliche avant, List<Souci> soucis)
        {
            var remedes = demo ? Demo.Anciens().Take(1).ToList() : Epreuve.Remedes(avant, soucis, Retour.Lire());
            Libre(0); colonnes = new List<Colonne>();
            string texte = string.Join("\n", soucis.Select(s => s.Texte)) + "\n" + (remedes.Count > 0 ? L.T("Je peux remettre l'ancien pilote.", "I can restore the older driver.") : L.T("Redémarre le PC. Si ça continue, le bouton « Aide » prépare un résumé à envoyer.", "Restart the PC. If it keeps happening, the “Help” button prepares a summary to send."));
            Montrer(L.T("Ça marchait\nmieux avant", "It worked\nbetter before"), texte, remedes.Count > 0 ? L.T("Revenir en arrière", "Go back") : L.T("Redémarrer", "Restart"), remedes.Count == 1 ? (Action)(() => Reculer(remedes[0])) : remedes.Count > 0 ? (Action)EcranRetour : Redemarrer, L.T("Laisser comme ça", "Leave it"), Lancer);
        }

        void Reculer(Sauvegarde s)
        {
            if (!Demander(L.T("Remettre l'ancien pilote ?", "Restore the older driver?"), Court(s.Nom) + L.T(" : version ", ": version ") + s.Avant + L.T(".\n\nL'écran, le son ou le réseau peuvent couper un instant.", ".\n\nThe screen, sound or network may cut out for a moment."), L.T("Remettre", "Restore"), L.T("Annuler", "Cancel"))) return;
            Occupe(); installationEnCours = true; colonnes = new List<Colonne>();
            Montrer(L.T("Marche\narrière", "Going\nback"), L.T("Je remets l'ancien pilote. Garde le PC allumé.", "Restoring the older driver. Keep the PC on."), null, null, null, null);
            bool redemarrer = false;
            EnFond(() => { if (demo) Thread.Sleep(2000); else redemarrer = Retour.Remettre(s); }, () =>
            {
                Libre(1); colonnes = new List<Colonne> { new Colonne { Type = L.T("Remis", "Restored"), Nom = Court(s.Nom), Etat = "Version " + s.Avant, Teinte = Vert } };
                string texte = L.T("L'ancien pilote est revenu. My Drivers ne reproposera pas cette mise à jour d'office.", "The older driver is back. My Drivers won't install that update by default again.");
                if (redemarrer) { Montrer(L.T("C'est\nremis", "It's\nback"), texte + L.T("\nRedémarre pour terminer.", "\nRestart to finish."), L.T("Redémarrer", "Restart"), Redemarrer, null, null); analyser.Visible = false; ActiveControl = aide; }
                else Montrer(L.T("C'est\nremis", "It's\nback"), texte, L.T("Vérifier", "Check"), Lancer, null, null);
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
            ecran = Choisir;
            while (choix.Controls.Count > 0) choix.Controls[0].Dispose();
            bool rien = analyse.Mises.Count == 0;
            var t = Texte(rien ? L.T("Ton PC", "Your PC") : L.T("Décoche ce que tu ne veux pas", "Untick what you don't want"), "Barlow Medium", 34, Decor.Ivoire, 0); t.Location = new Point(P(36), P(18)); choix.Controls.Add(t);
            int part = Extra * 3 / 5;   // la liste prend la plus grande part de la place en plus
            var pc = Texte(analyse.Ordinateur + "\n" + analyse.Windows, "Barlow", 15, Gris, P(330)); pc.Location = new Point(P(690) + part, P(22)); choix.Controls.Add(pc);

            var lignes = new List<Ligne>();
            var bas = choix.Height - P(76);
            var installer = new Bouton(ech, Bouton.Genre.Plein, L.T("Installer", "Install")) { Visible = !rien };
            if (!rien)
            {
                var gauche = Defile(P(40), P(84), P(610) + part, bas - P(84));
                foreach (var m in analyse.Mises)
                {
                    var c = Moteur.Cibles(analyse, m).FirstOrDefault();
                    bool coche; if (!coches.TryGetValue(m, out coche)) coche = !m.APart;
                    var l = new Ligne(ech, m.Firmware ? m.Titre : NomDe(m), m.Firmware ? L.T("Firmware : avancé", "Firmware: advanced") : m.Retire ? L.T("Retiré par toi", "Removed by you") : m.Bloque != "" ? L.T("A déjà échoué", "Failed before") : m.Recent ? L.T("Sorti le ", "Released ") + m.Sortie.Value.ToString(L.T("dd/MM", "d MMM"), System.Globalization.CultureInfo.InvariantCulture) : Changement(m, c), (m.Source == "Catalogue Microsoft" ? "Microsoft" : L.Nom(m.Source)) + (m.Taille > 1000000 ? ", " + Moteur.Octets(m.Taille) : ""), coche) { Width = P(588) + part, Tag = m };
                    l.CheckedChanged += (s, e) => { coches[(MajPilote)((Ligne)s).Tag] = ((Ligne)s).Checked; };
                    l.CheckedChanged += (s, e) => installer.Enabled = lignes.Any(x => x.Checked);
                    lignes.Add(l); gauche.Controls.Add(l);
                }
                if (analyse.Mises.Any(m => m.Firmware)) { var n = Texte(L.T("Laisse un firmware décoché si tu ne sais pas ce que c'est : une erreur peut bloquer le PC.", "Leave firmware unticked if you don't know what it is: a mistake can stop the PC from working."), "Barlow", 15, Orange, P(580)); n.Margin = new Padding(0, P(12), 0, 0); gauche.Controls.Add(n); }
                installer.Enabled = lignes.Any(x => x.Checked);
                choix.Controls.Add(gauche);
            }
            int large = rien ? P(920) + Extra : P(300) + Extra - part;
            var droite = Defile(rien ? P(40) : P(690) + part, P(84), large + P(24), bas - P(84));
            foreach (var c in analyse.Composants.Where(c => c.Etat != Etat.MiseAJour))
            {
                droite.Controls.Add(Texte(L.Nom(c.Categorie), "Barlow", 14, Gris, large));
                droite.Controls.Add(Texte(Court(c.Nom), "Barlow SemiBold", 16, Decor.Ivoire, large));
                string v = string.Join(", ", new[] { c.Version, Moteur.TexteDate(c), Moteur.TexteEtat(c) }.Where(x => x != ""));
                if (v != "") droite.Controls.Add(Texte(v, "Barlow", 15, Teinte(c), large));
                droite.Controls[droite.Controls.Count - 1].Margin = new Padding(0, 0, 0, P(12));
            }
            if (analyse.Outils.Count > 0) { var o = Texte(L.T("Pour ce qui est « Non vérifié »", "For anything “Not checked”"), "Barlow SemiBold", 17, Orange, large); o.Margin = new Padding(0, P(8), 0, P(8)); droite.Controls.Add(o); }
            foreach (var o in analyse.Outils)
            {
                var outil = o;
                droite.Controls.Add(Texte(o.Titre, "Barlow SemiBold", 16, Decor.Ivoire, large));
                droite.Controls.Add(Texte(o.Explication, "Barlow", 15, Clair, large));
                var b = new Bouton(ech, Bouton.Genre.Contour, o.Bouton) { ForeColor = RoseClair, Margin = new Padding(0, 0, 0, P(8)) };
                b.AccessibleName = o.Bouton + L.T(" : ", ": ") + o.Titre;
                b.Click += (s, e) => { Essayer(() => Moteur.Ouvrir(outil)); };
                droite.Controls.Add(b);
            }
            choix.Controls.Add(droite);

            var retour = new Bouton(ech, Bouton.Genre.Contour, L.T("Retour", "Back"), Icone.Retour) { ForeColor = Decor.Ivoire };
            retour.Click += (s, e) => Fermer();
            installer.Location = new Point(P(1000) + Extra + installer.Marge - installer.Width, bas + P(11) - installer.Marge);
            retour.Location = new Point((rien ? P(1000) + Extra : installer.Left + installer.Marge - P(12)) - retour.Width, bas + P(16));
            installer.Click += (s, e) => MettreAJour(lignes.Where(x => x.Checked).Select(x => (MajPilote)x.Tag).ToList());
            var accord = Texte(rien ? "" : L.T("Installer vaut accord avec les licences.", "Installing means you accept the licenses."), "Barlow", 15, Gris, 0); accord.Location = new Point(P(36), bas + P(30)); choix.Controls.Add(accord);
            choix.Controls.Add(retour); choix.Controls.Add(installer);
            choix.Visible = true; choix.BringToFront();
            Rafraichir();
        }

        void Enregistrer(string resume)
        {
            using (var d = new SaveFileDialog { FileName = L.T("Résumé My Drivers.txt", "My Drivers summary.txt"), Filter = L.T("Fichier texte|*.txt", "Text file|*.txt"), InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, resume, new UTF8Encoding(true)); }
                catch (Exception e) { Demander(L.T("Ça n'a pas marché", "That didn't work"), e.Message); }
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
                else if (etape == 2) { photo("2-choisir.png"); EcranRetour(); photo("5-retour.png"); EcranSante(); photo("6-sante.png"); EcranAide(); photo("7-aide.png"); Options(); photo("13-options.png"); using (var q = new Boite(ech, L.T("Remettre l'ancien pilote ?", "Restore the older driver?"), L.T("GeForce RTX 3060 : version 561.09.\n\nL'écran, le son ou le réseau peuvent couper un instant.", "GeForce RTX 3060: version 561.09.\n\nThe screen, sound or network may cut out for a moment."), L.T("Remettre", "Restore"), L.T("Annuler", "Cancel"))) { q.Show(this); using (var b = new Bitmap(q.Width, q.Height)) { q.DrawToBitmap(b, new Rectangle(0, 0, q.Width, q.Height)); b.Save(Path.Combine(dossier, "14-question.png"), System.Drawing.Imaging.ImageFormat.Png); } } EcranHistorique(); photo("8-historique.png"); Choisir(); PleinEcran(true); photo("11-plein-choisir.png"); PleinEcran(false); etape = 3; choix.Visible = false; actionPrincipale(); }
                else if (etape == 3 && progres > 0.4f) photo("3-pendant.png");
                else if (etape == 4 && !occupe && !images.Enabled) { photo("4-fin.png"); MontrerSoucis(null, new List<Souci> { new Souci { Texte = L.T("Le son ne répond plus (Realtek High Definition Audio).", "Sound no longer responds (Realtek High Definition Audio).") } }); photo("9-souci.png"); Bienvenue(); photo("10-bienvenue.png"); PleinEcran(true); photo("12-plein.png"); t.Stop(); Close(); }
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
                new Sauvegarde { Id = "1", Nom = "NVIDIA GeForce RTX 3060", Avant = "561.09", Apres = "621.47", Date = L.Heure(new DateTime(2026, 12, 25, 15, 10, 0)) },
                new Sauvegarde { Id = "2", Nom = "Intel(R) Wi-Fi 6 AX201", Avant = "22.80.1.1", Apres = "23.170.0.1", Date = L.Heure(new DateTime(2026, 12, 25, 15, 12, 0)), Remis = true }
            };
        }

        public static List<Evenement> Histoire()
        {
            return new List<Evenement>
            {
                new Evenement { Date = L.Heure(new DateTime(2026, 12, 25, 15, 12, 0)), Nom = "Intel(R) Wi-Fi 6 AX201", Avant = "23.170.0.1", Apres = "22.80.1.1", Resultat = L.T("ancien pilote remis", "older driver restored"), Ok = true },
                new Evenement { Date = L.Heure(new DateTime(2026, 12, 25, 15, 10, 0)), Nom = "NVIDIA GeForce RTX 3060", Avant = "561.09", Apres = "621.47", Resultat = L.T("installé", "installed"), Ok = true },
                new Evenement { Date = L.Heure(new DateTime(2026, 12, 25, 15, 8, 0)), Nom = "VLC media player", Avant = "3.0.20", Apres = "3.0.23", Resultat = L.T("échec : Ferme ce logiciel, puis réessaie.", "failed: Close this app, then try again.") }
            };
        }

        public static Analyse Creer()
        {
            var a = new Analyse { Ordinateur = L.T("PC de démonstration", "Demo PC"), Windows = L.T("Microsoft Windows 11 Famille (26200)", "Microsoft Windows 11 Home (26200)") };
            Action<string, string, string, string, string, Etat, string, string> c = (cat, nom, four, ver, date, etat, detail, id) =>
                a.Composants.Add(new Composant { Categorie = cat, Nom = nom, Fournisseur = four, Version = ver, Date = Moteur.DateWmi(date), Etat = etat, Detail = detail, Ids = new List<string> { id } });
            c("Processeur", "Intel(R) Core(TM) i5-12400F", "", "", "", Etat.Info, "", "");
            c("Carte mère", L.T("Micro-Star International Co., Ltd. B660M (exemple)", "Micro-Star International Co., Ltd. B660M (example)"), "", "", "", Etat.Info, "", "");
            c("BIOS", "American Megatrends International, LLC.", "", "1.50", "20230612", Etat.Info, "", "");
            c("Mémoire", L.T("16 Go (2 barrettes, 3200 MHz)", "16 GB (2 sticks, 3200 MHz)"), "", "", "", Etat.Info, "", "");
            c("Disque", L.T("SSD NVMe (931 Go)", "NVMe SSD (931 GB)"), "", "", "", Etat.Info, "", "");
            c("Carte graphique", "NVIDIA GeForce RTX 3060", "NVIDIA", "561.09", "20240905", Etat.Rien, "", "GPU");
            c("Réseau", "Intel(R) Wi-Fi 6 AX201", "Intel", "22.80.1.1", "20210920", Etat.Rien, "", "WIFI");
            c("Réseau", "Realtek PCIe GbE Family Controller", "Realtek", "10.50.511.2021", "20210511", Etat.Rien, "", "LAN");
            c("Son", "Realtek High Definition Audio", "Realtek", "6.0.9235.1", "20210915", Etat.Rien, "", "SON");
            c("Chipset et carte mère", L.T("INTEL (23 éléments)", "INTEL (23 items)"), "INTEL", "10.1.18836.8283", "19680718", Etat.Rien, "", "");
            c("Autre", L.T("Contrôleur SM Bus", "SM Bus Controller"), "", "", "", Etat.Probleme, L.T("Aucun pilote installé", "No driver installed"), "SMB");
            Action<string, string, string, string, long> f = (titre, source, version, id, taille) =>
                a.Mises.Add(new MajPilote { Titre = titre, Source = source, Version = version, Mode = ModeInstall.Programme, Taille = taille, Ids = new List<string> { id } });
            f("Carte graphique NVIDIA 621.47", "NVIDIA", "621.47", "GPU", 0);
            f("Realtek High Definition Audio 6.0.9900.1", "Catalogue Microsoft", "6.0.9900.1", "SON", 41000000);
            f("Intel Wireless Wi-Fi 23.170.0.1", "Intel", "23.170.0.1", "WIFI", 0);
            a.Mises.Add(new MajPilote { Titre = "INTEL - System - 10.1.42.8", HardwareId = "SMB", Taille = 90000 });
            a.Mises.Add(new MajPilote { Titre = L.T("Exemple", "Example") + " - Firmware - 1.60", Classe = "Firmware", Taille = 16000000 });
            a.Mises.Add(new MajPilote { Titre = "Mozilla Firefox", UpdateId = "Mozilla.Firefox", Source = "Logiciel", Mode = ModeInstall.Logiciel, Avant = "144.0", Version = "146.0" });
            a.Mises.Add(new MajPilote { Titre = "Python 3.13", UpdateId = "Python.Python.3.13", Source = "Logiciel", Mode = ModeInstall.Logiciel, Avant = "3.13.1", Version = "3.13.9", ACocher = true });
            a.Sante = new List<Constat>
            {
                Sante.Place("C:", 38L << 30, 931L << 30, true), Sante.Plantages(new List<string> { "0x00000116" }, new DateTime(2026, 12, 18), 0),
                Sante.Disque("NVMe SSD", 0, 7, 0, false), Sante.Chaleur(L.Nom("Carte graphique"), 46, 87), Sante.Ram(16600000, 8100000)
            };
            a.AJour.Add("LAN");
            a.Outils = Moteur.OutilsPour("Micro-Star International Co., Ltd.", "MS-7D43", "Micro-Star International Co., Ltd.", "B660M (exemple)", "Intel(R) Core(TM) i5-12400F", a.Composants);
            Moteur.Marquer(a);
            return a;
        }
    }
}
