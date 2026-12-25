using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace MesPilotes
{
    /// <summary>Polices embarquées dans l'exécutable (dossier « polices »). Segoe UI si elles ne se chargent pas.</summary>
    public static class Polices
    {
        static readonly PrivateFontCollection boite = new PrivateFontCollection();
        static readonly Dictionary<string, Font> cache = new Dictionary<string, Font>();

        static Polices()
        {
            foreach (var nom in new[] { "Barlow-Regular.ttf", "Barlow-Medium.ttf", "Barlow-SemiBold.ttf", "Yellowtail-Regular.ttf" })
                try
                {
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nom))
                    {
                        if (s == null) continue;
                        var b = new byte[s.Length];
                        for (int lu = 0; lu < b.Length;) lu += s.Read(b, lu, b.Length - lu);
                        IntPtr p = Marshal.AllocCoTaskMem(b.Length);   // jamais libéré : GDI+ s'en sert tant que l'application tourne
                        Marshal.Copy(b, 0, p, b.Length);
                        boite.AddMemoryFont(p, b.Length);
                    }
                }
                catch (Exception) { }
        }

        /// <summary>famille : "Barlow", "Barlow Medium", "Barlow SemiBold" ou "Yellowtail" ; taille en pixels réels.</summary>
        public static Font F(string famille, float taille)
        {
            string cle = famille + "|" + taille;
            Font f;
            if (cache.TryGetValue(cle, out f)) return f;
            foreach (var fam in boite.Families)
                if (fam.Name == famille) try { f = new Font(fam, taille, FontStyle.Regular, GraphicsUnit.Pixel); f.GetHeight(); break; } catch (ArgumentException) { f = null; }
            if (f == null) { f = new Font(famille, taille, FontStyle.Regular, GraphicsUnit.Pixel); if (f.Name != famille) f = null; }   // installée sur le PC ?
            if (f == null) f = new Font(famille == "Barlow SemiBold" ? "Segoe UI Semibold" : "Segoe UI", taille * 0.94f, FontStyle.Regular, GraphicsUnit.Pixel);
            return cache[cle] = f;
        }
    }

    /// <summary>La route : ciel, ville, lampadaires. jour va de 0 (nuit) à 1 (matin). Dessin en 1040 x 680, agrandi par ech.</summary>
    public class Decor : IDisposable
    {
        public const int L = 1040, H = 680;
        const float VX = 700, VY = 336;   // point de fuite
        public static readonly Color Bord = Color.FromArgb(8, 15, 19), Ivoire = Color.FromArgb(244, 239, 230), Rose = Color.FromArgb(255, 111, 174);

        readonly float ech;
        readonly Bitmap halo;
        Bitmap fond;
        int cleFond = -1;

        public Decor(float ech)
        {
            this.ech = ech;
            halo = new Bitmap(256, 256, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(halo))
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(0, 0, 256, 256);
                using (var b = new PathGradientBrush(p))
                {
                    b.InterpolationColors = new ColorBlend
                    {
                        Positions = new[] { 0f, 0.75f, 1f },   // du bord vers le centre
                        Colors = new[] { Color.FromArgb(0, 255, 157, 77), Color.FromArgb(89, 255, 157, 77), Color.FromArgb(216, 255, 201, 138) }
                    };
                    g.FillPath(b, p);
                }
            }
        }

        public void Dispose() { halo.Dispose(); if (fond != null) fond.Dispose(); }

        public static Color Mel(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
        static Color C(int rvb) { return Color.FromArgb(255, Color.FromArgb(rvb)); }
        static Color N(int nuit, int matin, float jour) { return Mel(C(nuit), C(matin), jour); }

        static GraphicsPath Planche()
        {
            var p = new GraphicsPath();
            p.AddBezier(0, 486, 346.7f, 462, 693.3f, 462, 1040, 486);
            p.AddLine(1040, H, 0, H); p.CloseFigure();
            return p;
        }

        /// <summary>Tout ce qui ne bouge pas. Redessiné seulement quand la lumière change.</summary>
        Bitmap Fond(float jour)
        {
            int cle = (int)Math.Round(jour * 80);
            if (cle == cleFond) return fond;
            cleFond = cle; jour = cle / 80f;
            if (fond == null) fond = new Bitmap((int)Math.Ceiling(L * ech), (int)Math.Ceiling(H * ech), PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(fond))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(ech, ech);
                Color colline = N(0x07202A, 0x3D7078, jour), sol = N(0x0A1A21, 0x5D7672, jour), route = N(0x10242B, 0x6F7F7D, jour), reflet = N(0xC98A50, 0xFFF0D8, jour);
                g.Clear(sol);
                using (var b = new LinearGradientBrush(new RectangleF(0, -1, L, VY + 6), Color.Black, Color.White, 90f))
                {
                    b.InterpolationColors = new ColorBlend
                    {
                        Positions = new[] { 0f, 0.5f, 0.84f, 1f },
                        Colors = new[] { N(0x06151F, 0x6FB0B8, jour), N(0x0D3440, 0xA9CBC0, jour), N(0x4A5A50, 0xF3D2A4, jour), N(0xD08748, 0xFFB27A, jour) }
                    };
                    g.FillRectangle(b, 0, 0, L, VY + 4);
                }
                if (jour > 0.35f)
                {
                    float monte = (jour - 0.35f) / 0.65f;
                    using (var b = new SolidBrush(Color.FromArgb((int)(255 * Math.Min(1, monte * 2)), 255, 243, 214))) g.FillEllipse(b, VX - 46, VY - 52 + 50 * (1 - monte), 92, 92);
                }
                using (var p = new GraphicsPath())
                using (var b = new SolidBrush(Color.FromArgb(191, colline)))
                {
                    p.AddBeziers(new[] { P(0, 296), P(90, 268), P(170, 284), P(260, 300), P(350, 316), P(420, 318), P(520, 322), P(620, 326), P(640, 330), P(700, 334), P(760, 338), P(840, 312), P(900, 298), P(960, 284), P(1000, 280), P(1040, 286) });
                    p.AddLine(1040, 345, 0, 345); p.CloseFigure();
                    g.FillPath(b, p);
                }
                // La ville
                var alea = new Random(7);
                float feux = Math.Max(0, 1 - jour * 1.2f);
                int[] tours = { 452, 13, 34, 468, 18, 58, 489, 12, 44, 504, 22, 76, 529, 14, 50, 546, 18, 38, 567, 12, 26 };
                using (var b = new SolidBrush(colline)) for (int i = 0; i < tours.Length; i += 3) g.FillRectangle(b, tours[i], VY - tours[i + 2], tours[i + 1], tours[i + 2] + 4);
                using (var b = new SolidBrush(sol)) g.FillRectangle(b, 0, VY, L, H - VY);
                using (var b = new SolidBrush(Color.FromArgb((int)(204 * feux), 255, 217, 160)))
                    for (int i = 0; i < tours.Length; i += 3)
                        for (float y = VY - tours[i + 2] + 5; y < VY - 6; y += 6)
                            for (float x = tours[i] + 3; x < tours[i] + tours[i + 1] - 2; x += 4)
                                if (alea.NextDouble() < 0.42) g.FillRectangle(b, x, y, 1.6f, 2.2f);
                int[] teintes = { 0xFFB566, 0xFFD9A0, 0xFFE9C9, 0x8FD0D0 };
                for (int i = 0; i < 150; i++)
                {
                    double n = Math.Abs(Math.Sqrt(-2 * Math.Log(1 - alea.NextDouble())) * Math.Cos(6.283 * alea.NextDouble()));
                    float y = (float)(VY - 10 + n * 17), x = (float)(alea.NextDouble() * (VX - 70 - Math.Max(0, y - VY) * 3.2)), r = 0.8f + (float)alea.NextDouble();
                    using (var b = new SolidBrush(Color.FromArgb((int)(feux * (115 + alea.Next(127))), C(teintes[alea.Next(4)])))) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
                }
                using (var b = new SolidBrush(route)) g.FillPolygon(b, new[] { P(VX - 3, VY), P(VX - 470, 490), P(VX + 300, 490), P(VX + 3, VY) });
                using (var b = new LinearGradientBrush(new RectangleF(0, VY - 1, L, 160), Color.FromArgb(70, reflet), Color.FromArgb(0, reflet), 90f))
                    g.FillPolygon(b, new[] { P(VX - 3, VY), P(VX - 200, 490), P(VX + 90, 490), P(VX + 3, VY) });
            }
            return fond;
        }

        static PointF P(float x, float y) { return new PointF(x, y); }

        /// <summary>Dessine la scène. route est la distance parcourue ; decalage remonte l'image (écran « Choisir »).</summary>
        public void Dessiner(Graphics g, float jour, double route, float decalage)
        {
            var depart = g.Save();
            g.TranslateTransform(0, -decalage * ech);
            g.DrawImageUnscaled(Fond(jour), 0, 0);
            g.ScaleTransform(ech, ech);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var planche = Planche())
            {
                var avant = g.Save();
                g.SetClip(planche, CombineMode.Exclude);
                // Ligne centrale : même vitesse que les lampadaires, vue en perspective (taille = 1 / distance).
                double f = route / 0.8 - Math.Floor(route / 0.8);
                using (var b = new SolidBrush(Color.FromArgb(204, 242, 227, 200)))
                    for (int i = 0; i < 26; i++)
                    {
                        double z = 0.55 + (i + 1 - f) * 0.8 - 0.8;
                        if (z < 0.3) z = 0.3;
                        float s1 = (float)(1 / z), s2 = (float)(1 / (z + 0.36));
                        g.FillPolygon(b, new[] { P(VX - 89 * s1, VY + 124 * s1), P(VX - 74 * s1, VY + 124 * s1), P(VX - 74 * s2, VY + 124 * s2), P(VX - 89 * s2, VY + 124 * s2) });
                    }
                int feu = (int)(255 * Math.Max(0, 1 - jour * 1.6f));
                if (feu > 0)
                    foreach (float x in new[] { VX + 7, VX + 21 })
                        using (var b1 = new SolidBrush(Color.FromArgb(feu / 4, 255, 59, 48))) using (var b2 = new SolidBrush(Color.FromArgb(feu, 255, 90, 74)))
                        { g.FillEllipse(b1, x - 7, VY + 6, 14, 14); g.FillEllipse(b2, x - 2.2f, VY + 10.8f, 4.4f, 4.4f); }

                double q = route - Math.Floor(route);
                using (var lampe = new SolidBrush(N(0xFFE7C4, 0x28464C, jour * 1.4f)))
                using (var att = new ImageAttributes())
                {
                    att.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Max(0, 1 - jour * 1.4f) });
                    for (int i = 8; i >= (decalage > 0 ? 1 : 0); i--)
                    {
                        double z = 0.4 + (i + 1 - q);
                        float s = (float)(1 / z);
                        Func<float, float, PointF> k = (x, y) => new PointF(VX + x * s, VY + y * s);
                        using (var mat = new GraphicsPath())
                        using (var stylo = new Pen(N(0x040D12, 0x28464C, jour), Math.Max(0.8f, 7 * s)) { LineJoin = LineJoin.Round })
                        {
                            mat.AddLine(k(306, 150), k(306, -240));
                            mat.AddBezier(k(306, -240), k(306, -256), k(298, -264), k(282, -264));
                            mat.AddLine(k(282, -264), k(240, -264));
                            g.DrawPath(stylo, mat);
                        }
                        PointF a = k(118, -382), c = k(218, -268);
                        if (jour < 0.7f) g.DrawImage(halo, Rectangle.Round(new RectangleF(a.X, a.Y, 240 * s, 240 * s)), 0, 0, 256, 256, GraphicsUnit.Pixel, att);
                        g.FillEllipse(lampe, c.X, c.Y, 40 * s, 12 * s);
                    }
                }
                g.Restore(avant);
                using (var b = new SolidBrush(Bord)) g.FillPath(b, planche);
                using (var stylo = new Pen(Color.FromArgb(140, 208, 135, 72), 1.5f)) g.DrawBezier(stylo, 0, 486, 346.7f, 462, 693.3f, 462, 1040, 486);
            }
            g.Restore(depart);
        }
    }
}
