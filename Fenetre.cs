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
[assembly: AssemblyVersion("2.9.1.0")]
[assembly: AssemblyFileVersion("2.9.1.0")]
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

    /// <summary>Une mise à jour à cocher : son nom, ce qui change, puis d'où elle vient à droite.</summary>
    class Ligne : CheckBox
    {
        readonly float ech;
        readonly string change, source;
        bool survol;
        public Ligne(float ech, string nom, string change, string source, bool coche)
        {
            this.ech = ech; this.change = change; this.source = source;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Text = nom; AccessibleName = nom + ", " + change + ", " + source; Checked = coche; AutoSize = false; UseMnemonic = false; Cursor = Cursors.Hand;
            Height = (int)(63 * ech); BackColor = Decor.Bord; ForeColor = Decor.Ivoire; Margin = new Padding(0);
            MouseEnter += (s, e) => { survol = true; Invalidate(); }; MouseLeave += (s, e) => { survol = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e) { Peinture.Proteger(this, () => Tracer(e)); }

        void Tracer(PaintEventArgs e)
        {
            var g = e.Graphics; float c = 23 * ech, x = 21 * ech, y = (Height - c) / 2, tx = 60 * ech, l = Width - tx - 21 * ech;
            Bloc.Peindre(g, this, ech, survol ? Bloc.Survol : Bloc.Fond, false, false, tx);
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            if (Checked)
            {
                using (var b = new SolidBrush(Decor.Rose)) g.FillEllipse(b, x, y, c, c);
                using (var s = new Pen(Color.FromArgb(28, 5, 16), 2 * ech) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(s, new[] { new PointF(x + c * .29f, y + c * .52f), new PointF(x + c * .44f, y + c * .67f), new PointF(x + c * .72f, y + c * .35f) });
            }
            else using (var s = new Pen(Color.FromArgb(96, 114, 120), 1.5f * ech)) g.DrawEllipse(s, x + ech, y + ech, c - 2 * ech, c - 2 * ech);
            var police = Polices.F("Barlow", 15 * ech); float droite = Math.Min(l * .45f, g.MeasureString(source, police, 9999, StringFormat.GenericTypographic).Width + 2);
            Fenetre.Mots(g, Text, Polices.F("Barlow SemiBold", 17 * ech), Checked ? ForeColor : Color.FromArgb(180, 194, 194), new RectangleF(tx, 10 * ech, l - droite - 21 * ech, 23 * ech));
            Fenetre.Mots(g, change, police, Color.FromArgb(159, 176, 179), new RectangleF(tx, 32 * ech, l - droite - 21 * ech, 21 * ech));
            Fenetre.Mots(g, source, police, Color.FromArgb(130, 146, 150), new RectangleF(tx + l - droite, 0, droite + 1, Height));
            if (Focused && ShowFocusCues) using (var p = Bouton.Gelule(new RectangleF(x - 4 * ech, y - 4 * ech, c + 8 * ech, c + 8 * ech), 20 * ech)) using (var s = new Pen(Color.FromArgb(255, 217, 160), 1.5f * ech)) g.DrawPath(s, p);
        }
    }

    class Fenetre : Form
    {
        static readonly Color Clair = Color.FromArgb(195, 208, 207), Gris = Color.FromArgb(159, 176, 179), RoseClair = Color.FromArgb(255, 184, 214),
            Orange = Color.FromArgb(255, 178, 122), Rouge = Color.FromArgb(255, 118, 104), Vert = Color.FromArgb(143, 214, 196);

        class Colonne { public Icone Icone; public string Type = "", Nom = "", Etat = ""; public Color Teinte = Gris; }

        float ech; readonly float echFenetre;
        readonly bool demo;
        Decor decor;
        readonly Musique musique = new Musique();
        Toile toile;
        Bitmap trame { get { return toile.Image; } }                       // la fenêtre telle qu'affichée ; les boutons s'en servent comme fond
        Moment moment = new Moment();                                      // ce que montre la scène en ce moment
        float montee, monteeVisee;                                         // le tableau de bord : 0 à sa place, 1 remonté avec une page
        float apparition = 1;                                              // les textes arrivent en fondu
        readonly System.Windows.Forms.Timer images = new System.Windows.Forms.Timer { Interval = 30 };   // Windows arrondit à 31 ms : 32 images par seconde, régulières
        readonly Bouton principal, second, analyser, aide, sante, details, options, son, page, reduire, agrandir, fermer;
        bool plein;                                  // plein écran
        Rectangle avantPlein;
        Action precedent;                            // où ramène « Retour » ; rien : à l'accueil
        bool sansFondu;
        Relais relais;                               // le fondu en cours entre deux pages
        Action ecran;                                // refait l'écran ouvert dans « choix »
        Dictionary<MajPilote, bool> coches = new Dictionary<MajPilote, bool>();
        readonly Panel choix = new Panel();
        Action actionPrincipale, actionSeconde;

        // Ce que montre l'écran
        string titre = "", texte = "", pied = "";
        List<Colonne> colonnes = new List<Colonne>();
        float progres = -1, jour = 0, jourVise = 0;
        float meteo = Meteo.Inconnu, meteoVisee = Meteo.Inconnu;            // force de la pluie, selon ce qu'il y a à réparer
        const double Allure = 16;                                          // mètres par seconde : on roule en ville
        double route = Film.Arrets[0], vitesse = 0, arret = -1, freinage = 1;       // vitesse : de 0 à 1
        float noir;                                                        // de 0 à 1 : fondu au noir quand l'endroit où s'arrêter est loin
        bool roule;
        DateTime derniere = DateTime.Now;

        Analyse analyse;
        string dernierBilan = "";
        Cliche essai;                                // état du PC avant la dernière installation
        List<Souci> perdus = new List<Souci>();
        bool occupe, installationEnCours, sonSuspendu;

        int P(float px) { return (int)Math.Round(px * ech); }
        const float Bord = 55;                                             // marge à gauche et à droite
        /// <summary>Place en plus par rapport au dessin de 1040 x 680, en plein écran.</summary>
        int Extra { get { return ClientSize.Width - P(Decor.L); } }
        int Droite { get { return ClientSize.Width - P(Bord); } }
        int Sol { get { return (int)decor.Sol(0); } }                      // hauteur du tableau de bord
        int HautPage { get { return P(Decor.Haut + Decor.Galbe); } }       // où commence une page
        internal static bool ToujoursAnimer = false;                              // pour filmer l'application
        bool Anime { get { return !immobile && (ToujoursAnimer || SystemInformation.IsMenuAnimationEnabled); } }
        readonly List<Bouton> caches = new List<Bouton>();                 // boutons de l'accueil cachés par une page
        DateTime dernierRegard = DateTime.Now;                             // la dernière fois que l'application était devant
        float vent; bool enCours;
        bool immobile, aRefaire;                                           // immobile : pour les photos des écrans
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
            second.Grand = true;
            details = Creer(Bouton.Genre.Contour, L.T("Lire la suite", "Read more"), () => Demander(titre.Replace("\n", " "), texte));
            analyser = Creer(Bouton.Genre.Touche, L.T("Analyser de nouveau", "Scan again"), Lancer);
            aide = Creer(Bouton.Genre.Touche, L.T("Aide", "Help"), EcranAide);
            sante = Creer(Bouton.Genre.Touche, L.T("Santé du PC", "PC health"), EcranSante);
            options = Creer(Bouton.Genre.Touche, "Options", Options);
            page = Creer(Bouton.Genre.Contour, "Nightcall", () => { Essayer(() => Moteur.Ouvrir(new Outil { Programme = "explorer.exe", Arguments = Musique.PageNightcall })); });
            page.AccessibleName = L.T("Ouvrir la page de Nightcall", "Open the Nightcall page");
            son = Creer(Bouton.Genre.Contour, L.T("Musique", "Music"), Son, Icone.Note);
            reduire = Creer(Bouton.Genre.Reduire, L.T("Réduire", "Minimize"), () => WindowState = FormWindowState.Minimized);
            agrandir = Creer(Bouton.Genre.Agrandir, L.T("Plein écran", "Full screen"), () => PleinEcran(!plein));
            fermer = Creer(Bouton.Genre.Fermer, L.T("Fermer", "Close"), Close);
            details.Grand = true;
            choix.Visible = false; choix.BackColor = Decor.Bord; choix.Bounds = PlacePage;
            Controls.Add(choix);
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape && monteeVisee == 1 && ecran != null) { e.Handled = e.SuppressKeyPress = true; Revenir(); return; }
                if (e.KeyCode != Keys.F11 && !(e.KeyCode == Keys.Escape && plein)) return;
                e.Handled = e.SuppressKeyPress = true; PleinEcran(!plein);
            };
            Placer();

            images.Tick += (s, e) => Avancer();
            Shown += (s, e) => { Activate(); if (demo || L.Reglage("Accueil") == "1") Lancer(); else Bienvenue(); };
            Activated += (s, e) => { dernierRegard = DateTime.Now; Bouger(); };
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
            plein = oui; FinRelais(); sansFondu = true;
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
            choix.Bounds = PlacePage; moment = new Moment();
            if (caches.Count == 0) details.Visible = principal.Visible && TexteTropLong(); else if (caches.Contains(principal)) { caches.Remove(details); if (TexteTropLong()) caches.Add(details); }
            Placer();
            if (ecran != null) ecran(); else Rafraichir();
            sansFondu = false;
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
                if (PointToClient(new Point(0, y)).Y < P(Decor.Haut)) m.Result = (IntPtr)2;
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
            if (enCours) return;
            var t = DateTime.Now; double dt = Math.Min(0.1, (t - derniere).TotalSeconds); derniere = t;
            if (ActiveForm != null || occupe) dernierRegard = t;
            if (WindowState == FormWindowState.Minimized) return;
            enCours = true;
            try { Avancer(dt); } finally { enCours = false; }
        }

        /// <summary>
        /// La route défile sans fin, sauf au matin quand la voiture est arrivée. Après deux minutes passées dans une autre fenêtre,
        /// elle s'arrête en douceur pour laisser le processeur tranquille, et repart dès qu'on revient.
        /// </summary>
        bool Avance { get { return jour <= 0 && (roule || (Anime && jourVise <= 0 && (DateTime.Now - dernierRegard).TotalMinutes < 2)); } }

        /// <summary>Plus rien ne bouge, à part la pluie.</summary>
        bool Pose { get { return vitesse == 0 && noir == 0 && !Avance && jour == jourVise && montee == monteeVisee && apparition >= 1; } }

        /// <summary>Fait passer un petit moment : la voiture, la lumière, la pluie, la page qui monte ou descend.</summary>
        void Avancer(double dt)
        {
            bool coupure = !Avance && vitesse > 0 && arret < 0 && Film.Arret(route + 34) - route > 110;
            noir = coupure ? Math.Min(1, noir + (float)dt / 0.5f) : Math.Max(0, noir - (float)dt / 0.9f);
            if (coupure)
            {
                // Comme au cinéma : un fondu au noir, et on est presque arrivé.
                route += vitesse * Allure * dt;
                if (noir >= 1) route = Film.Arret(route + 34) - 55;
            }
            else if (Avance)
            {
                arret = -1; vitesse = vitesse > 0.985 ? 1 : vitesse + (1 - vitesse) * Math.Min(1, dt * 1.6);
                // À pleine vitesse, exactement une image de la route à chaque fois : aucune n'est répétée ni sautée.
                // Un PC trop lent en saute, pour garder la bonne allure.
                route = vitesse == 1 ? (Math.Round(route * Film.ParMetre) + Math.Max(1, Math.Round(dt * Allure * Film.ParMetre - 0.1))) / Film.ParMetre : route + vitesse * Allure * dt;
            }
            else if (vitesse > 0)
            {
                // On freine en douceur, pour s'arrêter à un endroit qui existe aussi au matin.
                if (arret < 0)
                {
                    arret = Film.Arret(route + 34);
                    freinage = vitesse * vitesse * Allure / 2 / (arret - route);   // un freinage régulier, comme un vrai
                }
                vitesse = Math.Min(vitesse, Math.Sqrt(2 * freinage * Math.Max(0, arret - route) / Allure) + 0.004);
                route = Math.Min(arret, route + vitesse * Allure * dt);
                if (arret - route < 0.02) { route = arret; vitesse = 0; }
            }
            bool lumiere = jour != jourVise && (jourVise < jour || vitesse == 0);   // le jour se lève une fois la voiture arrêtée
            if (lumiere)
            {
                float pas = (float)dt * (jourVise < jour ? 1.2f : 0.34f);
                jour = Math.Abs(jourVise - jour) <= pas ? jourVise : jour + Math.Sign(jourVise - jour) * pas;
            }
            bool bouge = montee != monteeVisee, fondu = apparition < 1;
            if (bouge) { float pas = (float)dt / 0.75f; montee = Math.Abs(monteeVisee - montee) <= pas ? monteeVisee : montee + Math.Sign(monteeVisee - montee) * pas; }
            if (fondu) apparition = Math.Min(1, apparition + (float)dt / 0.45f);
            // Pendant une installation, la pluie se calme à mesure que les pilotes s'installent.
            float temps = installationEnCours && progres > 0 ? meteoVisee + (Math.Min(meteoVisee, Meteo.Accalmie) - meteoVisee) * progres : meteoVisee;
            meteo += Math.Max(-0.25f * (float)dt, Math.Min(0.25f * (float)dt, temps - meteo));
            if (Anime) { vent += ((float)vitesse * (occupe ? 1 : 0.45f) - vent) * (float)Math.Min(1, dt * 2); decor.Avancer((float)dt, vent, jour, route, meteo); }
            if (bouge && montee == monteeVisee) FinMontee();
            Composer(!bouge && !fondu && !aRefaire);
            if (Pose && (!Anime || jour >= 1 || ActiveForm == null)) images.Stop();   // au repos, seule la pluie bouge ; elle attend quand on travaille ailleurs
        }

        void Bouger() { if (!images.Enabled) { derniere = DateTime.Now; images.Start(); } }

        /// <summary>Quelque chose a changé dans les textes : tout est redessiné.</summary>
        void Rafraichir()
        {
            moment.Accueil = moment.Logo = null;
            if (images.Enabled) aRefaire = true; else Composer(false);   // sinon, à la prochaine image
        }

        /// <summary>Recompose la fenêtre. scene : seulement la partie où la route défile.</summary>
        void Composer(bool scene)
        {
            if (!scene) aRefaire = false;
            bool neuf = moment.Logo == null;
            if (neuf) moment.Logo = Couche(P(377), P(89), g => { using (var b = new SolidBrush(Decor.Rose)) g.DrawString("My Drivers", F("Yellowtail", 34), b, P(Bord), P(13), StringFormat.GenericTypographic); });
            if (neuf) moment.Logo.Ombrer(P(89), P(5));   // lisible aussi au matin
            if (moment.Accueil == null) { moment.Accueil = Couche(ClientSize.Width, ClientSize.Height, Textes); moment.Accueil.Ombrer(Sol - P(8), P(8)); }
            float m = Aller(montee);
            moment.Route = route; moment.Vitesse = (float)vitesse; moment.Jour = Decor.Doux(jour); moment.Monte = m; moment.Progres = progres; moment.Noir = Decor.Doux(noir);
            moment.ForceAccueil = Math.Max(0, 1 - 2.4f * m) * Decor.Doux(apparition); moment.ForcePage = Decor.Doux((m - 0.25f) / 0.6f);
            decor.Dessiner(toile, moment, !scene);
            foreach (Control c in Controls)
            {
                var b = c as Bouton; if (b == null || EnHaut(b)) continue;
                b.Opacite = Math.Max(0, 1 - 6 * m) * Decor.Doux(apparition);
            }
            var zone = scene ? decor.Scene(m) : new Rectangle(Point.Empty, trame.Size);
            Invalidate(zone, false); Update();
            foreach (Control c in Controls) if (c is Bouton && c.Visible && c.Bounds.IntersectsWith(zone) && !(choix.Visible && choix.Bounds.Contains(c.Bounds))) { c.Invalidate(); c.Update(); }
        }

        bool EnHaut(Bouton b) { return b == son || b == page || b == reduire || b == agrandir || b == fermer; }

        /// <summary>Départ doux, arrivée très douce.</summary>
        static float Aller(float t) { return t <= 0 ? 0 : t >= 1 ? 1 : t < 0.32f ? 0.5f * (float)Math.Pow(t / 0.32, 2.4) * 0.62f : 1 - 0.69f * (float)Math.Pow((1 - t) / 0.68, 2.4); }

        /// <summary>Dessine sur une couche transparente, posée ensuite sur la scène à chaque image.</summary>
        static Calque Couche(int l, int h, Action<Graphics> dessin)
        {
            using (var b = new Bitmap(l, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; dessin(g); }
                return new Calque(b);
            }
        }

        // ---------------------------------------------------------------- La page qui monte

        Rectangle PlacePage { get { return new Rectangle(0, HautPage, ClientSize.Width, ClientSize.Height - HautPage); } }

        /// <summary>La page est prête : le tableau de bord remonte avec elle. Pendant ce temps on n'en montre qu'une photo, pour que ce soit fluide.</summary>
        void Monter()
        {
            if (montee >= 1 || !Anime || !Visible)
            {
                montee = monteeVisee = 1; choix.Bounds = PlacePage; choix.Visible = true; choix.BringToFront(); Cacher(); Rafraichir();
                if (relais == null) return;
                relais.BringToFront(); var r = relais;
                using (var b = new Bitmap(choix.Width, choix.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) { Photo(choix, b, 0, 0); r.Vers(b, () => { if (relais == r) FinRelais(); }); }
                return;
            }
            PhotoPage(); monteeVisee = 1; Bouger();
        }

        /// <summary>On change de page : l'ancienne reste affichée pendant que la nouvelle se prépare dessous, puis s'efface devant elle.</summary>
        void Relayer()
        {
            FinRelais();
            if (sansFondu || montee < 1 || !Anime || !Visible || !choix.Visible || choix.Controls.Count == 0) return;
            using (var b = new Bitmap(choix.Width, choix.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) { Photo(choix, b, 0, 0); relais = new Relais(b) { Location = choix.Location }; }
            Controls.Add(relais); relais.BringToFront(); relais.Update();
        }

        void FinRelais() { if (relais == null) return; var r = relais; relais = null; r.Dispose(); }

        void PhotoPage()
        {
            choix.Visible = false;
            choix.Bounds = new Rectangle(0, ClientSize.Height + 10, PlacePage.Width, PlacePage.Height); choix.Visible = true;   // dessinée hors de vue
            using (var b = new Bitmap(choix.Width, choix.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                Photo(choix, b, 0, 0); moment.Page = new Calque(b);
            }
        }

        static void Photo(Control c, Bitmap b, int x, int y)
        {
            using (var i = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height), System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                c.DrawToBitmap(i, new Rectangle(0, 0, c.Width, c.Height));
                using (var g = Graphics.FromImage(b)) g.DrawImageUnscaled(i, x, y);
            }
            if (Path.DirectorySeparatorChar == '\\') return;
            for (int k = c.Controls.Count - 1; k >= 0; k--)   // sous Linux, les éléments contenus sont oubliés
            {
                var e = c.Controls[k]; if (!e.Visible) continue;
                using (var i = new Bitmap(Math.Max(1, e.Width), Math.Max(1, e.Height), System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) { Photo(e, i, 0, 0); using (var g = Graphics.FromImage(b)) g.DrawImageUnscaled(i, x + e.Left, y + e.Top); }
            }
        }

        void FinMontee()
        {
            if (montee >= 1) { choix.Bounds = PlacePage; choix.BringToFront(); choix.Update(); Cacher(); }
            else moment.Page = null;
        }

        /// <summary>Les boutons de l'accueil sont sous la page : ils ne doivent plus prendre ni le clavier ni la souris.</summary>
        void Cacher()
        {
            foreach (Control c in Controls) { var b = c as Bouton; if (b != null && b.Visible && !EnHaut(b)) caches.Add(b); }
            foreach (var b in caches) b.Visible = false;
        }

        /// <summary>Referme la page : le tableau de bord redescend.</summary>
        void Descendre()
        {
            FinRelais(); if (monteeVisee == 0) return;
            monteeVisee = 0;
            foreach (var b in caches) b.Visible = true;
            caches.Clear();
            if (!Anime || !Visible) { montee = 0; moment.Page = null; choix.Visible = false; return; }
            Placer(); PhotoPage(); choix.Visible = false; Bouger();
        }

        // ---------------------------------------------------------------- Mise en place : tout tombe sur 8, 13, 21, 34, 55 ou 89

        const float LargeTexte = 421, HautTexte = 110;                     // place du texte sous le titre
        int HautTitre { get { return Sol - P(334); } }
        int LignesTitre { get { return titre.Split('\n').Length; } }
        int SousTitre { get { return HautTitre + P(55) * LignesTitre + P(21); } }

        void Textes(Graphics g)
        {
            using (var b = new SolidBrush(Decor.Ivoire))
            {
                int l = 0;
                foreach (var s in titre.Split('\n')) g.DrawString(s, F("Barlow Medium", 55), b, P(Bord) - P(2), HautTitre + P(55) * l++ - P(5), StringFormat.GenericTypographic);
            }
            using (var b = new SolidBrush(Color.FromArgb(222, 230, 228)))
            using (var fmt = new StringFormat(StringFormat.GenericTypographic) { Trimming = StringTrimming.EllipsisWord })
            {
                fmt.FormatFlags = StringFormatFlags.LineLimit;
                g.DrawString(texte, F("Barlow", 18), b, new RectangleF(P(Bord), SousTitre, P(LargeTexte), P(HautTexte)), fmt);
            }
            int haut = Sol + P(55 + 13);
            for (int i = 0; i < colonnes.Count; i++)
            {
                var c = colonnes[i]; float pas = (Droite - P(Bord) + P(34)) / 4f, x = P(Bord) + pas * i, l = pas - P(34);
                int retrait = c.Icone == Icone.Aucune ? 0 : P(26);
                if (retrait > 0) Icones.Dessiner(g, c.Icone, Gris, x, haut + P(1), P(18));
                Mots(g, c.Type, F("Barlow", 15), Gris, new RectangleF(x + retrait, haut, l - retrait, P(21)));
                Mots(g, c.Nom, F("Barlow SemiBold", 21), Decor.Ivoire, new RectangleF(x, haut + P(24), l, P(34)));
                Mots(g, c.Etat, F("Barlow", 15), c.Teinte, new RectangleF(x, haut + P(58), l, P(21)));
            }
            Mots(g, pied, F("Barlow", 15), Gris, new RectangleF(P(Bord), ClientSize.Height - P(34 + 34), P(377), P(34)));
        }

        float HauteurTexte { get { using (var g = CreateGraphics()) return g.MeasureString(texte, F("Barlow", 18), P(LargeTexte), StringFormat.GenericTypographic).Height; } }
        bool TexteTropLong() { return HauteurTexte > P(HautTexte); }

        protected override void OnPaint(PaintEventArgs e) { Peinture.Proteger(this, () => toile.Montrer(e.Graphics, e.ClipRectangle)); }
        protected override void OnPaintBackground(PaintEventArgs e) { }

        void Placer()
        {
            int y = P(13);
            fermer.Location = new Point(ClientSize.Width - P(13) - fermer.Width, y);
            agrandir.Location = new Point(fermer.Left - agrandir.Width, y);
            reduire.Location = new Point(agrandir.Left - reduire.Width, y);
            son.Location = new Point(reduire.Left - P(21) - son.Width, y);
            page.Location = new Point(son.Left - P(8) - page.Width, y);
            // Les boutons suivent le texte, sans jamais toucher le tableau de bord.
            y = Math.Min(SousTitre + (int)Math.Min(Math.Max(HauteurTexte, occupe ? P(66) : 0), P(HautTexte)) + P(34), Sol - P(21 + 55));
            int x = P(Bord);
            foreach (var b in new[] { principal, second, details }) { b.Location = new Point(x, y); if (b.Visible) x = b.Right + P(13); }
            x = Droite; y = ClientSize.Height - P(34 + 34);
            foreach (var b in new[] { aide, analyser, options, sante }) { b.Location = new Point(x - b.Width, y); x -= b.Width + P(34); }
        }

        /// <summary>Change tout l'écran d'un coup. Un bouton sans texte est caché.</summary>
        void Montrer(string titre, string texte, string bouton, Action action, string autre, Action actionAutre)
        {
            if (this.titre != titre && Anime) apparition = 0;
            this.titre = titre; this.texte = texte; ecran = null;
            Descendre();
            principal.Visible = bouton != null; if (bouton != null) principal.Text = bouton; actionPrincipale = action;
            second.Visible = autre != null; if (autre != null) second.Text = autre; actionSeconde = actionAutre;
            details.Visible = TexteTropLong();
            analyser.Visible = !occupe; aide.Visible = !occupe && analyse != null; sante.Visible = aide.Visible && analyse.Sante.Count > 0; options.Visible = !occupe;
            sante.Pastille = analyse == null ? 0 : analyse.Sante.Count(c => c.Niveau == Niveau.Grave || c.Niveau == Niveau.Attention);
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
            Occupe(); colonnes = Promesses();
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
            Libre(0); colonnes = Promesses();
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
            string etat = Sante.Phrase(analyse.Sante); if (etat != "" && analyse.Sante.Any(c => c.Niveau == Niveau.Grave)) s.Add(etat);   // sinon, le nombre à côté de « Santé du PC » suffit
            if (recents > 0) s.Add((recents == 1 ? L.T("1 pilote vient de sortir", "1 driver has just come out") : recents + L.T(" pilotes viennent de sortir", " drivers have just come out")) + L.T(" : j'attends une semaine, au cas où.", ": I'm waiting a week, just in case."));
            if (f > 0) s.Add((f == 1 ? L.T("1 autre est à cocher toi-même", "1 more can be ticked by hand") : f + L.T(" autres sont à cocher toi-même", " more can be ticked by hand")) + L.T(", dans « Choisir ».", " in “Choose”."));
            if (analyse.NouvelleVersion != "") s.Add("My Drivers " + analyse.NouvelleVersion + L.T(" est sortie.", " is out."));
            meteoVisee = Meteo.Force(n, p, analyse.Sante);
            Libre(meteoVisee == 0 && !souci ? 1 : 0);
            pied = n > 0 ? L.T("Installer vaut accord avec les licences.", "Installing means you accept the licenses.") : "";
            colonnes = n > 0 ? Colonnes(normales, -1, null) : Resume();
            string titre = n == 0 ? L.T("Rien à\ninstaller", "Nothing\nto install") : (n == 1 ? "1 " : n + " ") + (logiciels ? (n == 1 ? L.T("mise\nà jour", "update\nready") : L.T("mises\nà jour", "updates\nready")) : (n == 1 ? L.T("pilote", "driver") : L.T("pilotes", "drivers")) + L.T("\nà changer", "\nto update"));
            Montrer(titre, string.Join("\n", s), n > 0 ? L.T("Tout mettre à jour", "Update everything") : L.T("Voir mon PC", "See my PC"), n > 0 ? (Action)(() => MettreAJour(normales)) : Choisir, n > 0 ? L.T("Choisir", "Choose") : null, Choisir);
        }

        static string Court(string s) { return s.Replace("(R)", "").Replace("(TM)", "").Replace("NVIDIA GeForce", "GeForce").Replace("  ", " ").Trim(); }

        string Changement(MajPilote m, Composant c)
        {
            if (c != null && c.Etat == Etat.Probleme) return m.Version == "" ? c.Detail : "Version " + m.Version;
            if (m.Propre) return L.T("Installation propre", "Clean installation");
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
                var k = new Colonne { Icone = Icones.De(c == null ? m.Source : c.Categorie), Type = L.Nom(c == null ? m.Source : c.Categorie), Nom = NomDe(m), Etat = Changement(m, c), Teinte = c != null && c.Etat == Etat.Probleme ? Orange : RoseClair };
                if (bilan != null)
                {
                    var b = i < bilan.Count ? bilan[i] : null;
                    bool fait = b != null && (i < enCours || enCours >= liste.Count);
                    k.Etat = b == null ? (enCours >= liste.Count ? L.T("Pas installé", "Not installed") : m.Pret ? L.T("Téléchargé", "Downloaded") : L.T("Ensuite", "Next")) : !fait ? L.T("En cours", "In progress") : b.Ok ? L.T("Installé", "Installed") : L.T("Échec", "Failed");
                    k.Teinte = b == null ? Gris : !fait ? RoseClair : b.Ok ? Vert : Orange;
                }
                r.Add(k);
            }
            if (liste.Count > 4 && enCours < 0) r.Add(new Colonne { Icone = Icone.Telecharger, Type = L.T("Et aussi", "And also"), Nom = (liste.Count - 3) + L.T(" autres", " more"), Etat = L.T("La liste est dans « Choisir »", "The list is in “Choose”") });
            return r;
        }

        /// <summary>Ce que My Drivers fait pour ne rien abîmer, montré tant qu'il n'y a rien d'autre à dire.</summary>
        static List<Colonne> Promesses()
        {
            return new List<Colonne>
            {
                new Colonne { Icone = Icone.Bouclier, Type = L.T("Les pilotes", "The drivers"), Nom = L.T("Sources officielles", "Official sources"), Etat = L.T("Signature du fabricant contrôlée", "Signatures checked") },
                new Colonne { Icone = Icone.Horloge, Type = L.T("Avant", "Before"), Nom = L.T("Point de restauration", "Restore point"), Etat = L.T("Demandé à Windows", "Requested from Windows") },
                new Colonne { Icone = Icone.Coche, Type = L.T("Après", "After"), Nom = L.T("Tout est vérifié", "Everything is checked"), Etat = L.T("Écran, son, réseau, Bluetooth", "Screen, sound, Bluetooth, network") },
                new Colonne { Icone = Icone.Recul, Type = L.T("Au besoin", "If needed"), Nom = L.T("Retour en arrière", "Go back"), Etat = L.T("Ancien pilote gardé si possible", "Older driver kept if possible") }
            };
        }

        List<Colonne> Resume()
        {
            return analyse.Composants.OrderBy(c => c.Etat == Etat.Probleme ? 0 : c.Etat == Etat.Info ? 2 : 1).Take(4)
                .Select(c => new Colonne { Icone = Icones.De(c.Categorie), Type = L.Nom(c.Categorie), Nom = Court(c.Nom), Etat = c.Etat == Etat.Info ? c.Version : Moteur.TexteEtat(c), Teinte = Teinte(c) }).ToList();
        }

        static Color Teinte(Composant c) { return c.Etat == Etat.Probleme ? Orange : c.Etat == Etat.AJour ? Vert : c.Etat == Etat.MiseAJour ? RoseClair : Clair; }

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
                        texte = t + L.T("\nGarde le PC allumé.", "\nKeep the PC on."); progres = pc / 100f;
                        colonnes = Colonnes(liste, i, copie);
                        Rafraichir();
                    });
                };
                if (demo) SimulerInstallation(liste, bilan, dire);
                else
                {
                    try { avant = Epreuve.Photographier(); } catch (Exception) { }
                    if (avant != null && liste.Any(m => m.Mode != ModeInstall.Logiciel && m.Appareils.Any(p => p.Classe.Equals("DISPLAY", StringComparison.OrdinalIgnoreCase) && p.Etat != Etat.Probleme && !Moteur.FourniParWindows(p))))
                    {
                        Dire(L.T("Petit test de la carte graphique, pour comparer après. Dix secondes.\nGarde le PC allumé.", "Quick graphics card test, to compare afterwards. Ten seconds.\nKeep the PC on."));
                        avant.Course = Course.Mesurer(null);
                    }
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
            meteoVisee = ok == liste.Count ? 0 : Meteo.Force(liste.Count - ok, 0, analyse.Sante);
            Libre(ok == liste.Count ? 1 : 0);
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
            precedent = null; ecran = Options;
            var liste = Ecran("Options", "My Drivers " + Veille.Version);
            if (analyse != null && analyse.NouvelleVersion != "")
                Rangee(liste, "My Drivers " + analyse.NouvelleVersion + L.T(" est sortie", " is out"), L.T("My Drivers la télécharge, prend la place de l'ancienne et se rouvre.", "My Drivers downloads it, replaces the old one and reopens."), RoseClair,
                    Lien(L.T("Mettre à jour", "Update"), Renouveler), Icone.Telecharger);
            Groupe(liste, L.T("Réglages", "Settings"));
            var mois = new Bascule(ech, !demo && Veille.Active()) { Enabled = !demo };
            mois.Click += (s, e) => { Essayer(() => { if (mois.Checked) Veille.Activer(); else Veille.Couper(); }); mois.Checked = Veille.Active(); };
            Rangee(liste, L.T("Chercher tout seul chaque mois", "Look by itself every month"), L.T("Windows te prévient s'il y a du nouveau. Rien ne s'installe sans toi.", "Windows tells you if there's anything new. Nothing is installed without you."), Clair, mois, Icone.Calendrier);
            var ecranPlein = new Bascule(ech, plein);
            ecranPlein.Click += (s, e) => BeginInvoke((Action)(() => PleinEcran(!plein)));
            Rangee(liste, L.T("Plein écran", "Full screen"), L.T("Aussi avec la touche F11 ou un double-clic en haut de la fenêtre.", "Also with F11 or a double-click at the top of the window."), Clair, ecranPlein, Icone.PleinEcran);
            Rangee(liste, L.T("Musique", "Music"), musique.Fichier == "" ? L.T("Aucun fichier choisi. Elle se lance pendant les mises à jour.", "No file chosen. It plays during updates.") : Path.GetFileNameWithoutExtension(musique.Fichier), Clair,
                Lien(L.T("Choisir un fichier", "Choose a file"), () => { if (ChoisirMusique()) Options(); }), Icone.Note);
            Rangee(liste, L.T("Langue", "Language"), L.T("My Drivers est en français. Changer relance une courte analyse.", "My Drivers is in English. Changing it runs a short scan again."), Clair, Lien(L.Anglais ? "Français" : "English", () => { ChangerLangue(); Fermer(); Lancer(); }), Icone.Langue);
            if (analyse != null || Anciens().Count > 0 || Historique.Lire().Count > 0) Groupe(liste, L.T("Ton PC", "Your PC"));
            if (analyse != null) Rangee(liste, L.T("Fiche de mon PC", "My PC sheet"), L.T("Tous tes composants, à copier pour demander de l'aide ou vendre le PC.", "All your components, to copy when asking for help or selling the PC."), Clair, Vers(() => { precedent = Options; EcranFiche(); }), Icone.Fiche);
            var amd = analyse == null || analyse.Graphique != null || !analyse.Composants.Any(c => c.Categorie == "Carte graphique" && c.Nom.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0) ? null : new Outil { Programme = "explorer.exe", Arguments = "\"https://www.amd.com/en/resources/support-articles/faqs/GPU-601.html\"" };
            if (amd != null || (analyse != null && analyse.Graphique != null))
                Rangee(liste, L.T("Installation propre de la carte graphique", "Clean graphics card installation"), amd != null ? L.T("Si les jeux plantent ou scintillent. AMD a son propre outil pour ça.", "If games crash or flicker. AMD has its own tool for this.") : L.T("Si les jeux plantent ou scintillent. Efface les restes de l'ancien pilote.", "If games crash or flicker. Clears what's left of the older driver."), Clair,
                    amd != null ? Lien(L.T("Ouvrir le site", "Open the site"), () => Essayer(() => Moteur.Ouvrir(amd))) : Lien(L.T("Lancer", "Start"), Propre), Icone.Propre);
            if (Anciens().Count > 0) Rangee(liste, L.T("Revenir en arrière", "Go back"), L.T("Remettre un ancien pilote gardé sur ce PC.", "Restore an older driver kept on this PC."), Clair, Vers(() => { precedent = Options; EcranRetour(); }), Icone.Recul);
            if (demo || Historique.Lire().Count > 0) Rangee(liste, L.T("Historique", "History"), L.T("Tout ce que My Drivers a installé ou remis.", "Everything My Drivers has installed or restored."), Clair, Vers(() => { precedent = Options; EcranHistorique(); }), Icone.Horloge);
            Monter();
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
                try { Veille.Renouveler(version, (r, t) => Sur(() => { if (t > 0) progres = (float)r / t; })); } catch (Exception e) { echec = Moteur.Message(e); }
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

        /// <summary>Un écran avec un titre, une liste qui défile, une note en bas et parfois des actions.</summary>
        FlowLayoutPanel Ecran(string titre, string note, params Bouton[] actions)
        {
            var liste = Page(titre);
            int bas = choix.Height - P(34 + 34), x = Droite;
            foreach (var b in actions) { x -= b.Width; b.Location = new Point(x, bas); x -= P(13); choix.Controls.Add(b); }
            var n = Texte(note, "Barlow", 15, Gris, x - P(Bord)); n.Location = new Point(P(Bord), bas + (P(34) - n.PreferredHeight) / 2); choix.Controls.Add(n);
            return liste;
        }

        /// <summary>Une page vide avec « Retour » et son titre ; rend la liste à remplir.</summary>
        FlowLayoutPanel Page(string titre, int large = 0, int marge = 0)
        {
            Relayer();
            if (montee < 1) choix.Visible = false;
            while (choix.Controls.Count > 0) choix.Controls[0].Dispose();
            var retour = new Bouton(ech, Bouton.Genre.Rond, L.T("Retour", "Back"), Icone.Retour) { ForeColor = Decor.Ivoire, Location = new Point(P(Bord), P(13)) };
            retour.Click += (s, e) => Revenir(); choix.Controls.Add(retour);
            var t = Texte(titre, "Barlow Medium", 34, Decor.Ivoire, 0); t.Location = new Point(P(Bord + 34 + 13), P(13 + 15) - t.PreferredHeight / 2); choix.Controls.Add(t);
            return Defile(P(Bord), (large > 0 ? large : Droite - P(Bord)) + P(Defileur.PlaceBarre), marge);
        }

        void Revenir() { if (precedent != null) precedent(); else Fermer(); }

        void Fermer() { ecran = null; precedent = null; coches.Clear(); Descendre(); Placer(); Rafraichir(); }

        Bouton Lien(string texte, Action clic, Icone icone = Icone.Aucune)
        {
            var b = new Bouton(ech, Bouton.Genre.Contour, texte, icone) { ForeColor = Decor.Ivoire };
            if (clic != null) b.Click += (o, e) => clic();
            return b;
        }

        /// <summary>Ouvre un autre écran : une flèche au bout de la ligne, et toute la ligne se clique.</summary>
        Bouton Vers(Action clic)
        {
            var b = new Bouton(ech, Bouton.Genre.Rond, L.T("Voir", "View"), Icone.Suite) { ForeColor = Gris };
            b.Click += (o, e) => clic();
            return b;
        }

        /// <summary>Le nom d'un groupe de lignes.</summary>
        void Groupe(FlowLayoutPanel liste, string nom)
        {
            var t = Texte(nom, "Barlow SemiBold", 15, Gris, liste.Width - P(42)); t.Margin = new Padding(P(liste.Width < P(421) ? 13 : 21), liste.Controls.Count == 0 ? 0 : P(21), 0, P(8)); liste.Controls.Add(t);
        }

        /// <summary>Une ligne : une icône, un nom, une phrase et parfois une commande, à droite ou dessous si la liste est étroite.</summary>
        void Rangee(FlowLayoutPanel liste, string nom, string texte, Color teinte, Control commande, Icone icone = Icone.Aucune, string dessus = "")
        {
            bool etroit = liste.Width < P(421), alerte = teinte == Orange || teinte == Rouge; float marge = etroit ? 13 : 21;
            var ligne = new Rang(ech) { Margin = new Padding(0), Icone = icone, Teinte = teinte, Marge = marge, Width = liste.Width };
            int x = P(marge) + (icone == Icone.Aucune ? 0 : P(47)), large = ligne.Width - x - P(marge) - (commande == null || etroit ? 0 : commande.Width + P(21)), y = P(13);
            Action<string, string, float, Color> ecrire = (s, police, taille, c) =>
            {
                if (s == "") return;
                var t = Texte(s, police, taille, c, large); t.BackColor = Bloc.Fond; t.Location = new Point(x, y); ligne.Controls.Add(t); y += t.GetPreferredSize(Size.Empty).Height + P(2);   // PreferredHeight oublie parfois les retours à la ligne
            };
            ecrire(dessus, "Barlow", 14, Gris); ecrire(nom, "Barlow SemiBold", 17, Decor.Ivoire); ecrire(texte, "Barlow", 15, alerte ? teinte : Color.FromArgb(172, 187, 188));
            if (commande != null && etroit) { commande.Location = new Point(x, y + P(8)); y += P(8) + commande.Height; }
            ligne.Height = Math.Max(y + P(12), P(59));
            if (commande != null)
            {
                commande.BackColor = Bloc.Fond; commande.AccessibleName = (commande.Text == "" ? "" : commande.Text + L.T(" : ", ": ")) + nom;
                if (!etroit) commande.Location = new Point(ligne.Width - commande.Width - P(marge), (ligne.Height - commande.Height) / 2);
                ligne.Controls.Add(commande);
                var b = commande as Bouton; if (b != null && b.Style == Bouton.Genre.Rond) ligne.Mener(b);
            }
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
                    s.Remis ? Vert : Clair, s.Remis ? null : Lien(L.T("Remettre", "Restore"), () => Reculer(s)), s.Remis ? Icone.Coche : Icone.Recul);
            }
            Monter();
        }

        void EcranSante()
        {
            precedent = null; ecran = EcranSante;
            int soucis = analyse.Sante.Count(c => c.Niveau == Niveau.Grave || c.Niveau == Niveau.Attention);
            var liste = Ecran(soucis == 0 ? L.T("Tout roule", "All good") : soucis == 1 ? L.T("1 point à regarder", "1 thing to look at") : soucis + L.T(" points à regarder", " things to look at"), L.T("My Drivers regarde, mais ne répare rien tout seul.", "My Drivers looks, but doesn't fix anything by itself."), Lien(L.T("Fiche du PC", "PC sheet"), () => { precedent = EcranSante; EcranFiche(); }, Icone.Fiche));
            liste.FlowDirection = FlowDirection.LeftToRight; liste.WrapContents = true;
            int parLigne = liste.Width / ech > 1200 ? 3 : 2, large = (liste.Width - P(13) * (parLigne - 1)) / parLigne;
            var cartes = analyse.Sante.Select(x =>
            {
                var c = x;
                return new Cadran(ech, c, c.Niveau == Niveau.Grave ? Rouge : c.Niveau == Niveau.Attention ? Orange : c.Niveau == Niveau.Bon ? Vert : Gris, large,
                    c.Ancien != null ? Lien(L.T("Remettre l'ancien", "Restore the older one"), () => Reculer(c.Ancien)) : c.Geste == Geste.Menage ? Lien(L.T("Nettoyer", "Clean up"), Nettoyer) : c.Geste == Geste.Propre ? Lien(L.T("Installation propre", "Clean installation"), Propre)
                    : c.Outil == null ? null : Lien(c.Outil.Bouton, () => Essayer(() => Moteur.Ouvrir(c.Outil))));
            }).ToList();
            for (int i = 0; i < cartes.Count; i += parLigne) { int h = cartes.Skip(i).Take(parLigne).Max(c => c.Height); foreach (var c in cartes.Skip(i).Take(parLigne)) c.Height = h; }
            for (int i = 0; i < cartes.Count; i++) cartes[i].Margin = new Padding(0, 0, i % parLigne < parLigne - 1 ? P(13) : 0, P(13));
            liste.Controls.AddRange(cartes.ToArray());
            Monter();
        }

        // ---------------------------------------------------------------- Fiche du PC, ménage, installation propre

        void EcranFiche()
        {
            ecran = EcranFiche;
            var lignes = demo ? Fiche.Lignes(analyse, new List<string> { "2560 × 1440, 144 Hz" }, "DDR4", L.T("12 Go", "12 GB")) : Fiche.Lire(analyse);
            string texte = Fiche.Texte(analyse, lignes);
            var copier = Lien(L.T("Copier", "Copy"), null); var fichier = Lien(L.T("Enregistrer", "Save"), () => Enregistrer(texte, L.T("Fiche du PC.txt", "PC sheet.txt")));
            copier.Click += (s, e) => Essayer(() => { Clipboard.SetText(texte); copier.Text = L.T("Copié", "Copied"); });
            var liste = Ecran(analyse.Ordinateur, L.T("Sans numéro de série, ni ton nom, ni celui du PC.", "No serial number, and neither your name nor the PC's."), copier, fichier);
            foreach (var x in lignes) Rangee(liste, x.Valeur, "", Clair, null, Icones.De(x.Icone), x.Quoi);
            Monter();
        }

        void Nettoyer()
        {
            long total = analyse.Superflus.Sum(p => p.Taille);
            if (!Demander(L.T("Retirer les anciens pilotes ?", "Remove the older drivers?"), string.Join("\n", analyse.Superflus.OrderByDescending(p => p.Taille).Take(6).Select(p => p.Fournisseur + " " + p.Version + ", " + Moteur.Octets(p.Taille))) + (analyse.Superflus.Count > 6 ? "\n…" : "")
                + L.T("\n\nLa version utilisée et celle d'avant restent sur le PC. Les versions retirées ne se remettent pas d'un clic.", "\n\nThe version in use and the one before stay on the PC. The removed versions can't be brought back in one click."), L.T("Retirer", "Remove"), L.T("Annuler", "Cancel"))) return;
            Fermer(); Occupe(); installationEnCours = true; colonnes = new List<Colonne>(); progres = 0;
            Montrer(L.T("Je vide\nle coffre", "Clearing\nthe trunk"), L.T("Je retire les anciens pilotes. Garde le PC allumé.", "Removing the older drivers. Keep the PC on."), null, null, null, null);
            long rendu = 0;
            EnFond(() =>
            {
                if (demo) { Thread.Sleep(2000); rendu = total; return; }
                rendu = Menage.Nettoyer((i, n) => Sur(() => progres = (float)i / n));
                try { analyse.Superflus = Menage.Chercher(); } catch (Exception) { }
            }, () =>
            {
                if (demo) analyse.Superflus = new List<PiloteRange>();
                Sante.Completer(analyse); Accueil();
                Demander(rendu > 0 ? L.T("C'est rangé", "All tidy") : L.T("Rien n'a été retiré", "Nothing was removed"), rendu > 0 ? Moteur.Octets(rendu) + L.T(" récupérés sur le disque.", " freed on the drive.") : L.T("Windows a gardé ces pilotes. Redémarre le PC, puis réessaie.", "Windows kept these drivers. Restart the PC, then try again."));
            });
        }

        /// <summary>Efface les restes de l'ancien pilote NVIDIA avant de remettre le dernier : l'option est celle de l'installateur de NVIDIA.</summary>
        void Propre()
        {
            var g = analyse.Graphique; if (g == null) return;
            if (!Demander(L.T("Installation propre ?", "Clean installation?"), L.T("À faire quand les jeux plantent ou scintillent. Le pilote NVIDIA ", "For when games crash or flicker. NVIDIA driver ") + g.Version + L.T(" sera réinstallé de zéro.\n\nTes réglages NVIDIA (profils des jeux, couleurs, G-Sync) reviendront comme au début. L'écran peut s'éteindre un instant.", " will be reinstalled from scratch.\n\nYour NVIDIA settings (game profiles, colors, G-Sync) go back to default. The screen may go dark for a moment."), L.T("Continuer", "Continue"), L.T("Annuler", "Cancel"))) return;
            Fermer();
            MettreAJour(new List<MajPilote> { new MajPilote { Propre = true, Source = g.Source, Version = g.Version, Titre = g.Titre, Url = g.Url, Referer = g.Referer, Domaines = g.Domaines, Editeur = g.Editeur, Mode = g.Mode, Arguments = g.Arguments + " -clean", CodesOk = g.CodesOk, CodesRedemarrage = g.CodesRedemarrage, Ids = g.Ids, Taille = g.Taille,
                Appareils = analyse.Pilotes.Where(p => p.Ids.Intersect(g.Ids, StringComparer.OrdinalIgnoreCase).Any()).ToList() } });
        }

        void EcranHistorique()
        {
            ecran = EcranHistorique;
            var liste = Ecran(L.T("Historique", "History"), L.T("Gardé sur ce PC seulement.", "Kept on this PC only."));
            foreach (var e in demo ? Demo.Histoire() : Historique.Lire()) Rangee(liste, Court(e.Nom), Historique.Phrase(e), e.Ok ? Vert : Orange, null, e.Ok ? Icone.Coche : Icone.Alerte);
            Monter();
        }

        void EcranAide()
        {
            ecran = EcranAide;
            string resume = Aide.Resume(analyse, dernierBilan, demo ? Demo.Histoire() : Historique.Lire());
            var copier = Lien(L.T("Copier", "Copy"), null); var fichier = Lien(L.T("Enregistrer", "Save"), () => Enregistrer(resume));
            copier.Click += (s, e) => Essayer(() => { Clipboard.SetText(resume); copier.Text = L.T("Copié", "Copied"); });
            var liste = Ecran(L.T("Besoin d'aide ?", "Need help?"), L.T("Rien n'est envoyé tout seul. Ton nom est masqué, relis quand même avant d'envoyer.", "Nothing is sent by itself. Your name is hidden, but read it through before sending."), copier, fichier);
            liste.Controls.Add(Texte(L.T("Copie ce résumé et envoie-le à la personne qui t'aide.", "Copy this summary and send it to the person helping you."), "Barlow", 18, Decor.Ivoire, liste.Width));
            var t = Texte(resume.Replace("\r", ""), "Barlow", 15, Gris, liste.Width); t.Margin = new Padding(0, P(21), 0, 0); t.AccessibleName = L.T("Résumé", "Summary"); liste.Controls.Add(t);
            Monter();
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
                Libre(1); colonnes = new List<Colonne> { new Colonne { Icone = Icone.Recul, Type = L.T("Remis", "Restored"), Nom = Court(s.Nom), Etat = "Version " + s.Avant, Teinte = Vert } };
                string texte = L.T("L'ancien pilote est revenu. My Drivers ne reproposera pas cette mise à jour d'office.", "The older driver is back. My Drivers won't install that update by default again.");
                if (redemarrer) { Montrer(L.T("C'est\nremis", "It's\nback"), texte + L.T("\nRedémarre pour terminer.", "\nRestart to finish."), L.T("Redémarrer", "Restart"), Redemarrer, null, null); analyser.Visible = false; ActiveControl = aide; }
                else Montrer(L.T("C'est\nremis", "It's\nback"), texte, L.T("Vérifier", "Check"), Lancer, null, null);
            });
        }

        // ---------------------------------------------------------------- Écran « Choisir » : tout le PC

        Label Texte(string s, string famille, float taille, Color c, int largeur)
        {
            return new Mot { Font = F(famille, taille), ForeColor = c, BackColor = Decor.Bord, MaximumSize = new Size(largeur, 0), Text = s };
        }

        /// <summary>Une liste qui défile, entre le titre et les commandes du bas.</summary>
        FlowLayoutPanel Defile(int x, int l, int marge = 0)
        {
            int haut = P(8 + 34 + 34), bas = choix.Height - P(34 + 34 + 21) - marge;
            var d = new Defileur(ech, new Rectangle(x, haut, l, bas - haut)); choix.Controls.Add(d);
            return d.Liste;
        }

        /// <summary>Avant d'ouvrir le site du fabricant, dit quoi y chercher.</summary>
        Bouton Guider(Composant c)
        {
            if (analyse.SiteFabricant == null || c.Chez.Marque != analyse.SiteFabricant.Marque) return Ouvrir(c.Chez);
            return Lien(L.T("Vérifier", "Check"), () => { if (Demander(Court(c.Nom), Moteur.Guide(c), L.T("Ouvrir ", "Open ") + c.Chez.Marque, L.T("Laisser comme ça", "Leave it"))) Essayer(() => Moteur.Ouvrir(c.Chez)); });
        }

        Bouton Ouvrir(Outil o) { return Lien(o.Bouton, () => Essayer(() => Moteur.Ouvrir(o))); }

        void Choisir()
        {
            ecran = Choisir;
            bool rien = analyse.Mises.Count == 0;
            int total = Droite - P(Bord), gaucheL = rien ? 0 : (int)(total * Decor.Or);   // deux colonnes au nombre d'or
            var lignes = new List<Ligne>();
            var installer = new Bouton(ech, Bouton.Genre.Plein, L.T("Installer", "Install")) { Visible = !rien };
            Action compter = () => { int n = lignes.Count(x => x.Checked); installer.Enabled = n > 0; installer.Text = L.T("Installer", "Install") + (n > 0 ? " (" + n + ")" : ""); installer.Left = Droite - installer.Width; };
            if (!rien)
            {
                var gauche = Page(L.T("Décoche ce que tu ne veux pas", "Untick what you don't want"), gaucheL, P(21));   // les grands boutons montent plus haut : la liste s'arrête avant
                foreach (var m in analyse.Mises)
                {
                    var c = Moteur.Cibles(analyse, m).FirstOrDefault();
                    bool coche; if (!coches.TryGetValue(m, out coche)) coche = !m.APart;
                    var l = new Ligne(ech, m.Firmware ? m.Titre : NomDe(m), m.Firmware ? L.T("Firmware : avancé", "Firmware: advanced") : m.Retire ? L.T("Retiré par toi", "Removed by you") : m.Bloque != "" ? L.T("A déjà échoué", "Failed before") : m.Recent ? L.T("Sorti le ", "Released ") + m.Sortie.Value.ToString(L.T("dd/MM", "d MMM"), System.Globalization.CultureInfo.InvariantCulture) : Changement(m, c), (m.Source == "Catalogue Microsoft" ? "Microsoft" : L.Nom(m.Source)) + (m.Taille > 1000000 ? ", " + Moteur.Octets(m.Taille) : ""), coche) { Width = gauche.Width, Tag = m };
                    l.CheckedChanged += (s, e) => { coches[(MajPilote)((Ligne)s).Tag] = ((Ligne)s).Checked; };
                    l.CheckedChanged += (s, e) => compter();
                    lignes.Add(l); gauche.Controls.Add(l);
                    if (m.Nouveautes != "" || m.Page != "")
                    {
                        string page = m.Page; var r = new Rang(ech) { Suite = true, Width = gauche.Width, Margin = new Padding(0) }; int y = 0;
                        if (m.Nouveautes != "") { var n = Texte(m.Nouveautes, "Barlow", 15, Color.FromArgb(172, 187, 188), gauche.Width - P(60 + 21)); n.BackColor = Bloc.Fond; n.Location = new Point(P(60), 0); r.Controls.Add(n); y = n.GetPreferredSize(Size.Empty).Height; }
                        if (page != "")
                        {
                            var n = new Bouton(ech, Bouton.Genre.Touche, L.T("Voir les notes du fabricant", "See the manufacturer's notes")) { BackColor = Bloc.Fond, ForeColor = RoseClair, Repos = RoseClair, Location = new Point(P(60), y) };
                            n.Click += (s, e) => Essayer(() => Moteur.Ouvrir(new Outil { Programme = "explorer.exe", Arguments = "\"" + page + "\"" })); r.Controls.Add(n); y += n.Height;
                        }
                        r.Height = y + P(page != "" ? 5 : 13); gauche.Controls.Add(r);
                    }
                }
                if (analyse.Mises.Any(m => m.Firmware)) { var n = Texte(L.T("Laisse un firmware décoché si tu ne sais pas ce que c'est : une erreur peut bloquer le PC.", "Leave firmware unticked if you don't know what it is: a mistake can stop the PC from working."), "Barlow", 15, Orange, gauche.Width - P(42)); n.Margin = new Padding(P(21), P(13), 0, P(8)); gauche.Controls.Add(n); }
                compter();
            }
            var droite = rien ? Page(L.T("Ton PC", "Your PC"), total) : Defile(P(Bord) + gaucheL + P(34), total - gaucheL - P(34) + P(Defileur.PlaceBarre), P(21));
            Rangee(droite, analyse.Ordinateur, analyse.Windows, Clair, null, Icone.Ecran);
            Groupe(droite, L.T("Composants", "Components"));
            var montres = new HashSet<Outil>();
            foreach (var c in analyse.Composants.Where(c => c.Etat != Etat.MiseAJour))
            {
                if (c.Chez != null) montres.Add(c.Chez);
                Rangee(droite, Court(c.Nom), string.Join(", ", new[] { c.Version, Moteur.TexteDate(c), Moteur.TexteEtat(c) }.Where(x => x != "")), Teinte(c), c.Chez == null ? null : Guider(c), Icones.De(c.Categorie), L.Nom(c.Categorie));
            }
            var autres = analyse.Outils.Where(o => !montres.Contains(o)).ToList();
            if (autres.Count > 0) Groupe(droite, L.T("Outils officiels", "Official tools"));
            foreach (var o in autres) Rangee(droite, o.Titre, o.Explication, Clair, Ouvrir(o));

            int bas = choix.Height - P(34 + 34);
            installer.Location = new Point(Droite - installer.Width, bas - P(21));
            installer.Click += (s, e) => MettreAJour(lignes.Where(x => x.Checked).Select(x => (MajPilote)x.Tag).ToList());
            var accord = Texte(rien ? "" : L.T("Installer vaut accord avec les licences.", "Installing means you accept the licenses."), "Barlow", 15, Gris, 0); accord.Location = new Point(P(Bord), bas + (P(34) - accord.PreferredHeight) / 2 - P(rien ? 0 : 5)); choix.Controls.Add(accord);
            choix.Controls.Add(installer);
            Monter();
        }

        void Enregistrer(string resume, string nom = null)
        {
            using (var d = new SaveFileDialog { FileName = nom ?? L.T("Résumé My Drivers.txt", "My Drivers summary.txt"), Filter = L.T("Fichier texte|*.txt", "Text file|*.txt"), InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, resume, new UTF8Encoding(true)); }
                catch (Exception e) { Demander(L.T("Ça n'a pas marché", "That didn't work"), e.Message); }
            }
        }

        // ---------------------------------------------------------------- Images des écrans (MyDrivers.exe --captures dossier), avec la démo

        public void Captures(string dossier)
        {
            Directory.CreateDirectory(dossier); immobile = true;
            var t0 = DateTime.Now; int etape = 0;
            var t = new System.Windows.Forms.Timer { Interval = 100 };
            Action<string> photo = nom => { moment.Attendre = true; Composer(false); using (var b = new Bitmap(Width, Height)) { DrawToBitmap(b, new Rectangle(0, 0, Width, Height)); b.Save(Path.Combine(dossier, nom), System.Drawing.Imaging.ImageFormat.Png); } etape++; };
            t.Tick += (s, e) =>
            {
                if ((DateTime.Now - t0).TotalSeconds > 60) Environment.Exit(3);
                if (etape == 0 && occupe && vitesse > 0.7) photo("0-analyse.png");
                else if (etape == 1 && !occupe && Pose) { photo("1-avant.png"); Choisir(); }
                else if (etape == 2) { photo("2-choisir.png"); EcranRetour(); photo("5-retour.png"); EcranSante(); photo("6-sante.png"); EcranFiche(); photo("15-fiche.png"); EcranAide(); photo("7-aide.png"); Options(); photo("13-options.png"); using (var q = new Boite(ech, L.T("Remettre l'ancien pilote ?", "Restore the older driver?"), L.T("GeForce RTX 3060 : version 561.09.\n\nL'écran, le son ou le réseau peuvent couper un instant.", "GeForce RTX 3060: version 561.09.\n\nThe screen, sound or network may cut out for a moment."), L.T("Remettre", "Restore"), L.T("Annuler", "Cancel"))) { q.Show(this); using (var b = new Bitmap(q.Width, q.Height)) { q.DrawToBitmap(b, new Rectangle(0, 0, q.Width, q.Height)); b.Save(Path.Combine(dossier, "14-question.png"), System.Drawing.Imaging.ImageFormat.Png); } } EcranHistorique(); photo("8-historique.png"); Choisir(); PleinEcran(true); photo("11-plein-choisir.png"); PleinEcran(false); etape = 3; actionPrincipale(); }
                else if (etape == 3 && progres > 0.4f) photo("3-pendant.png");
                else if (etape == 4 && !occupe && Pose) { photo("4-fin.png"); MontrerSoucis(null, new List<Souci> { new Souci { Texte = L.T("Le son ne répond plus (Realtek High Definition Audio).", "Sound no longer responds (Realtek High Definition Audio).") } }); photo("9-souci.png"); Bienvenue(); photo("10-bienvenue.png"); PleinEcran(true); photo("12-plein.png"); t.Stop(); Close(); }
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
            a.Graphique = a.Mises[0]; a.Graphique.Nouveautes = Nouveautes.Phrase(new List<string> { "Path of Exile 2", "Rayman Legends Retold", "Assetto Corsa EVO" }, 4); a.Graphique.Page = "https://www.nvidia.com/";
            f("Realtek High Definition Audio 6.0.9900.1", "Catalogue Microsoft", "6.0.9900.1", "SON", 41000000);
            f("Intel Wireless Wi-Fi 23.170.0.1", "Intel", "23.170.0.1", "WIFI", 0);
            a.Mises.Add(new MajPilote { Titre = "INTEL - System - 10.1.42.8", HardwareId = "SMB", Taille = 90000 });
            a.Mises.Add(new MajPilote { Titre = L.T("Exemple", "Example") + " - Firmware - 1.60", Classe = "Firmware", Taille = 16000000 });
            a.Mises.Add(new MajPilote { Titre = "Mozilla Firefox", UpdateId = "Mozilla.Firefox", Source = "Logiciel", Mode = ModeInstall.Logiciel, Avant = "144.0", Version = "146.0" });
            a.Mises.Add(new MajPilote { Titre = "Python 3.13", UpdateId = "Python.Python.3.13", Source = "Logiciel", Mode = ModeInstall.Logiciel, Avant = "3.13.1", Version = "3.13.9", ACocher = true });
            a.SiteFabricant = Moteur.SiteDe("", "", "Micro-Star International Co., Ltd.", "B660M");
            a.Releve = new List<Constat>
            {
                Sante.Place("C:", 38L << 30, 931L << 30, true),
                Sante.Disque("NVMe SSD", 0, 7, 0, false), Sante.Chaleur(L.Nom("Carte graphique"), 46, 87), Sante.Ram(16600000, 8100000),
                Reglages.Ecran(L.T("Ton écran", "Your screen"), new Reglages.Mode { Large = 2560, Haut = 1440, Hz = 60 }, new[] { new Reglages.Mode { Large = 2560, Haut = 1440, Hz = 144 } }),
                Reglages.Memoire(new List<Barrette> { new Barrette { Reference = "CMK16GX4M2B3600C18", Annoncee = 2133, Reelle = 2133 } }),
                Reglages.Bios("1.50", new DateTime(2023, 6, 12), "", "Intel(R) Core(TM) i5-12400F", 0, new DateTime(2026, 12, 26), a.SiteFabricant)
            };
            a.Superflus = new List<PiloteRange> { new PiloteRange { Fournisseur = "NVIDIA", Version = "32.0.15.6192", Taille = 1100L << 20 }, new PiloteRange { Fournisseur = "NVIDIA", Version = "32.0.15.5612", Taille = 1050L << 20 } };
            var gpu = a.Composants.First(x => x.Ids.Contains("GPU")); gpu.Classe = "DISPLAY";
            a.Releve.Add(Enquete.Dire(new Plantage { Code = 0x116, Fichier = "nvlddmkm.sys", Direct = true, Date = new DateTime(2026, 12, 25, 20, 4, 0), Appareil = gpu }, a, Anciens()));
            a.Outils = Moteur.OutilsPour("Micro-Star International Co., Ltd.", "MS-7D43", "Micro-Star International Co., Ltd.", "B660M (exemple)", "Intel(R) Core(TM) i5-12400F", a.Composants);
            Moteur.Marquer(a);
            a.Sante = Sante.Ranger(a.Releve.Concat(new[] { Menage.Bilan(a.Superflus) }));
            return a;
        }
    }
}
