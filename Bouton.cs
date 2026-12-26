using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace MesPilotes
{
    /// <summary>
    /// Boutons de l'application, dessinés par-dessus le décor : des aplats nets, sans lueur ni dégradé. Plein : l'action principale. Contour : l'action d'à côté.
    /// Touche : une commande du tableau de bord ou un lien, un simple mot. Rond : une icône seule. Ce sont de vrais boutons pour le clavier et les lecteurs d'écran.
    /// </summary>
    class Bouton : Button
    {
        public enum Genre { Plein, Contour, Touche, Rond, Reduire, Agrandir, Fermer }
        public readonly Genre Style;
        static readonly Color Encre = Color.FromArgb(28, 5, 16);
        public Action<Graphics, Control> Derriere;   // peint ce qu'il y a sous le bouton
        public Color Repos = Color.FromArgb(180, 194, 194);   // couleur d'une « Touche » non survolée
        public bool PleinEcran;                      // pour l'icône Agrandir
        Icone icone;
        float opacite = 1;                           // pour apparaître et disparaître avec le reste de l'écran
        float ech, chaleur;                          // chaleur : de 0 (au repos) à 1 (survolé)
        bool survol, appui;
        readonly Timer lueur = new Timer { Interval = 15 };

        public Bouton(float ech, Genre style, string texte, Icone icone = Icone.Aucune)
        {
            this.ech = ech; Style = style; this.icone = icone; Text = texte; AccessibleName = texte;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand; UseMnemonic = false; FlatStyle = FlatStyle.Flat; BackColor = Decor.Bord; Margin = new Padding(0);
            Mesurer();
            TextChanged += (s, e) => { AccessibleName = Text; Mesurer(); };
            MouseEnter += (s, e) => { survol = true; Allumer(); };
            MouseLeave += (s, e) => { survol = false; Allumer(); };
            MouseDown += (s, e) => { appui = true; Invalidate(); };
            MouseUp += (s, e) => { appui = false; Invalidate(); };
            VisibleChanged += (s, e) => { if (!Visible) { survol = appui = false; chaleur = 0; lueur.Stop(); } };
            lueur.Tick += (s, e) =>
            {
                chaleur = Math.Max(0, Math.Min(1, chaleur + (survol ? 0.16f : -0.12f)));
                if (chaleur == (survol ? 1 : 0)) lueur.Stop();
                Invalidate();
            };
        }

        protected override void Dispose(bool tout) { if (tout) lueur.Dispose(); base.Dispose(tout); }
        void Allumer() { if (SystemInformation.IsMenuAnimationEnabled) lueur.Start(); else { chaleur = survol ? 1 : 0; Invalidate(); } }

        public float Echelle { set { ech = value; Mesurer(); } }
        
        /// <summary>De 0 à 1. En dessous de 1, le bouton se fond dans le décor.</summary>
        public float Opacite { set { if (opacite == value) return; opacite = value; Invalidate(); } }

        /// <summary>Grand : à côté de l'action principale, à la même hauteur qu'elle.</summary>
        public bool Grand { set { grand = value; Mesurer(); } }
        bool grand;

        Font Police { get { return Style == Genre.Plein ? Polices.F("Barlow SemiBold", 18 * ech) : Polices.F("Barlow Medium", (grand ? 18 : 15) * ech); } }
        float PlaceIcone { get { return icone == Icone.Aucune ? 0 : (Texte == "" ? 0 : 26) * ech; } }
        string Texte { get { return Style == Genre.Rond ? "" : Text; } }

        /// <summary>Un nombre à signaler à côté du mot ; 0 pour rien.</summary>
        public int Pastille { set { if (pastille == value) return; pastille = value; Mesurer(); Invalidate(); } }
        int pastille;
        float PlacePastille { get { return pastille > 0 ? 29 * ech : 0; } }

        void Mesurer()
        {
            if (Style >= Genre.Reduire) { Size = new Size((int)(44 * ech), (int)(34 * ech)); return; }
            if (Style == Genre.Rond) { Size = new Size((int)(34 * ech), (int)(34 * ech)); return; }
            using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                float l = g.MeasureString(Text, Police, 9999, StringFormat.GenericTypographic).Width + PlaceIcone + PlacePastille;
                bool haut = Style == Genre.Plein || grand;
                Size = new Size((int)Math.Ceiling(l + (haut ? 68 : Style == Genre.Contour ? 34 : 0) * ech), (int)Math.Round((haut ? 55 : 34) * ech));
            }
        }

        public static GraphicsPath Gelule(RectangleF r, float rayon)
        {
            float d = Math.Min(2 * rayon, Math.Min(r.Width, r.Height)); var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
            return p;
        }

        /// <summary>Un rectangle aux coins continus : la courbe commence plus tôt et plus doucement que celle d'un cercle.</summary>
        public static GraphicsPath Lisse(RectangleF r, float rayon) { return Lisse(r, rayon, rayon); }
        public static GraphicsPath Lisse(RectangleF r, float haut, float bas)
        {
            var p = new GraphicsPath(); float x = r.X, y = r.Y, d = r.Right, b = r.Bottom, m = Math.Min(r.Width, r.Height) / 2;
            float a = Math.Min(m, haut * 1.35f), i = haut * 0.33f, c = Math.Min(m, bas * 1.35f), j = bas * 0.33f;
            if (haut > 0) { p.AddBezier(x, y + a, x, y + i, x + i, y, x + a, y); p.AddBezier(d - a, y, d - i, y, d, y + i, d, y + a); } else p.AddLine(x, y, d, y);
            if (bas > 0) { p.AddBezier(d, b - c, d, b - j, d - j, b, d - c, b); p.AddBezier(x + c, b, x + j, b, x, b - j, x, b - c); } else p.AddLine(d, b, x, b);
            p.CloseFigure(); return p;
        }

        protected override void OnPaint(PaintEventArgs e) { Peinture.Proteger(this, () => Tracer(e)); }

        void Tracer(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (Derriere != null) Derriere(g, this); else g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Color encre = Style == Genre.Plein ? Encre : ForeColor; float c = Enabled ? chaleur : 0;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1); float rayon = (Style == Genre.Rond ? 17 : Height > 40 * ech ? 13 : 8) * ech;
            if (appui && Enabled && Style <= Genre.Contour) r.Inflate(-ech, -ech);   // s'enfonce à peine sous le doigt
            if (Style == Genre.Plein)
            {
                Color fond = !Enabled ? Color.FromArgb(38, 51, 57) : appui ? Decor.Mel(Decor.Rose, Color.Black, 0.12f) : Decor.Mel(Decor.Rose, Color.White, 0.18f * c);
                using (var p = Lisse(r, rayon)) using (var b = new SolidBrush(Fondu(fond))) g.FillPath(b, p);
            }
            else if (Style == Genre.Contour || Style == Genre.Rond)
                using (var p = Style == Genre.Rond ? Gelule(r, rayon) : Lisse(r, rayon))
                {
                    // Sur le décor, un verre sombre au bord à peine marqué ; sur une page, un aplat un peu plus clair que le fond.
                    Color fond = Derriere != null ? Decor.Mel(Color.FromArgb(165, 10, 18, 22), Color.FromArgb(220, 44, 57, 63), appui ? 0.4f : c) : Decor.Mel(Color.FromArgb(37, 51, 57), Color.FromArgb(56, 73, 80), appui ? 0.4f : c);
                    using (var b = new SolidBrush(Fondu(fond))) g.FillPath(b, p);
                    if (Derriere != null) using (var s = new Pen(Fondu(Color.FromArgb((int)(34 + 34 * c), Decor.Ivoire)), Math.Max(1, ech))) g.DrawPath(s, p);
                }
            else if (Style == Genre.Touche) encre = Decor.Mel(Repos, Decor.Ivoire, c);
            else if (c > 0)
                using (var b = new SolidBrush(Fondu(Color.FromArgb((int)((Style == Genre.Fermer ? 225 : 34) * c), Style == Genre.Fermer ? Color.FromArgb(196, 43, 58) : Decor.Ivoire)))) g.FillRectangle(b, 0, 0, Width, Height);
            if (!Enabled) encre = Style == Genre.Plein ? Color.FromArgb(159, 176, 179) : Color.FromArgb(120, encre);
            encre = Fondu(encre);

            if (Style >= Genre.Reduire) Fenetrage(g, encre);
            else
                using (var b = new SolidBrush(encre))
                {
                    var t = g.MeasureString(Texte, Police, 9999, StringFormat.GenericTypographic);
                    float x = (Width - t.Width - PlaceIcone - PlacePastille) / 2, y = (Height - t.Height) / 2, i = 18 * ech;
                    if (icone != Icone.Aucune) Icones.Dessiner(g, icone, encre, Style == Genre.Rond ? (Width - i) / 2 : x, (Height - i) / 2, i);
                    g.DrawString(Texte, Police, b, x + PlaceIcone, y, StringFormat.GenericTypographic);
                    if (pastille > 0)
                    {
                        float h = 21 * ech, px = x + PlaceIcone + t.Width + 8 * ech, py = (Height - h) / 2;
                        using (var f = new SolidBrush(Fondu(Color.FromArgb(255, 178, 122)))) g.FillEllipse(f, px, py, h, h);
                        using (var n = new SolidBrush(Fondu(Color.FromArgb(38, 20, 8)))) using (var m = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            g.DrawString(pastille > 9 ? "9+" : pastille.ToString(), Polices.F("Barlow SemiBold", 13 * ech), n, px + h / 2, py + h / 2, m);
                    }
                }
            if (Focused && ShowFocusCues)
                using (var p = Lisse(RectangleF.Inflate(r, -3 * ech, -3 * ech), Style == Genre.Touche ? 0 : rayon - 3 * ech)) using (var s = new Pen(Style == Genre.Plein ? Encre : Color.FromArgb(255, 217, 160), 1.5f * ech)) g.DrawPath(s, p);
        }

        Color Fondu(Color x) { return opacite >= 1 ? x : Color.FromArgb((int)(x.A * Math.Max(0, opacite)), x); }

        void Fenetrage(Graphics g, Color encre)
        {
            float c = Width / 2f, h = Height / 2f, d = 5 * ech;
            using (var s = new Pen(encre, 1.3f * ech) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                if (Style == Genre.Reduire) g.DrawLine(s, c - d, h, c + d, h);
                else if (Style == Genre.Fermer) { g.DrawLine(s, c - d, h - d, c + d, h + d); g.DrawLine(s, c + d, h - d, c - d, h + d); }
                else
                    foreach (int sx in new[] { -1, 1 }) foreach (int sy in new[] { -1, 1 })
                    {
                        // Quatre coins, tournés vers l'extérieur pour agrandir, vers l'intérieur pour réduire.
                        float loin = d * 1.05f, pres = d * 0.35f, a = PleinEcran ? pres : loin, b = PleinEcran ? loin : pres;
                        g.DrawLines(s, new[] { new PointF(c + sx * b, h + sy * a), new PointF(c + sx * a, h + sy * a), new PointF(c + sx * a, h + sy * b) });
                    }
        }
    }
}
