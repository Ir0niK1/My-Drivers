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

    /// <summary>
    /// La route : ciel, ville, lampadaires. jour va de 0 (nuit) à 1 (matin). Dessin prévu pour 1040 x 680 ; en plein écran,
    /// largeur et hauteur donnent la place en plus, sans rien étirer. Le fond fixe est gardé en image : seuls la route et les lampadaires sont redessinés.
    /// </summary>
    public class Decor : IDisposable
    {
        public const int L = 1040, H = 680;
        const float VY = 336, Bas = 490;   // horizon, bas de la route
        public static readonly Color Bord = Color.FromArgb(8, 15, 19), Ivoire = Color.FromArgb(244, 239, 230), Rose = Color.FromArgb(255, 111, 174);

        readonly float ech, large, haut, dy, VX;
        readonly Bitmap halo;
        readonly GraphicsPath planche = new GraphicsPath();
        Toile fond;
        int cleFond = -1;

        public Decor(float ech, int pixelsLarge, int pixelsHaut)
        {
            this.ech = ech; large = pixelsLarge / ech; haut = pixelsHaut / ech; dy = Math.Max(0, (haut - H) / 2); VX = 700 * large / L;
            halo = Halo(512);   // grand et flou : l'agrandir au plus simple ne se voit pas et coûte bien moins
            planche.AddBezier(0, 486, large / 3, 462, large * 2 / 3, 462, large, 486);
            planche.AddLine(large, haut, 0, haut); planche.CloseFigure();
        }

        public void Dispose() { halo.Dispose(); planche.Dispose(); if (fond != null) fond.Dispose(); }

        /// <summary>Partie qui bouge, en pixels : le reste de la fenêtre n'a pas à être redessiné.</summary>
        public Rectangle Scene
        {
            get { int x = (int)((VX - 125) * ech); return new Rectangle(x, 0, (int)Math.Ceiling(large * ech) - x, (int)((Bas + dy) * ech)); }
        }

        /// <summary>Lumière qui s'éteint en douceur, avec un grain invisible qui évite les cercles dans le dégradé.</summary>
        static Bitmap Halo(int n)
        {
            var alea = new Random(3);
            return Remplir(n, n, (x, y, px) =>
            {
                double dx = (x + 0.5) * 2 / n - 1, dy = (y + 0.5) * 2 / n - 1, r = Math.Sqrt(dx * dx + dy * dy);
                double bord = r >= 1 ? 0 : (1 - r) * (1 - r), a = bord * (0.34 + 0.5 * Math.Exp(-r * r * 26)), grain = alea.NextDouble();
                px[3] = (int)(a * 255 + grain * (r < 1 ? 1 : 0));
                px[0] = Math.Min(px[3], (int)(a * 255 + grain)); px[1] = Math.Min(px[3], (int)(a * (165 + 40 * Math.Exp(-r * r * 26)) + grain)); px[2] = Math.Min(px[3], (int)(a * (84 + 60 * Math.Exp(-r * r * 26)) + grain));
            });
        }

        /// <summary>Remplit une image point par point : pixel reçoit x, y et doit écrire rouge, vert, bleu, opacité (déjà multipliés par l'opacité).</summary>
        static Bitmap Remplir(int l, int h, Action<int, int, int[]> pixel)
        {
            var b = new Bitmap(l, h, PixelFormat.Format32bppPArgb);
            var d = b.LockBits(new Rectangle(0, 0, l, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            var ligne = new int[l]; var c = new int[4];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < l; x++) { pixel(x, y, c); ligne[x] = c[3] << 24 | c[0] << 16 | c[1] << 8 | c[2]; }
                Marshal.Copy(ligne, 0, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), l);
            }
            b.UnlockBits(d);
            return b;
        }

        public static Color Mel(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
        static Color C(int rvb) { return Color.FromArgb(255, Color.FromArgb(rvb)); }
        static Color N(int nuit, int matin, float jour) { return Mel(C(nuit), C(matin), jour); }

        static readonly int[] Trame = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        /// <summary>Le ciel, ligne par ligne, avec une trame très fine : un dégradé sombre fait des bandes sinon.</summary>
        void Ciel(Bitmap b, float jour)
        {
            float[] place = { 0, 0.5f, 0.84f, 1 };
            var teintes = new[] { N(0x06151F, 0x6FB0B8, jour), N(0x0D3440, 0xA9CBC0, jour), N(0x4A5A50, 0xF3D2A4, jour), N(0xD08748, 0xFFB27A, jour) };
            int fin = Math.Min(b.Height, (int)((VY + dy + 2) * ech)), l = b.Width;
            var d = b.LockBits(new Rectangle(0, 0, l, fin), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            var ligne = new int[l]; var motif = new int[4];
            for (int y = 0; y < fin; y++)
            {
                float t = Math.Min(1, (y + 0.5f) / fin); int i = t < place[1] ? 0 : t < place[2] ? 1 : 2;
                float k = (t - place[i]) / (place[i + 1] - place[i]); Color u = teintes[i], v = teintes[i + 1];
                float r = u.R + (v.R - u.R) * k, g = u.G + (v.G - u.G) * k, bl = u.B + (v.B - u.B) * k;
                for (int x = 0; x < 4; x++)
                {
                    float s = (Trame[(y & 3) * 4 + x] + 0.5f) / 16;
                    motif[x] = unchecked((int)0xFF000000) | Math.Min(255, (int)(r + s)) << 16 | Math.Min(255, (int)(g + s)) << 8 | Math.Min(255, (int)(bl + s));
                }
                for (int x = 0; x < l; x++) ligne[x] = motif[x & 3];
                Marshal.Copy(ligne, 0, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), l);
            }
            b.UnlockBits(d);
        }

        /// <summary>Tout ce qui ne bouge pas. Redessiné seulement quand la lumière change.</summary>
        Toile Fond(float jour)
        {
            int cle = (int)Math.Round(jour * 60);
            if (cle == cleFond) return fond;
            cleFond = cle; jour = cle / 60f;
            if (fond == null) fond = new Toile((int)Math.Round(large * ech), (int)Math.Round(haut * ech));
            Ciel(fond.Image, jour);
            using (var g = Graphics.FromImage(fond.Image))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(ech, ech); g.TranslateTransform(0, dy);
                Color loin = N(0x1B3B42, 0xA9C9BC, jour), colline = N(0x0A242E, 0x7FACA8, jour), sol = N(0x0A1A21, 0x88A399, jour), bitume = N(0x0F2129, 0x6F807D, jour), reflet = N(0xC98A50, 0xFFF0D8, jour);
                if (jour > 0.35f)
                {
                    float monte = (jour - 0.35f) / 0.65f;
                    using (var b = new SolidBrush(Color.FromArgb((int)(255 * Math.Min(1, monte * 2)), 255, 243, 214))) g.FillEllipse(b, VX - 46, VY - 52 + 50 * (1 - monte), 92, 92);
                }
                // Deux rangées de collines, la plus lointaine presque fondue dans le ciel.
                float k = large / L;
                Collines(g, loin, new[] { P(0, 318), P(180 * k, 288), P(330 * k, 318), P(520 * k, 316), P(690 * k, 314), P(850 * k, 268), P(large, 300) });
                Collines(g, colline, new[] { P(0, 316), P(120 * k, 302), P(260 * k, 318), P(430 * k, 322), P(640 * k, 334), P(860 * k, 312), P(large, 290) });
                Ville(g, colline, jour);
                using (var b = new SolidBrush(sol)) g.FillRectangle(b, -1, VY, large + 2, haut);
                Lueurs(g, jour);
                using (var b = new SolidBrush(bitume)) g.FillPolygon(b, new[] { P(VX - 3, VY), P(VX - 470, Bas), P(VX + 300, Bas), P(VX + 3, VY) });
                using (var b = new LinearGradientBrush(new RectangleF(0, VY - 1, large, Bas - VY + 2), Color.FromArgb(76, reflet), Color.FromArgb(0, reflet), 90f))
                    g.FillPolygon(b, new[] { P(VX - 3, VY), P(VX - 470, Bas), P(VX + 300, Bas), P(VX + 3, VY) });
                using (var b = new SolidBrush(Color.FromArgb(90, 242, 227, 200)))   // les deux bords de la chaussée
                {
                    g.FillPolygon(b, new[] { P(VX - 3, VY), P(VX - 456, Bas), P(VX - 448, Bas), P(VX - 2.6f, VY) });
                    g.FillPolygon(b, new[] { P(VX + 3, VY), P(VX + 288, Bas), P(VX + 280, Bas), P(VX + 2.6f, VY) });
                }
                Planche(g);
            }
            return fond;
        }

        void Planche(Graphics g)
        {
            using (var b = new SolidBrush(Bord)) g.FillPath(b, planche);
            using (var stylo = new Pen(Color.FromArgb(255, 87, 63, 41), 1.5f)) g.DrawBezier(stylo, 0, 486, large / 3, 462, large * 2 / 3, 462, large, 486);
        }

        void Collines(Graphics g, Color c, PointF[] crete)
        {
            using (var p = new GraphicsPath())
            using (var b = new SolidBrush(c)) { p.AddCurve(crete, 0.5f); p.AddLine(large, VY + 4, 0, VY + 4); p.CloseFigure(); g.FillPath(b, p); }
        }

        void Ville(Graphics g, Color c, float jour)
        {
            var alea = new Random(7); float gauche = VX - 700, feux = Math.Max(0, 1 - jour * 1.2f);
            int[] tours = { 452, 13, 34, 468, 18, 58, 489, 12, 44, 504, 22, 76, 529, 14, 50, 546, 18, 38, 567, 12, 26 };
            using (var b = new SolidBrush(c)) for (int i = 0; i < tours.Length; i += 3) g.FillRectangle(b, gauche + tours[i], VY - tours[i + 2], tours[i + 1], tours[i + 2] + 2);
            using (var b = new SolidBrush(Color.FromArgb((int)(190 * feux), 255, 217, 160)))
                for (int i = 0; i < tours.Length; i += 3)
                    for (float y = VY - tours[i + 2] + 5; y < VY - 6; y += 6)
                        for (float x = tours[i] + 3; x < tours[i] + tours[i + 1] - 2; x += 4)
                            if (alea.NextDouble() < 0.38) g.FillRectangle(b, gauche + x, y, 1.6f, 2.2f);
        }

        /// <summary>Les lumières de la plaine : serrées contre l'horizon, jamais derrière le texte.</summary>
        void Lueurs(Graphics g, float jour)
        {
            var alea = new Random(11); float feux = Math.Max(0, 1 - jour * 1.2f);
            int[] teintes = { 0xFFB566, 0xFFD9A0, 0xFFE9C9, 0x8FD0D0 };
            for (int i = 0; i < 46; i++)
            {
                double n = alea.NextDouble(); float x = VX - 270 + (float)alea.NextDouble() * 225, y = VY + 2 + (float)(n * n * 13), r = 0.6f + (float)n * 0.7f;
                if (x > VX - 40 - (y - VY) * 3.2f) continue;
                using (var b = new SolidBrush(Color.FromArgb((int)(feux * (90 + alea.Next(130))), C(teintes[alea.Next(4)])))) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
            }
        }

        static PointF P(float x, float y) { return new PointF(x, y); }

        /// <summary>Dessine la scène. route est la distance parcourue ; decalage remonte l'image (écran « Choisir »).</summary>
        public void Dessiner(Graphics g, Toile cible, float jour, double route, float decalage)
        {
            var depart = g.Save();
            float monte = decalage > 0 ? decalage + dy : 0;
            var f0 = Fond(jour);
            cible.Copier(g, f0, (int)Math.Round(monte * ech));
            g.TranslateTransform(0, -(int)Math.Round(monte * ech));
            g.ScaleTransform(ech, ech); g.TranslateTransform(0, dy);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.HighSpeed;
            // Ligne centrale : même vitesse que les lampadaires, vue en perspective (taille = 1 / distance).
            double f = route / 0.8 - Math.Floor(route / 0.8);
            using (var b = new SolidBrush(Color.FromArgb(204, 242, 227, 200)))
                for (int i = 0; i < 26; i++)
                {
                    double z = Math.Max(0.3, 0.55 + (i - f) * 0.8);
                    float s1 = (float)(1 / z), s2 = (float)(1 / (z + 0.36));
                    if (VY + 124 * s2 > Bas) continue;
                    g.FillPolygon(b, new[] { P(VX - 89 * s1, VY + 124 * s1), P(VX - 74 * s1, VY + 124 * s1), P(VX - 74 * s2, VY + 124 * s2), P(VX - 89 * s2, VY + 124 * s2) });
                }
            int feu = (int)(255 * Math.Max(0, 1 - jour * 1.6f));
            if (feu > 0)
                using (var b1 = new SolidBrush(Color.FromArgb(feu / 4, 255, 59, 48))) using (var b2 = new SolidBrush(Color.FromArgb(feu, 255, 90, 74)))
                    foreach (float x in new[] { VX + 7, VX + 21 }) { g.FillEllipse(b1, x - 7, VY + 6, 14, 14); g.FillEllipse(b2, x - 2.2f, VY + 10.8f, 4.4f, 4.4f); }

            double q = route - Math.Floor(route); float eclat = Math.Max(0, 1 - jour * 1.4f);
            using (var lampe = new SolidBrush(N(0xFFE7C4, 0x28464C, jour * 1.4f)))
            using (var att = new ImageAttributes())
            {
                if (eclat < 1) att.SetColorMatrix(new ColorMatrix { Matrix33 = eclat });
                for (int i = 8; i >= (decalage > 0 ? 1 : 0); i--)
                {
                    float s = (float)(1 / (0.4 + (i + 1 - q)));
                    if (VX + 218 * s > large + 10) continue;   // sorti de l'image
                    Func<float, float, PointF> k = (x, y) => new PointF(VX + x * s, VY + y * s);
                    using (var mat = new GraphicsPath())
                    using (var stylo = new Pen(N(0x040D12, 0x28464C, jour), Math.Max(0.8f, 7 * s)) { LineJoin = LineJoin.Round })
                    {
                        mat.AddLine(k(306, 150), k(306, -240));
                        mat.AddBezier(k(306, -240), k(306, -256), k(298, -264), k(282, -264));
                        mat.AddLine(k(282, -264), k(240, -264));
                        g.DrawPath(stylo, mat);
                    }
                    PointF a = k(98, -402), c = k(218, -268);
                    var zone = Rectangle.Round(new RectangleF(a.X, a.Y, 280 * s, 280 * s));
                    if (eclat >= 1) g.DrawImage(halo, zone); else if (eclat > 0.01f) g.DrawImage(halo, zone, 0, 0, halo.Width, halo.Height, GraphicsUnit.Pixel, att);
                    g.FillEllipse(lampe, c.X, c.Y, 40 * s, 12 * s);
                }
            }
            Planche(g);   // les pieds des lampadaires passent derrière le tableau de bord
            g.Restore(depart);
        }
    }

    /// <summary>Image de la fenêtre, copiée à l'écran par Windows d'un bloc : bien plus rapide que de la redessiner.</summary>
    public class Toile : IDisposable
    {
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Entete e, int usage, out IntPtr bits, IntPtr section, int decalage);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr objet);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr objet);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr vers, int x, int y, int l, int h, IntPtr de, int x2, int y2, int mode);
        [StructLayout(LayoutKind.Sequential)]
        struct Entete { public int Taille, Largeur, Hauteur; public short Plans, Bits; public int Compression, Octets, PpmX, PpmY, Utiles, Importantes; }

        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] static extern void Deplacer(IntPtr vers, IntPtr de, IntPtr octets);

        public readonly Bitmap Image;
        IntPtr dc, section, avant, pixels;

        public Toile(int l, int h)
        {
            if (Path.DirectorySeparatorChar == '\\')
            {
                var e = new Entete { Taille = 40, Largeur = l, Hauteur = -h, Plans = 1, Bits = 32 }; IntPtr bits;
                dc = CreateCompatibleDC(IntPtr.Zero);
                section = CreateDIBSection(dc, ref e, 0, out bits, IntPtr.Zero, 0);
                if (section != IntPtr.Zero) { avant = SelectObject(dc, section); Image = new Bitmap(l, h, l * 4, PixelFormat.Format32bppPArgb, bits); pixels = bits; return; }
                DeleteDC(dc); dc = IntPtr.Zero;
            }
            Image = new Bitmap(l, h, PixelFormat.Format32bppPArgb);
        }

        /// <summary>Recopie une autre image de même taille, remontée de quelques lignes, dans la partie que g redessine. Elle est opaque : aucun mélange à calculer.</summary>
        public void Copier(Graphics g, Toile source, int remonte)
        {
            if (pixels == IntPtr.Zero || source.pixels == IntPtr.Zero)
            {
                g.CompositingMode = CompositingMode.SourceCopy; g.DrawImageUnscaled(source.Image, 0, -remonte); g.CompositingMode = CompositingMode.SourceOver;
                return;
            }
            g.Flush(FlushIntention.Sync); GdiFlush();
            var r = Rectangle.Intersect(Rectangle.Ceiling(g.VisibleClipBounds), new Rectangle(0, 0, Image.Width, Math.Min(Image.Height, source.Image.Height - remonte)));
            long ligne = Image.Width * 4L;
            for (int y = r.Top; y < r.Bottom; y++) Deplacer(new IntPtr(pixels.ToInt64() + y * ligne + r.Left * 4L), new IntPtr(source.pixels.ToInt64() + (y + remonte) * ligne + r.Left * 4L), new IntPtr(r.Width * 4L));
        }

        public void Montrer(Graphics g, Rectangle r)
        {
            if (dc == IntPtr.Zero) { g.DrawImage(Image, r, r, GraphicsUnit.Pixel); return; }
            GdiFlush();
            IntPtr vers = g.GetHdc();
            try { BitBlt(vers, r.X, r.Y, r.Width, r.Height, dc, r.X, r.Y, 0x00CC0020); } finally { g.ReleaseHdc(vers); }
        }

        public void Dispose()
        {
            Image.Dispose();
            if (dc == IntPtr.Zero) return;
            SelectObject(dc, avant); DeleteObject(section); DeleteDC(dc); dc = IntPtr.Zero;
        }
    }
}
