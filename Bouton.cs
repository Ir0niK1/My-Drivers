using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace MesPilotes
{
    public enum Icone { Aucune, Sante, Reglages, Analyse, Aide, Note, Retour }

    /// <summary>
    /// Boutons de l'application, dessinés par-dessus le décor. Plein : l'enseigne allumée. Contour : l'action d'à côté, qui s'éclaire comme un phare.
    /// Touche : une commande du tableau de bord, avec son voyant. Ce sont de vrais boutons pour le clavier et les lecteurs d'écran.
    /// </summary>
    class Bouton : Button
    {
        public enum Genre { Plein, Contour, Touche, Reduire, Agrandir, Fermer }
        public readonly Genre Style;
        public Color Teinte = Decor.Rose, Encre = Color.FromArgb(28, 5, 16);
        public Action<Graphics, Control> Derriere;   // peint ce qu'il y a sous le bouton
        public bool PleinEcran;                      // pour l'icône Agrandir
        Icone icone;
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
        public Icone Image2 { set { icone = value; Mesurer(); } }

        /// <summary>Place gardée autour du bouton pour sa lumière, en pixels.</summary>
        public int Marge { get { return Style == Genre.Plein ? (int)(14 * ech) : 0; } }

        Font Police { get { return Style == Genre.Plein ? Polices.F("Barlow SemiBold", 19 * ech) : Polices.F("Barlow Medium", (Style == Genre.Contour ? 16 : 15) * ech); } }
        float PlaceIcone { get { return icone == Icone.Aucune ? 0 : 25 * ech; } }

        void Mesurer()
        {
            if (Style >= Genre.Reduire) { Size = new Size((int)(44 * ech), (int)(44 * ech)); return; }
            using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                float l = g.MeasureString(Text, Police, 9999, StringFormat.GenericTypographic).Width + PlaceIcone;
                Size = Style == Genre.Plein ? new Size((int)(l + 60 * ech) + 2 * Marge, (int)(54 * ech) + 2 * Marge) : new Size((int)(l + (Style == Genre.Contour ? 36 : 26) * ech), (int)(44 * ech));
            }
        }

        public static GraphicsPath Gelule(RectangleF r, float rayon)
        {
            float d = Math.Min(2 * rayon, Math.Min(r.Width, r.Height)); var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (Derriere != null) Derriere(g, this); else g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            Color encre = Style == Genre.Plein ? Encre : ForeColor; float c = Enabled ? chaleur : 0;
            var r = new RectangleF(Marge + ech, Marge + ech, Width - 2 * Marge - 2 * ech, Height - 2 * Marge - 2 * ech);
            if (Style == Genre.Plein)
            {
                // La lumière de l'enseigne : quelques contours de plus en plus larges et pâles.
                if (Enabled) for (int i = 6; i >= 1; i--)
                    using (var p = Gelule(RectangleF.Inflate(r, i * 2.1f * ech, i * 2.1f * ech), 99 * ech)) using (var b = new SolidBrush(Color.FromArgb((int)(7 + 9 * c), Teinte))) g.FillPath(b, p);
                Color haut = Enabled ? Decor.Mel(Teinte, Color.White, 0.16f + 0.14f * c) : Color.FromArgb(74, 90, 95), bas = Enabled ? Decor.Mel(Teinte, Color.White, 0.1f * c) : Color.FromArgb(62, 77, 82);
                if (appui) haut = bas;
                using (var p = Gelule(r, 99 * ech)) using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), haut, bas, 90f)) g.FillPath(b, p);
            }
            else if (Style == Genre.Contour)
            {
                r = RectangleF.Inflate(r, 0, -2 * ech);
                using (var p = Gelule(r, 99 * ech))
                {
                    // Un voile sombre garde le texte lisible sur le décor ; le survol l'éclaire d'une lumière chaude.
                    bool clair = ForeColor.GetBrightness() > 0.5f;
                    using (var b = new SolidBrush(Decor.Mel(clair ? Color.FromArgb(110, 8, 20, 26) : Color.FromArgb(70, 255, 255, 255), clair ? Color.FromArgb(235, 255, 217, 160) : Color.FromArgb(235, 11, 32, 40), c))) g.FillPath(b, p);
                    using (var s = new Pen(Decor.Mel(Color.FromArgb(Enabled ? 130 : 60, ForeColor), clair ? Color.FromArgb(255, 255, 217, 160) : ForeColor, c), 1.3f * ech)) g.DrawPath(s, p);
                    encre = Decor.Mel(ForeColor, clair ? Color.FromArgb(28, 20, 10) : Color.FromArgb(255, 243, 226), c);
                }
            }
            else if (Style == Genre.Touche)
            {
                using (var p = Gelule(RectangleF.Inflate(r, 0, -3 * ech), 9 * ech)) using (var b = new SolidBrush(Color.FromArgb((int)(8 + 22 * c), ForeColor))) g.FillPath(b, p);
                float l = (r.Width - 24 * ech) * (0.25f + 0.75f * c);   // le voyant
                using (var s = new Pen(Color.FromArgb((int)(70 + 185 * c), 255, 178, 102), 2 * ech) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(s, Width / 2f - l / 2, r.Bottom - 4 * ech, Width / 2f + l / 2, r.Bottom - 4 * ech);
            }
            else if (c > 0)
                using (var b = new SolidBrush(Color.FromArgb((int)((Style == Genre.Fermer ? 210 : 40) * c), Style == Genre.Fermer ? Color.FromArgb(214, 60, 74) : ForeColor))) g.FillEllipse(b, RectangleF.Inflate(r, -4 * ech, -4 * ech));
            if (!Enabled) encre = Color.FromArgb(120, encre);

            if (Style >= Genre.Reduire) Fenetrage(g, Style == Genre.Fermer && c > 0.5f ? Color.White : encre);
            else
                using (var b = new SolidBrush(encre))
                {
                    var t = g.MeasureString(Text, Police, 9999, StringFormat.GenericTypographic);
                    float x = (Width - t.Width - PlaceIcone) / 2, y = (Height - t.Height) / 2 - (Style == Genre.Touche ? 1.5f * ech : 0);
                    if (icone != Icone.Aucune) Dessiner(g, encre, x, y + (t.Height - 17 * ech) / 2);
                    g.DrawString(Text, Police, b, x + PlaceIcone, y, StringFormat.GenericTypographic);
                }
            if (Focused && ShowFocusCues)
                using (var p = Gelule(RectangleF.Inflate(r, Style == Genre.Plein ? 4 * ech : -1 * ech, Style == Genre.Plein ? 4 * ech : -1 * ech), 99 * ech)) using (var s = new Pen(Color.FromArgb(255, 217, 160), 2 * ech)) g.DrawPath(s, p);
        }

        void Fenetrage(Graphics g, Color encre)
        {
            float c = Width / 2f, d = 5.5f * ech;
            using (var s = new Pen(encre, 1.6f * ech) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                if (Style == Genre.Reduire) g.DrawLine(s, c - d, c, c + d, c);
                else if (Style == Genre.Fermer) { g.DrawLine(s, c - d, c - d, c + d, c + d); g.DrawLine(s, c + d, c - d, c - d, c + d); }
                else
                    foreach (int sx in new[] { -1, 1 }) foreach (int sy in new[] { -1, 1 })
                    {
                        // Quatre coins, tournés vers l'extérieur pour agrandir, vers l'intérieur pour réduire.
                        float loin = d * 1.05f, pres = d * 0.35f, a = PleinEcran ? pres : loin, b = PleinEcran ? loin : pres;
                        g.DrawLines(s, new[] { new PointF(c + sx * b, c + sy * a), new PointF(c + sx * a, c + sy * a), new PointF(c + sx * a, c + sy * b) });
                    }
        }

        /// <summary>Icônes au trait, dans un carré de 17.</summary>
        void Dessiner(Graphics g, Color encre, float x, float y)
        {
            var avant = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(ech, ech);
            using (var s = new Pen(encre, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var b = new SolidBrush(encre))
                switch (icone)
                {
                    case Icone.Sante: g.DrawLines(s, new[] { new PointF(0.5f, 9), new PointF(4, 9), new PointF(6.5f, 3), new PointF(10, 14.5f), new PointF(12.2f, 9), new PointF(16.5f, 9) }); break;
                    case Icone.Reglages:
                        g.DrawLine(s, 1, 5, 9, 5); g.DrawEllipse(s, 9.6f, 2.8f, 4.4f, 4.4f); g.DrawLine(s, 14.6f, 5, 16, 5);
                        g.DrawLine(s, 1, 12, 2.6f, 12); g.DrawEllipse(s, 3, 9.8f, 4.4f, 4.4f); g.DrawLine(s, 8, 12, 16, 12); break;
                    case Icone.Analyse: g.DrawArc(s, 2, 2, 13, 13, -30, 290); g.DrawLines(s, new[] { new PointF(14.6f, 1.2f), new PointF(14.2f, 5.4f), new PointF(10, 5) }); break;
                    case Icone.Aide:
                        g.DrawEllipse(s, 1, 1, 15, 15); g.DrawBezier(s, 6.1f, 6.6f, 6.4f, 3.6f, 11, 3.9f, 10.8f, 6.8f); g.DrawBezier(s, 10.8f, 6.8f, 10.6f, 8.4f, 8.5f, 8.2f, 8.5f, 10); g.FillEllipse(b, 7.5f, 11.6f, 2, 2); break;
                    case Icone.Note: g.DrawLines(s, new[] { new PointF(6, 13), new PointF(6, 3.4f), new PointF(14.4f, 1.8f), new PointF(14.4f, 11.4f) }); g.FillEllipse(b, 1.6f, 11, 5.2f, 4.2f); g.FillEllipse(b, 10, 9.4f, 5.2f, 4.2f); break;
                    case Icone.Retour: g.DrawLine(s, 2, 8.5f, 15, 8.5f); g.DrawLines(s, new[] { new PointF(7, 3.5f), new PointF(2, 8.5f), new PointF(7, 13.5f) }); break;
                }
            g.Restore(avant);
        }
    }
}
