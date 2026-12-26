using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace MesPilotes
{
    public enum Icone { Aucune, Note, Retour }

    /// <summary>
    /// Boutons de l'application, dessinés par-dessus le décor : des aplats nets, sans lueur ni dégradé. Plein : l'action principale. Contour : l'action d'à côté.
    /// Touche : une commande du tableau de bord, un mot souligné au survol. Ce sont de vrais boutons pour le clavier et les lecteurs d'écran.
    /// </summary>
    class Bouton : Button
    {
        public enum Genre { Plein, Contour, Touche, Reduire, Agrandir, Fermer }
        public readonly Genre Style;
        static readonly Color Encre = Color.FromArgb(28, 5, 16);
        public Action<Graphics, Control> Derriere;   // peint ce qu'il y a sous le bouton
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
        float PlaceIcone { get { return icone == Icone.Aucune ? 0 : 24 * ech; } }

        void Mesurer()
        {
            if (Style >= Genre.Reduire) { Size = new Size((int)(44 * ech), (int)(34 * ech)); return; }
            using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                float l = g.MeasureString(Text, Police, 9999, StringFormat.GenericTypographic).Width + PlaceIcone;
                bool haut = Style == Genre.Plein || grand;
                Size = new Size((int)Math.Ceiling(l + (haut ? 68 : Style == Genre.Contour ? 42 : 0) * ech), (int)Math.Round((haut ? 55 : 34) * ech));
            }
        }

        public static GraphicsPath Gelule(RectangleF r, float rayon)
        {
            float d = Math.Min(2 * rayon, Math.Min(r.Width, r.Height)); var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e) { Peinture.Proteger(this, () => Tracer(e)); }

        void Tracer(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (Derriere != null) Derriere(g, this); else g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Color encre = Style == Genre.Plein ? Encre : ForeColor; float c = Enabled ? chaleur : 0;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            if (Style == Genre.Plein)
            {
                Color fond = !Enabled ? Color.FromArgb(62, 77, 82) : appui ? Decor.Mel(Decor.Rose, Color.Black, 0.12f) : Decor.Mel(Decor.Rose, Color.White, 0.22f * c);
                using (var p = Gelule(r, 3 * ech)) using (var b = new SolidBrush(Fondu(fond))) g.FillPath(b, p);
            }
            else if (Style == Genre.Contour)
                using (var p = Gelule(r, 3 * ech))
                {
                    // Un verre sombre garde le texte lisible sur le décor ; au survol, il s'éclaire à peine et son bord ressort.
                    using (var b = new SolidBrush(Fondu(Decor.Mel(Color.FromArgb(150, 8, 15, 19), Color.FromArgb(215, 40, 52, 57), appui ? 0.5f : c)))) g.FillPath(b, p);
                    using (var s = new Pen(Fondu(Color.FromArgb((int)((Enabled ? 62 : 30) + 130 * c), Decor.Ivoire)), Math.Max(1, ech))) g.DrawPath(s, p);
                }
            else if (Style == Genre.Touche)
            {
                encre = Decor.Mel(Color.FromArgb(159, 176, 179), Decor.Ivoire, c);
                if (c > 0) using (var b = new SolidBrush(Fondu(Decor.Rose))) g.FillRectangle(b, 0, Height - 3 * ech, Width * c, Math.Max(1, 1.5f * ech));
            }
            else if (c > 0)
                using (var b = new SolidBrush(Fondu(Color.FromArgb((int)((Style == Genre.Fermer ? 225 : 34) * c), Style == Genre.Fermer ? Color.FromArgb(196, 43, 58) : Decor.Ivoire)))) g.FillRectangle(b, 0, 0, Width, Height);
            if (!Enabled) encre = Style == Genre.Plein ? Color.FromArgb(159, 176, 179) : Color.FromArgb(120, encre);
            encre = Fondu(encre);

            if (Style >= Genre.Reduire) Fenetrage(g, encre);
            else
                using (var b = new SolidBrush(encre))
                {
                    var t = g.MeasureString(Text, Police, 9999, StringFormat.GenericTypographic);
                    float x = (Width - t.Width - PlaceIcone) / 2, y = (Height - t.Height) / 2;
                    if (icone != Icone.Aucune) Dessiner(g, encre, x, y + (t.Height - 17 * ech) / 2);
                    g.DrawString(Text, Police, b, x + PlaceIcone, y, StringFormat.GenericTypographic);
                }
            if (Focused && ShowFocusCues)
                using (var p = Gelule(RectangleF.Inflate(r, -3 * ech, -3 * ech), 2 * ech)) using (var s = new Pen(Style == Genre.Plein ? Encre : Color.FromArgb(255, 217, 160), 1.5f * ech)) g.DrawPath(s, p);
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

        /// <summary>Icônes au trait, dans un carré de 17.</summary>
        void Dessiner(Graphics g, Color encre, float x, float y)
        {
            var avant = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(ech, ech);
            using (var s = new Pen(encre, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var b = new SolidBrush(encre))
                switch (icone)
                {
                    case Icone.Note: g.DrawLines(s, new[] { new PointF(6, 13), new PointF(6, 3.4f), new PointF(14.4f, 1.8f), new PointF(14.4f, 11.4f) }); g.FillEllipse(b, 1.6f, 11, 5.2f, 4.2f); g.FillEllipse(b, 10, 9.4f, 5.2f, 4.2f); break;
                    case Icone.Retour: g.DrawLine(s, 2, 8.5f, 15, 8.5f); g.DrawLines(s, new[] { new PointF(7, 3.5f), new PointF(2, 8.5f), new PointF(7, 13.5f) }); break;
                }
            g.Restore(avant);
        }
    }
}
