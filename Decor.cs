using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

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
            if (f == null) { f = new Font(famille, taille, FontStyle.Regular, GraphicsUnit.Pixel); if (!famille.StartsWith(f.Name)) f = null; }   // installée sur le PC ?
            if (f == null) f = new Font(famille == "Barlow SemiBold" ? "Segoe UI Semibold" : "Segoe UI", taille * 0.94f, FontStyle.Regular, GraphicsUnit.Pixel);
            return cache[cle] = f;
        }
    }

    /// <summary>Une couche transparente (textes, page qui monte), posée ligne par ligne sur la scène.</summary>
    public class Calque
    {
        public readonly int L, H;
        public readonly int[] Points;
        readonly int[] debut, fin;   // la partie remplie de chaque ligne

        public Calque(Bitmap b)
        {
            L = b.Width; H = b.Height; Points = new int[L * H]; debut = new int[H]; fin = new int[H];
            var d = b.LockBits(new Rectangle(0, 0, L, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            for (int y = 0; y < H; y++)
            {
                Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), Points, y * L, L);
                int x0 = 0, x1 = L;
                while (x0 < L && Points[y * L + x0] == 0) x0++;
                while (x1 > x0 && Points[y * L + x1 - 1] == 0) x1--;
                debut[y] = x0; fin[y] = x1;
            }
            b.UnlockBits(d);
        }

        /// <summary>Une ombre floue derrière les textes, pour qu'ils restent lisibles devant les enseignes. Jusqu'à la ligne bas.</summary>
        public void Ombrer(int bas, int rayon)
        {
            bas = Math.Min(bas, H); int l = Math.Min(L, L / 2 + 4 * rayon), n = 2 * rayon + 1;
            var a = new int[l * bas]; var b = new int[l * bas];
            for (int y = 0; y < bas; y++) for (int x = 0; x < l; x++) a[y * l + x] = (int)((uint)Points[y * L + x] >> 24);
            for (int passe = 0; passe < 2; passe++)
            {
                for (int y = 0; y < bas; y++) { int s = 0; for (int x = -rayon; x < l; x++) { if (x + rayon < l) s += a[y * l + x + rayon]; if (x > rayon) s -= a[y * l + x - rayon - 1]; if (x >= 0) b[y * l + x] = s / n; } }
                for (int x = 0; x < l; x++) { int s = 0; for (int y = -rayon; y < bas; y++) { if (y + rayon < bas) s += b[(y + rayon) * l + x]; if (y > rayon) s -= b[(y - rayon - 1) * l + x]; if (y >= 0) a[y * l + x] = s / n; } }
            }
            for (int y = 0; y < bas; y++)
            {
                for (int x = 0; x < l; x++)
                {
                    int o = Math.Min(130, a[y * l + x] * 2), i = y * L + x, c = Points[i], t = (int)((uint)c >> 24);
                    if (o > 1) Points[i] = (t + o * (255 - t) / 255) << 24 | (c & 0xFFFFFF);
                }
                debut[y] = 0; fin[y] = Math.Max(fin[y], l);
            }
        }

        /// <summary>Pose la ligne y de ce calque sur une ligne de la fenêtre. force va de 0 à 256.</summary>
        public void Poser(int y, int[] ligne, int force)
        {
            if (y < 0 || y >= H || force <= 0) return;
            for (int x = debut[y], i = y * L + x, n = Math.Min(fin[y], ligne.Length); x < n; x++, i++)
            {
                int c = Points[i], a = (int)((uint)c >> 24);
                if (a == 0) continue;
                if (force < 256) { c = (int)(((uint)(c & 0xFF00FF) * (uint)force >> 8) & 0xFF00FF) | (int)(((uint)(c & 0xFF00) * (uint)force >> 8) & 0xFF00); a = a * force >> 8; }
                int f = ligne[x], k = 256 - a - (a >> 7);
                ligne[x] = unchecked((int)0xFF000000) | ((c & 0xFF00FF) + (((f & 0xFF00FF) * k >> 8) & 0xFF00FF)) | ((c & 0xFF00) + (((f & 0xFF00) * k >> 8) & 0xFF00));
            }
        }
    }

    /// <summary>Ce qu'il faut savoir pour dessiner une image de la fenêtre.</summary>
    public class Moment
    {
        public double Route;                       // mètres parcourus
        public float Noir;                         // de 0 à 1 : fondu au noir de la route
        public float Vitesse, Jour, Progres = -1;  // de 0 à 1 ; Progres -1 : pas de barre
        public float Monte;                        // 0 : accueil, 1 : le tableau de bord est remonté et porte une page
        public Calque Logo, Accueil, Page;
        public float ForceAccueil = 1, ForcePage = 1;
        public bool Attendre;                      // attend l'image exacte de la route au lieu de garder la précédente
    }

    /// <summary>Le temps qu'il fait raconte l'état du PC : plus il y a à réparer, plus il pleut. Quand tout va bien, la pluie cesse et le jour se lève.</summary>
    public static class Meteo
    {
        public const float Inconnu = 0.75f, Accalmie = 0.4f;

        /// <summary>Force de la pluie : 0 si tout va bien, de 0,5 (bruine) à 1,1 (averse) sinon. pilotes : à mettre à jour ; pannes : périphériques qui ne marchent pas.</summary>
        public static float Force(int pilotes, int pannes, IEnumerable<Constat> sante)
        {
            float poids = pilotes + 3 * pannes;
            foreach (var c in sante) poids += c.Niveau == Niveau.Grave ? 3 : c.Niveau == Niveau.Attention ? 1.5f : 0;
            return poids <= 0 ? 0 : 0.5f + 0.6f * Math.Min(1, poids / 21);
        }
    }

    /// <summary>
    /// Ce qu'on voit du siège : la route derrière le pare-brise mouillé, et le tableau de bord avec sa courbe.
    /// Les mesures suivent la suite de Fibonacci (8, 13, 21, 34, 55, 89) et le tableau de bord est au nombre d'or (0,618) de la hauteur.
    /// </summary>
    public class Decor : IDisposable
    {
        public const int L = 1040, H = 680;
        public const float Or = 0.618f, Galbe = 21, Haut = 89;   // Galbe : la courbe est plus basse sur les côtés ; Haut : place du pare-brise quand une page est ouverte
        public static readonly Color Bord = Color.FromArgb(8, 15, 19), Ivoire = Color.FromArgb(244, 239, 230), Rose = Color.FromArgb(255, 111, 174);
        const int Noir = unchecked((int)0xFF080F13);

        readonly float ech; readonly int large, haut, pas, vl, vh, pl, ph;   // pas : 2 sur les très grands écrans, où la scène est calculée à demi-taille
        readonly Film film = new Film();
        readonly Pluie pluie;
        readonly int[] vue, petite, ombre, ombreX, ombreY, colonne, poids, grain, reflet;
        readonly float[] courbe;
        readonly float zoom, coupe;

        public Decor(float ech, int pixelsLarge, int pixelsHaut)
        {
            this.ech = ech; large = pixelsLarge; haut = pixelsHaut; pas = large > 2200 ? 2 : 1;
            float bas = Sol(0) + Galbe * ech + 2;
            vl = (large + pas - 1) / pas; vh = (int)Math.Ceiling(bas / pas) + 1; pl = (vl + 3) / 4; ph = (vh + 3) / 4;
            vue = new int[vl * vh]; petite = new int[pl * ph]; courbe = new float[large];
            zoom = Math.Max(vl / (float)Film.L, vh / (float)Film.H);
            coupe = (Film.H * zoom - vh) * Or;             // ce qui dépasse est coupé surtout en haut
            // Une ombre à gauche sous les textes, une autre en haut sous les commandes. Jamais au-dessus de 228 : il reste de la place pour les reflets.
            ombre = new int[vl]; ombreX = new int[vl]; ombreY = new int[vh]; colonne = new int[vl]; poids = new int[vl];
            float gauche = (Film.L * zoom - vl) / 2;
            for (int x = 0; x < vl; x++)
            {
                float t = x / (float)vl;
                ombreX[x] = (int)(228 * (0.30f + 0.70f * Doux(t / Or)) * (1 - 0.30f * Doux((t - 0.8f) / 0.2f)));
                float s = Math.Min(Film.L - 1.01f, (x + 0.5f + gauche) / zoom); colonne[x] = (int)s; poids[x] = (int)((s - (int)s) * 256);
            }
            for (int y = 0; y < vh; y++) { float t = y * pas / ech; ombreY[y] = (int)(256 * (0.62f + 0.38f * Doux(t / 144))); }
            var alea = new Random(3); grain = new int[4096]; for (int i = 0; i < grain.Length; i++) grain[i] = alea.Next(2) * 0x010000 | alea.Next(2) * 0x0100 | alea.Next(2);
            reflet = new int[vl + vh + 2];
            pluie = new Pluie(vl, vh, ech / pas);
        }

        public void Dispose() { film.Dispose(); }

        /// <summary>Hauteur du tableau de bord au milieu de la fenêtre, en pixels.</summary>
        public float Sol(float monte) { return haut * Or + (Haut * ech - haut * Or) * monte; }

        /// <summary>Partie qui bouge, en pixels : le reste de la fenêtre n'a pas à être redessiné.</summary>
        public Rectangle Scene(float monte) { return new Rectangle(0, 0, large, Math.Min(haut, (int)(Sol(monte) + (Galbe + 21) * ech))); }

        public static float Doux(float t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

        public static Color Mel(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        /// <summary>Fait vivre la pluie. Elle s'arrête quand le jour se lève.</summary>
        public void Avancer(float dt, float vitesse, float jour, double route, float meteo) { pluie.Avancer(dt, vitesse, meteo * (1 - Doux(jour * 1.6f)) * Averse(route)); }

        /// <summary>Part de la pluie qui arrive jusqu'à nous : rien dans le tunnel, tout sur le pont, un peu moins entre les immeubles.</summary>
        public static float Averse(double route)
        {
            double r = route - Math.Floor(route / Film.Longueur) * Film.Longueur;
            if (r > Film.Tunnel && r < Film.Pont) return 0;
            return r >= Film.Pont && r < 570 ? 1 : r >= 570 ? 0.8f : 0.9f;
        }

        /// <summary>
        /// Lumière du lampadaire qui passe au-dessus de la voiture, de 0 à 1. ou : où en est son reflet, de 0 (à droite) à 1 (à gauche).
        /// Mêmes places que dans la scène : tous les 30 m en ville, tous les 60 m sur le pont, plus rares ensuite. Dans le tunnel, les tubes donnent une lueur froide et régulière.
        /// </summary>
        public static float Passage(double route, out float ou, out bool froid)
        {
            double r = route - Math.Floor(route / Film.Longueur) * Film.Longueur; ou = 0; froid = r > Film.Tunnel - 8 && r < Film.Pont - 8;
            if (froid) { ou = (float)((r - Film.Tunnel + 30) / 30 % 1); return 0.55f * Doux((float)(r - Film.Tunnel + 8) / 13) * Doux((float)(Film.Pont - 8 - r) / 13); }
            foreach (int y in Lampes)
            {
                double t = (r - y + 26.5) / 30; if (t < 0) t += Film.Longueur / 30.0;   // la lampe sort du haut du pare-brise une dizaine de mètres avant qu'on la croise
                if (t >= 0 && t < 1) { ou = (float)t; return (float)Math.Pow(0.5 + 0.5 * Math.Cos((ou - 0.55) * 2 * Math.PI), 2); }
            }
            return 0;
        }
        static readonly int[] Lampes = { 8, 38, 68, 98, 128, 158, 188, 383, 443, 503, 563, 578, 623, 668 };

        /// <summary>Compose l'image dans la toile. tout : la fenêtre entière ; sinon seulement ce qui bouge.</summary>
        public void Dessiner(Toile toile, Moment m, bool tout)
        {
            float sol = Sol(m.Monte), galbe = Galbe * ech, ou; bool froid; float lampe = Passage(m.Route, out ou, out froid) * (1 - m.Jour) * (1 - m.Noir);
            for (int x = 0; x < large; x++) { float t = (x + 0.5f) / large; courbe[x] = sol + galbe * (1 - 4 * t * (1 - t)); }
            int lignes = Math.Min(vh, (int)Math.Ceiling((sol + galbe + 1) / pas) + 1);
            Paysage(film.Vue(m.Route, m.Vitesse < 0.7f, m.Jour, m.Attendre), lignes, Montee(m.Monte), ou, lampe, froid, m.Jour, 1 - m.Noir);
            Reduire(lignes);
            pluie.Dessiner(vue, petite, pl, (lignes + 3) / 4, lignes);

            int bas = tout ? haut : Scene(m.Monte).Height;
            toile.Ecrire(bas, (debut, pasLigne) =>
            {
                int bandes = Math.Max(1, Math.Min(16, bas / 32));
                Parallel.For(0, bandes, b =>
                {
                    var ligne = new int[large];
                    for (int y = bas * b / bandes; y < bas * (b + 1) / bandes; y++)
                    {
                        Fenetre(y, ligne, m, sol, lampe, froid);
                        Marshal.Copy(ligne, 0, new IntPtr(debut.ToInt64() + (long)y * pasLigne), large);
                    }
                });
            });
        }

        /// <summary>Quand le tableau de bord monte, la vue remonte aussi : l'horizon et la ville restent dans la bande du haut.</summary>
        float Montee(float monte) { return (0.64f * Film.H * zoom - coupe - 121 * ech / pas) * monte; }

        /// <summary>La route, agrandie à la taille de la fenêtre, assombrie là où il y a du texte, avec le reflet des lampadaires sur le verre.</summary>
        void Paysage(int[] film, int lignes, float monte, float ou, float lampe, bool froid, float jour, float clair)
        {
            for (int x = 0; x < vl; x++) ombre[x] = (int)((ombreX[x] + (228 - ombreX[x]) * 0.6f * jour) * clair);   // au matin, il fait plus clair partout
            // Le reflet : une bande oblique, à peine visible, qui traverse le pare-brise avec chaque lampadaire.
            float centre = (1.25f - 1.5f * ou) * vl, largeur = 0.10f * vl;
            for (int i = 0; i < reflet.Length; i++)
            {
                float t = (i - centre) / largeur, t2 = (i - centre - 0.17f * vl) / (largeur * 0.3f), f = (float)(Math.Exp(-t * t) + 0.6 * Math.Exp(-t2 * t2)) * lampe * 15;
                reflet[i] = froid ? (int)(f * 0.45f) << 16 | (int)f << 8 | (int)(f * 0.82f) : (int)f << 16 | (int)(f * 0.62f) << 8 | (int)(f * 0.4f);
            }
            int bandes = Math.Max(1, Math.Min(16, lignes / 16));
            Parallel.For(0, bandes, b =>
            {
                for (int y = lignes * b / bandes; y < lignes * (b + 1) / bandes; y++)
                {
                    float s = Math.Max(0, Math.Min(Film.H - 1.01f, (y + 0.5f + coupe + monte) / zoom)); int k = (int)((s - (int)s) * 256), l1 = (int)s * Film.L, l2 = l1 + Film.L, i = y * vl, fond = ombreY[y] + (int)((256 - ombreY[y]) * 0.6f * jour), biais = y * 5 / 8, g0 = (y * 1319) & 4095;
                    for (int x = 0; x < vl; x++, i++)
                    {
                        int c = colonne[x], p = poids[x], a1 = film[l1 + c], a2 = film[l1 + c + 1], b1 = film[l2 + c], b2 = film[l2 + c + 1];
                        int rb1 = a1 & 0xFF00FF, rb2 = b1 & 0xFF00FF, v1 = a1 >> 8 & 0xFF, v2 = b1 >> 8 & 0xFF;
                        rb1 = (rb1 + (((a2 & 0xFF00FF) - rb1) * p >> 8)) & 0xFF00FF; rb2 = (rb2 + (((b2 & 0xFF00FF) - rb2) * p >> 8)) & 0xFF00FF;
                        v1 += ((a2 >> 8 & 0xFF) - v1) * p >> 8; v2 += ((b2 >> 8 & 0xFF) - v2) * p >> 8;
                        rb1 = (rb1 + ((rb2 - rb1) * k >> 8)) & 0xFF00FF; v1 += (v2 - v1) * k >> 8;
                        int o = ombre[x] * fond >> 8;
                        vue[i] = unchecked((int)0xFF000000) | (int)(((uint)rb1 * (uint)o >> 8) & 0xFF00FF) | (v1 * o & 0xFF00);
                        vue[i] += reflet[x + biais] + grain[(g0 + x * 7) & 4095];
                    }
                }
            });
        }

        void Reduire(int lignes)
        {
            int n = (lignes + 3) / 4;
            for (int y = 0; y < n; y++)
            {
                int a = Math.Min(lignes - 1, y * 4 + 1) * vl, b = Math.Min(lignes - 1, y * 4 + 3) * vl;
                for (int x = 0; x < pl; x++)
                {
                    int x1 = Math.Min(vl - 1, x * 4 + 1), x2 = Math.Min(vl - 1, x * 4 + 3), c1 = vue[a + x1], c2 = vue[a + x2], c3 = vue[b + x1], c4 = vue[b + x2];
                    petite[y * pl + x] = ((c1 >> 2 & 0x3F3F3F) + (c2 >> 2 & 0x3F3F3F) + (c3 >> 2 & 0x3F3F3F) + (c4 >> 2 & 0x3F3F3F));
                }
            }
        }

        /// <summary>Une ligne de la fenêtre : la scène au-dessus de la courbe, le tableau de bord dessous, puis les textes et la page.</summary>
        void Fenetre(int y, int[] ligne, Moment m, float sol, float lampe, bool froid)
        {
            float bord = 21 * ech;
            if (y < sol + (Galbe + 1) * ech)
            {
                int i = Math.Min(vh - 1, y / pas) * vl;
                if (pas == 1) Array.Copy(vue, i, ligne, 0, large);
                else
                {
                    int j = (y & 1) == 0 ? i : Math.Min(vh - 1, y / 2 + 1) * vl;
                    for (int x = 0; x < large; x++)
                    {
                        int q = x >> 1, r = (x & 1) == 0 ? q : Math.Min(vl - 1, q + 1);
                        ligne[x] = unchecked((int)0xFF000000) | (vue[i + q] >> 2 & 0x3F3F3F) + (vue[i + r] >> 2 & 0x3F3F3F) + (vue[j + q] >> 2 & 0x3F3F3F) + (vue[j + r] >> 2 & 0x3F3F3F);
                    }
                }
            }
            if (y > sol - 2)
            {
                float fait = m.Progres < 0 ? -1 : m.Progres * large, trait = 1.1f * ech;
                for (int x = 0; x < large; x++)
                {
                    float d = y + 0.5f - courbe[x];
                    if (d < -0.5f) continue;
                    if (d > bord) { ligne[x] = Noir; continue; }
                    // Le rebord accroche la lumière des lampadaires. Pendant une installation, il se remplit de rose.
                    float ligneVive = Math.Max(0, Math.Min(1, trait + 0.5f - d)), lueur = (1 - d / bord) * (1 - d / bord);
                    bool rose = x < fait;
                    float f = ligneVive * (rose ? 1 : 0.42f + 0.3f * lampe) + lueur * (rose ? 0.16f : 0.05f + 0.10f * lampe);
                    int r = Math.Min(255, (int)(8 + f * (rose ? 247 : froid ? 96 : 200))), v = Math.Min(255, (int)(15 + f * (rose ? 96 : froid ? 176 : 118))), b = Math.Min(255, (int)(19 + f * (rose ? 155 : froid ? 150 : 58)));
                    int c = unchecked((int)0xFF000000) | r << 16 | v << 8 | b;
                    ligne[x] = d < 0.5f ? Film.Entre(ligne[x], c, (int)((d + 0.5f) * 256)) : c;
                }
            }
            if (m.Accueil != null)
            {
                int bouge = (int)((Sol(0) - sol) + 0.5f), leger = (int)(34 * ech * m.Monte), limite = (int)(Sol(0) + Galbe * ech), force = (int)(256 * m.ForceAccueil);
                if (y + leger < limite) m.Accueil.Poser(y + leger, ligne, force);      // les textes devant la route
                if (y + bouge >= limite) m.Accueil.Poser(y + bouge, ligne, force);     // ceux du tableau de bord montent avec lui
            }
            if (m.Page != null) m.Page.Poser(y - (haut - m.Page.H) - (int)(sol - Sol(1) + 0.5f), ligne, (int)(256 * m.ForcePage));
            if (m.Logo != null) m.Logo.Poser(y, ligne, 256);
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

        /// <summary>
        /// Donne l'adresse des points à celui qui dessine, sans verrouiller l'image : un bouton peut la lire à tout moment.
        /// </summary>
        public void Ecrire(int lignes, Action<IntPtr, int> dessin)
        {
            if (pixels != IntPtr.Zero) { GdiFlush(); dessin(pixels, Image.Width * 4); return; }
            var d = Image.LockBits(new Rectangle(0, 0, Image.Width, lignes), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);   // Linux, pour les essais
            try { dessin(d.Scan0, d.Stride); } finally { Image.UnlockBits(d); }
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
            pixels = IntPtr.Zero; SelectObject(dc, avant); DeleteObject(section); DeleteDC(dc); dc = IntPtr.Zero;
        }
    }
}
