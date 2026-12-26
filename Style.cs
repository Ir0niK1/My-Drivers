using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace MesPilotes
{
    /// <summary>
    /// Un dessin peut échouer un instant, par exemple quand Windows change le pilote de l'écran. Windows Forms barre alors l'élément d'une croix rouge
    /// jusqu'à la fermeture. Ici l'élément est redessiné peu après, et l'erreur exacte est notée pour le résumé d'« Aide ».
    /// </summary>
    static class Peinture
    {
        static readonly System.Collections.Generic.List<string> incidents = new System.Collections.Generic.List<string>();
        static readonly System.Collections.Generic.HashSet<Control> enAttente = new System.Collections.Generic.HashSet<Control>();

        public static string[] Incidents { get { return incidents.ToArray(); } }

        public static void Proteger(Control c, Action dessin)
        {
            try { dessin(); }
            catch (Exception e)
            {
                var ou = new System.Diagnostics.StackTrace(e).GetFrames();
                string quoi = c.GetType().Name + ", " + e.GetType().Name + ", " + e.Message + " (" + string.Join(" < ", (ou ?? new System.Diagnostics.StackFrame[0]).Take(4).Select(x => x.GetMethod().Name)) + ")";
                if (incidents.Count < 20 && !incidents.Any(x => x.EndsWith(quoi))) incidents.Add(DateTime.Now.ToString("HH:mm:ss") + " " + quoi);
                if (!enAttente.Add(c)) return;
                var t = new Timer { Interval = 250 };
                t.Tick += (s, a) => { t.Dispose(); enAttente.Remove(c); if (!c.IsDisposed) c.Invalidate(); };
                t.Start();
            }
        }
    }

    /// <summary>Un texte posé au pixel près, lissé même si Windows ne lisse pas les siens.</summary>
    class Mot : Label
    {
        public Mot() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); UseMnemonic = false; Margin = new Padding(0); AutoSize = true; }

        public override Size GetPreferredSize(Size place)
        {
            using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                var t = g.MeasureString(Text, Font, MaximumSize.Width > 0 ? MaximumSize.Width : 99999, StringFormat.GenericTypographic);
                return new Size((int)Math.Ceiling(t.Width) + 1, (int)Math.Ceiling(t.Height) + 1);
            }
        }

        protected override void OnPaint(PaintEventArgs e) { Peinture.Proteger(this, () => Tracer(e)); }

        void Tracer(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor); e.Graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
            using (var b = new SolidBrush(ForeColor)) e.Graphics.DrawString(Text, Font, b, new RectangleF(0, 0, (MaximumSize.Width > 0 ? MaximumSize.Width : Width) + 1, Height + 2), StringFormat.GenericTypographic);
        }
    }

    /// <summary>
    /// Les listes sont posées sur des blocs arrondis, un peu plus clairs que la page. Les lignes qui se suivent forment un seul bloc :
    /// la première porte les coins du haut, la dernière ceux du bas, et un filet les sépare à partir du texte.
    /// </summary>
    static class Bloc
    {
        public static readonly Color Fond = Color.FromArgb(17, 27, 32), Survol = Color.FromArgb(24, 36, 42), Filet = Color.FromArgb(35, 48, 54), Case = Color.FromArgb(32, 45, 51);

        static bool Suit(Control c, int pas)
        {
            if (c.Parent == null) return false;
            int i = c.Parent.Controls.GetChildIndex(c) + pas; if (i < 0 || i >= c.Parent.Controls.Count) return false;
            var v = c.Parent.Controls[i]; var r = v as Rang; return v is Ligne || (r != null && !r.Seul);
        }

        public static void Peindre(Graphics g, Control c, float ech, Color fond, bool seul, bool suite, float retrait)
        {
            g.Clear(Decor.Bord); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            bool avant = !seul && Suit(c, -1), apres = !seul && Suit(c, 1);
            using (var p = Bouton.Lisse(new RectangleF(0, 0, c.Width, c.Height), avant ? 0 : 13 * ech, apres ? 0 : 13 * ech)) using (var b = new SolidBrush(fond)) g.FillPath(b, p);
            if (avant && !suite) using (var b = new SolidBrush(Filet)) g.FillRectangle(b, retrait, 0, c.Width - retrait, Math.Max(1, (int)ech));
        }
    }

    /// <summary>Une ligne de liste, avec une icône à gauche s'il y en a une. Si elle mène quelque part, toute la ligne se clique.</summary>
    class Rang : Panel
    {
        public Icone Icone;
        public Color Teinte = Color.FromArgb(195, 208, 207);
        public bool Seul, Suite;                    // Seul : un bloc à lui tout seul. Suite : sans filet, dans la continuité de la ligne d'avant.
        public float Marge = 21;
        public Bouton Mene;                         // le bouton que déclenche un clic n'importe où sur la ligne
        protected readonly float ech;
        bool survol;

        public Rang(float ech)
        {
            this.ech = ech; BackColor = Bloc.Fond;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>Toute la ligne réagit à la souris, comme si le bouton la couvrait.</summary>
        public void Mener(Bouton b)
        {
            Mene = b; Cursor = Cursors.Hand; EventHandler change = (s, e) => Survoler();
            MouseEnter += change; MouseLeave += change; Click += (s, e) => b.PerformClick();
            foreach (Control c in Controls) { c.MouseEnter += change; c.MouseLeave += change; if (c != b) { c.Cursor = Cursors.Hand; c.Click += (s, e) => b.PerformClick(); } }
        }

        void Survoler()
        {
            if (IsDisposed) return;
            bool dessus = ClientRectangle.Contains(PointToClient(MousePosition)); if (dessus == survol) return;
            survol = dessus; BackColor = survol ? Bloc.Survol : Bloc.Fond;
            foreach (Control c in Controls) c.BackColor = BackColor;
        }

        protected override void OnPaint(PaintEventArgs e) { Peinture.Proteger(this, () => Tracer(e)); }

        void Tracer(PaintEventArgs e)
        {
            var g = e.Graphics; float c = 34 * ech, y = (Height - c) / 2, i = 21 * ech;
            Bloc.Peindre(g, this, ech, BackColor, Seul, Suite, (Marge + (Icone == Icone.Aucune ? 0 : 47)) * ech);
            if (Icone == Icone.Aucune) return;
            using (var p = Bouton.Lisse(new RectangleF(Marge * ech, y, c, c), 8 * ech)) using (var b = new SolidBrush(Bloc.Case)) g.FillPath(b, p);
            Icones.Dessiner(g, Icone, Teinte, Marge * ech + (c - i) / 2, y + (c - i) / 2, i);
        }
    }

    /// <summary>Un point de santé, comme un cadran de tableau de bord : des graduations, une aiguille.</summary>
    class Cadran : Rang
    {
        const float Rond = 89, Espace = 21;
        readonly Constat c; readonly Color teinte;

        public Cadran(float ech, Constat c, Color teinte, int largeur, Bouton bouton) : base(ech)
        {
            this.c = c; this.teinte = teinte; Seul = true; Width = largeur; Margin = new Padding(0);
            AccessibleName = c.Titre + ". " + c.Texte; AccessibleRole = AccessibleRole.StaticText;
            using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                float h = Espace * ech + Titre(g) + 5 * ech + g.MeasureString(c.Texte, Polices.F("Barlow", 15 * ech), (int)LargeurTexte, StringFormat.GenericTypographic).Height;
                if (bouton != null) { bouton.BackColor = Bloc.Fond; bouton.Location = new Point((int)XTexte, (int)(h + 13 * ech)); Controls.Add(bouton); h += bouton.Height + 13 * ech; }
                Height = (int)Math.Max(h + Espace * ech, (Rond + 2 * Espace) * ech);
            }
        }

        float XTexte { get { return (Espace + Rond + 21) * ech; } }
        float LargeurTexte { get { return Width - XTexte - 21 * ech; } }
        float Titre(Graphics g) { return g.MeasureString(c.Titre, Polices.F("Barlow SemiBold", 18 * ech), (int)LargeurTexte, StringFormat.GenericTypographic).Height; }

        protected override void OnPaint(PaintEventArgs e) { Peinture.Proteger(this, () => Tracer(e)); }

        void Tracer(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float d = Rond * ech, cx = Espace * ech + d / 2, cy = Espace * ech + d / 2, bord = d / 2 - ech;
            bool mesure = c.Jauge >= 0; float jauge = (float)Math.Max(0, Math.Min(1, c.Jauge));
            // 22 graduations, une grande toutes les 3 ; elles s'allument jusqu'à la valeur.
            for (int i = 0; i < 22; i++)
            {
                float t = i / 21f; bool grande = i % 3 == 0, allumee = !mesure || t <= jauge + 0.001f; double a = (135 + 270 * t) * Math.PI / 180;
                float x = (float)Math.Cos(a), y = (float)Math.Sin(a), long_ = (grande ? 8 : 5) * ech;
                using (var s = new Pen(allumee ? (mesure ? teinte : Color.FromArgb(150, teinte)) : Color.FromArgb(52, 70, 76), (grande ? 1.8f : 1.2f) * ech)) g.DrawLine(s, cx + x * bord, cy + y * bord, cx + x * (bord - long_), cy + y * (bord - long_));
            }
            if (mesure)
            {
                double a = (135 + 270 * jauge) * Math.PI / 180; float x = (float)Math.Cos(a), y = (float)Math.Sin(a);
                using (var s = new Pen(teinte, 2 * ech)) g.DrawLine(s, cx + x * (bord - 21 * ech), cy + y * (bord - 21 * ech), cx + x * (bord - 3 * ech), cy + y * (bord - 3 * ech));
                Centre(g, c.Valeur, "Barlow Medium", 18, cx, cy, Decor.Ivoire);
            }
            else if (c.Valeur != "") Centre(g, c.Valeur, "Barlow Medium", 27, cx, cy, teinte);
            else if (c.Niveau != Niveau.Bon) Centre(g, c.Niveau == Niveau.Inconnu ? "?" : "!", "Barlow Medium", 27, cx, cy, teinte);
            else using (var s = new Pen(teinte, 2 * ech) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(s, new[] { new PointF(cx - d * .11f, cy + d * .01f), new PointF(cx - d * .03f, cy + d * .09f), new PointF(cx + d * .12f, cy - d * .08f) });
            float h = Titre(g);
            using (var b = new SolidBrush(Decor.Ivoire)) g.DrawString(c.Titre, Polices.F("Barlow SemiBold", 18 * ech), b, new RectangleF(XTexte, Espace * ech, LargeurTexte, h + 2), StringFormat.GenericTypographic);
            using (var b = new SolidBrush(Color.FromArgb(180, 194, 194))) g.DrawString(c.Texte, Polices.F("Barlow", 15 * ech), b, new RectangleF(XTexte, (Espace + 5) * ech + h, LargeurTexte, Height), StringFormat.GenericTypographic);
        }

        void Centre(Graphics g, string s, string police, float taille, float x, float y, Color teinte)
        {
            using (var f = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var b = new SolidBrush(teinte)) g.DrawString(s, Polices.F(police, taille * ech), b, x, y, f);
        }
    }

    /// <summary>Interrupteur : le bouton glisse d'un côté à l'autre pendant que la couleur monte.</summary>
    class Bascule : CheckBox
    {
        readonly float ech; float place; readonly Timer glisse = new Timer { Interval = 15 };
        public Bascule(float ech, bool oui)
        {
            this.ech = ech; Checked = oui; place = oui ? 1 : 0; AutoSize = false; Size = new Size((int)(55 * ech), (int)(34 * ech)); Cursor = Cursors.Hand; BackColor = Bloc.Fond; Text = "";
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            CheckedChanged += (s, e) => { if (SystemInformation.IsMenuAnimationEnabled && Visible) glisse.Start(); else { place = Checked ? 1 : 0; Invalidate(); } };
            glisse.Tick += (s, e) => { place = Math.Max(0, Math.Min(1, place + (Checked ? 0.11f : -0.11f))); if (place == (Checked ? 1 : 0)) glisse.Stop(); Invalidate(); };
        }

        protected override void Dispose(bool tout) { if (tout) glisse.Dispose(); base.Dispose(tout); }
        protected override void OnPaint(PaintEventArgs e) { Peinture.Proteger(this, () => Tracer(e)); }

        void Tracer(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float l = 47 * ech, h = 28 * ech, x = Width - l, y = (Height - h) / 2, d = 23 * ech, m = (h - d) / 2, t = Decor.Doux(place); float vif = Enabled ? 1 : 0.4f;
            using (var p = Bouton.Gelule(new RectangleF(x, y, l, h), h))
            {
                using (var b = new SolidBrush(Decor.Mel(BackColor, Decor.Mel(Color.FromArgb(58, 74, 81), Decor.Rose, t), vif))) g.FillPath(b, p);
                if (Focused && ShowFocusCues) using (var s = new Pen(Color.FromArgb(255, 217, 160), 1.5f * ech)) g.DrawPath(s, p);
            }
            float bx = x + m + t * (l - d - 2 * m);
            using (var b = new SolidBrush(Color.FromArgb((int)(50 * vif), 0, 0, 0))) g.FillEllipse(b, bx - 0.5f * ech, y + m + ech, d + ech, d);   // l'ombre du bouton
            using (var b = new SolidBrush(Decor.Mel(BackColor, Decor.Ivoire, vif))) g.FillEllipse(b, bx, y + m, d, d);
        }
    }

    /// <summary>
    /// Une zone qui défile, sans la barre de Windows : un trait fin à droite, sans rail, qui s'épaissit sous la souris. Molette, clavier et glisser.
    /// Ce qu'on y met va dans « Liste ».
    /// </summary>
    class Defileur : Panel
    {
        class Colonne : FlowLayoutPanel
        {
            public Colonne() { SetStyle(ControlStyles.OptimizedDoubleBuffer, true); }
        }

        class Barre : Control
        {
            public Barre() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); SetStyle(ControlStyles.Selectable, false); TabStop = false; }
        }

        public readonly FlowLayoutPanel Liste = new Colonne { WrapContents = false, FlowDirection = FlowDirection.TopDown, AutoSize = false, BackColor = Decor.Bord, Margin = new Padding(0) };
        public const float PlaceBarre = 21;
        readonly Barre barre = new Barre { BackColor = Decor.Bord };
        readonly Timer glisse = new Timer { Interval = 15 };
        readonly float ech;
        float position, but; int prise = -1; bool survol;

        public Defileur(float ech, Rectangle place)
        {
            this.ech = ech; Bounds = place; BackColor = Decor.Bord;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            Liste.Bounds = new Rectangle(0, 0, place.Width - (int)(PlaceBarre * ech), place.Height);
            barre.Bounds = new Rectangle(place.Width - (int)(13 * ech), 0, (int)(13 * ech), place.Height);
            Controls.Add(barre); Controls.Add(Liste);
            Liste.Layout += (s, e) => Ajuster();
            Liste.ControlAdded += (s, e) => { Suivre(e.Control); Ajuster(); };
            glisse.Tick += (s, e) =>
            {
                position += (but - position) * 0.28f;
                if (Math.Abs(but - position) < 0.6f) { position = but; glisse.Stop(); }
                Poser();
            };
            barre.Paint += (s, e) => Peinture.Proteger(barre, () => Peindre(e.Graphics));
            barre.MouseEnter += (s, e) => { survol = true; barre.Invalidate(); };
            barre.MouseLeave += (s, e) => { survol = false; barre.Invalidate(); };
            barre.MouseDown += (s, e) =>
            {
                var p = Poignee();
                if (e.Y >= p.Top && e.Y <= p.Bottom) prise = (int)(e.Y - p.Top); else Aller(but + Math.Sign(e.Y - p.Top) * Height * 0.9f);
            };
            barre.MouseMove += (s, e) =>
            {
                if (prise < 0) return;
                float course = Height - Poignee().Height; if (course <= 0) return;
                position = but = Borner((e.Y - prise) / course * Reste); Poser();
            };
            barre.MouseUp += (s, e) => { prise = -1; barre.Invalidate(); };
        }

        protected override void Dispose(bool tout) { if (tout) glisse.Dispose(); base.Dispose(tout); }

        public Color Fond { set { BackColor = Liste.BackColor = barre.BackColor = value; } }

        int Contenu { get { int b = 0; foreach (Control c in Liste.Controls) b = Math.Max(b, c.Bottom + c.Margin.Bottom); return b; } }
        float Reste { get { return Math.Max(0, Liste.Height - Height); } }
        float Borner(float y) { return Math.Max(0, Math.Min(Reste, y)); }

        void Ajuster()
        {
            int h = Math.Max(Height, Contenu); if (Liste.Height != h) Liste.Height = h;
            barre.Visible = Reste > 0; TabStop = Reste > 0;
        }

        /// <summary>L'élément qui prend le clavier est amené à l'écran ; la molette marche au-dessus de n'importe quel élément.</summary>
        void Suivre(Control c)
        {
            c.Enter += (s, e) =>
            {
                int y = c.Top, bas = c.Bottom;
                if (y < but) Aller(y - 21 * ech); else if (bas > but + Height) Aller(bas - Height + 21 * ech);
            };
        }

        void Aller(float y)
        {
            but = Borner(y);
            if (SystemInformation.IsMenuAnimationEnabled) glisse.Start(); else { position = but; Poser(); }
        }

        void Poser() { Liste.Top = -(int)Math.Round(position); barre.Invalidate(); Update(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Aller(but - e.Delta / 120f * 89 * ech);
            var h = e as HandledMouseEventArgs; if (h != null) h.Handled = true;
        }

        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            float pas = e.KeyCode == Keys.Down ? 55 * ech : e.KeyCode == Keys.Up ? -55 * ech : e.KeyCode == Keys.PageDown ? Height * 0.9f : e.KeyCode == Keys.PageUp ? -Height * 0.9f : e.KeyCode == Keys.End ? 1e6f : e.KeyCode == Keys.Home ? -1e6f : 0;
            if (pas != 0) { Aller(but + pas); e.Handled = true; }
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); barre.Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); barre.Invalidate(); }

        RectangleF Poignee()
        {
            float h = Math.Max(34 * ech, Height * (float)Height / Math.Max(Height, Liste.Height)), y = Reste <= 0 ? 0 : (Height - h) * position / Reste;
            return new RectangleF(0, y, barre.Width, h);
        }

        void Peindre(Graphics g)
        {
            g.Clear(barre.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            bool vif = survol || prise >= 0 || Focused; float l = (vif ? 6 : 3) * ech; var p = Poignee();
            using (var c = Bouton.Gelule(new RectangleF((barre.Width - l) / 2, p.Y, l, p.Height), l)) using (var b = new SolidBrush(vif ? Color.FromArgb(130, 148, 153) : Color.FromArgb(66, 82, 88))) g.FillPath(b, c);
        }
    }

    /// <summary>Passe d'une page à l'autre en fondu : montre l'ancienne, puis la nouvelle qui apparaît par-dessus.</summary>
    class Relais : Control
    {
        const double Duree = 0.18;
        readonly int[] avant; int[] apres; readonly Toile toile; readonly Timer images = new Timer { Interval = 15 }; DateTime debut; Action fini;

        public Relais(Bitmap page)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true); SetStyle(ControlStyles.Selectable, false); TabStop = false;
            Size = page.Size; toile = new Toile(page.Width, page.Height); avant = Lire(page); Meler(0);
            images.Tick += (s, e) =>
            {
                double t = (DateTime.Now - debut).TotalSeconds / Duree;
                if (t >= 1) { images.Stop(); fini(); return; }
                Meler((int)(256 * Decor.Doux((float)t))); Invalidate(); Update();
            };
        }

        public void Vers(Bitmap page, Action fini) { apres = Lire(page); this.fini = fini; debut = DateTime.Now; images.Start(); }

        static int[] Lire(Bitmap b)
        {
            var p = new int[b.Width * b.Height]; var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try { for (int y = 0; y < b.Height; y++) System.Runtime.InteropServices.Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), p, y * b.Width, b.Width); } finally { b.UnlockBits(d); }
            return p;
        }

        void Meler(int k)
        {
            int l = Width, h = Height; var a = avant; var n = apres ?? avant;
            toile.Ecrire(h, (bits, pas) => System.Threading.Tasks.Parallel.For(0, h, () => new int[l], (y, etat, ligne) =>
            {
                for (int x = 0, i = y * l; x < l; x++, i++)
                {
                    int u = a[i], v = n[i]; if (u == v) { ligne[x] = u | -16777216; continue; }
                    int rb = u & 0xFF00FF, ve = u & 0xFF00;
                    ligne[x] = -16777216 | ((rb + (((v & 0xFF00FF) - rb) * k >> 8)) & 0xFF00FF) | ((ve + (((v & 0xFF00) - ve) * k >> 8)) & 0xFF00);
                }
                System.Runtime.InteropServices.Marshal.Copy(ligne, 0, new IntPtr(bits.ToInt64() + (long)y * pas), l); return ligne;
            }, ligne => { }));
        }

        protected override void OnPaint(PaintEventArgs e) { Peinture.Proteger(this, () => toile.Montrer(e.Graphics, e.ClipRectangle)); }
        protected override void Dispose(bool tout) { if (tout) { images.Dispose(); toile.Dispose(); } base.Dispose(tout); }
    }

    /// <summary>Message ou question, dans le style de l'application au lieu de la boîte grise de Windows.</summary>
    class Boite : Form
    {
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr h, int attribut, ref int valeur, int taille);

        /// <summary>Vrai si la personne a choisi oui. Sans « non », c'est un simple message.</summary>
        public static bool Montrer(Form parent, float ech, string titre, string texte, string oui, string non)
        {
            using (var b = new Boite(ech, titre, texte, oui, non)) return b.ShowDialog(parent) == DialogResult.Yes;
        }

        public Boite(float ech, string titre, string texte, string oui, string non)
        {
            Func<float, int> P = x => (int)Math.Round(x * ech);
            AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent; BackColor = Bloc.Fond; Text = titre; AccessibleDescription = texte;
            SetStyle(ControlStyles.ResizeRedraw, true); DoubleBuffered = true;
            int large = P(550), utile = large - 2 * P(34);
            Func<string, string, float, Color, int, Label> mots = (s, police, taille, c, l) => new Mot { Font = Polices.F(police, taille * ech), ForeColor = c, BackColor = Bloc.Fond, MaximumSize = new Size(l, 0), Text = s };
            var t = mots(titre, "Barlow Medium", 27, Decor.Ivoire, utile); t.Location = new Point(P(34), P(34)); Controls.Add(t);
            var m = mots(texte.Replace("\r", ""), "Barlow", 17, Color.FromArgb(195, 208, 207), utile - P(Defileur.PlaceBarre));
            int haut = Math.Min(m.GetPreferredSize(Size.Empty).Height + P(5), P(340));
            var zone = new Defileur(ech, new Rectangle(P(34), P(34) + t.PreferredHeight + P(13), utile, haut)); zone.Fond = Bloc.Fond; zone.Liste.Controls.Add(m); Controls.Add(zone);
            var b1 = new Bouton(ech, Bouton.Genre.Plein, oui) { BackColor = Bloc.Fond, DialogResult = DialogResult.Yes };
            int y = zone.Bottom + P(34);
            ClientSize = new Size(large, y + b1.Height + P(34));
            b1.Location = new Point(large - P(34) - b1.Width, y); Controls.Add(b1); AcceptButton = b1; CancelButton = b1;
            if (non != null)
            {
                var b2 = new Bouton(ech, Bouton.Genre.Contour, non) { ForeColor = Decor.Ivoire, BackColor = Bloc.Fond, Grand = true, DialogResult = DialogResult.No };
                b2.Location = new Point(b1.Left - P(13) - b2.Width, y); Controls.Add(b2); CancelButton = b2; AcceptButton = b2; ActiveControl = b2;   // Entrée ne doit pas lancer une action par surprise
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int rond = 2; DwmSetWindowAttribute(Handle, 33, ref rond, 4); } catch (Exception) { }
        }

        protected override void OnPaint(PaintEventArgs e) { Peinture.Proteger(this, () => Tracer(e)); }

        void Tracer(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var s = new Pen(Color.FromArgb(52, 66, 71))) e.Graphics.DrawRectangle(s, 0, 0, Width - 1, Height - 1);
        }
    }
}
