using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MesPilotes
{
    /// <summary>
    /// La pluie sur le pare-brise. Chaque goutte est une petite loupe : on y voit la ville à l'envers.
    /// À l'arrêt les gouttes coulent ; quand la voiture roule, le vent les pousse vers le haut et les côtés.
    /// </summary>
    public class Pluie
    {
        class Goutte { public float X, Y, R, Vx, Vy, Long = 1, Biais, Attente, Trace; public bool Coule, Perle; }   // Perle : petite trace laissée par une goutte qui coule

        readonly int l, h; readonly float u;   // u : un pixel du dessin, en pixels réels
        readonly Random alea;
        readonly List<Goutte> gouttes = new List<Goutte>(), neuves = new List<Goutte>();
        readonly int max;
        double aVenir;
        readonly float[] eau; readonly int el, eh;   // le film d'eau laissé par les gouttes qui coulent, quatre fois plus petit que la vue

        public Pluie(int l, int h, float u)
        {
            this.l = l; this.h = h; this.u = u; alea = new Random(5);
            max = Math.Min(1800, (int)(l / u * h / u / 330));
            el = (l + 3) / 4 + 1; eh = (h + 3) / 4 + 1; eau = new float[el * eh];
            for (int i = 0; i < max * 3 / 4; i++) gouttes.Add(Neuve());
            for (int i = 0; i < 160; i++) Avancer(0.05f, 0, 1);   // le pare-brise est déjà mouillé à l'ouverture
        }

        public int Nombre { get { return gouttes.Count; } }
        float Hasard() { return (float)alea.NextDouble(); }

        Goutte Neuve()
        {
            float t = Hasard();
            return new Goutte { X = Hasard() * l, Y = Hasard() * h, R = (1.1f + 1.9f * Hasard() + 7.5f * t * t * t * t) * u, Biais = Hasard() - 0.5f, Attente = Hasard() * 21 };
        }

        /// <summary>dt en secondes, vitesse de 0 à 1. force : 0, il ne pleut plus et le verre sèche ; 1, une pluie normale ; au-dessus, une averse.</summary>
        public void Avancer(float dt, float vitesse, float force)
        {
            aVenir += dt * force * max * 0.16;
            while (aVenir >= 1) { aVenir--; if (gouttes.Count < max * force * 1.4f) { var g = Neuve(); g.R *= 0.75f + 0.4f * force; gouttes.Add(g); } }
            // Le nombre de gouttes suit la force. S'il y en a trop, elles sèchent plus vite ; sans pluie, le verre est sec en quelques secondes.
            float sec = Math.Max(0, 1 - force * 4);
            float seche = (0.012f + 0.03f * vitesse + 2.6f * sec + (gouttes.Count > max * force * 1.5f ? 0.5f : 0)) * u * dt;
            float reste = Math.Max(0, 1 - dt * (0.42f + 1.2f * sec));
            for (int i = 0; i < eau.Length; i++) eau[i] *= reste;
            for (int i = 0; i < gouttes.Count; i++)
            {
                var g = gouttes[i];
                g.R -= g.Perle ? seche + 0.16f * u * dt : seche;
                if (!g.Coule)
                {
                    if (g.R > (5.6f - 2f * vitesse) * u && (g.Attente -= dt) < 0) { g.Coule = true; g.Attente = 0; }
                    continue;
                }
                // Une goutte descend par à-coups : elle s'accroche, puis repart.
                if ((g.Attente -= dt) < 0) { g.Attente = 0.15f + Hasard() * 0.9f; g.Trace = Hasard() < 0.28f ? 0.08f : 0.5f + Hasard() * 1.1f; g.Biais = Hasard() - 0.5f; }
                float poids = g.R / u * 21 * g.Trace, dx = (g.X - l * 0.618f) / l, dy = (g.Y - h * 1.35f) / h;
                float vx = g.Biais * 13 * g.Trace * u + dx * 420 * vitesse * g.Trace * u, vy = poids * u * (1 - 0.8f * vitesse) + dy * 190 * vitesse * g.Trace * u;
                float k = Math.Min(1, dt * 7); g.Vx += (vx - g.Vx) * k; g.Vy += (vy - g.Vy) * k;
                float px = g.Vx * dt, py = g.Vy * dt, pas = (float)Math.Sqrt(px * px + py * py);
                Mouiller(g.X, g.Y, g.X + px, g.Y + py, g.R * 0.85f);
                g.X += px; g.Y += py;
                g.Long += (Math.Min(1.9f, 1.08f + pas / Math.Max(0.001f, dt) / u / 130) - g.Long) * k;
                // Elle laisse derrière elle un chapelet de perles et maigrit d'autant.
                if (pas > 0 && Hasard() < pas / (7f * u) && gouttes.Count + neuves.Count < max * Math.Max(0.3f, force))
                {
                    neuves.Add(new Goutte { X = g.X + (Hasard() - 0.5f) * g.R * 0.7f, Y = g.Y - Math.Sign(g.Vy) * g.R * 1.3f, R = g.R * (0.2f + 0.24f * Hasard()), Biais = Hasard() - 0.5f, Attente = 8, Perle = true });
                    g.R *= 0.988f;
                }
                // Elle avale ce qu'elle touche.
                for (int j = 0; j < gouttes.Count; j++)
                {
                    var a = gouttes[j]; if (a == g || a.R > g.R || a.R <= 0) continue;
                    float ex = a.X - g.X, ey = a.Y - g.Y, s = (a.R + g.R) * 0.8f;
                    if (ex * ex + ey * ey < s * s) { g.R = Math.Min(10f * u, (float)Math.Pow(g.R * g.R * g.R + a.R * a.R * a.R, 1 / 3.0)); a.R = 0; }
                }
                if (g.R < 2.4f * u) { g.Coule = false; g.Long = 1; g.Attente = 2; }
            }
            gouttes.AddRange(neuves); neuves.Clear();
            gouttes.RemoveAll(g => g.R < 0.55f * u || g.Y - 3 * g.R > h || g.Y + 3 * g.R < 0 || g.X + g.R < 0 || g.X - g.R > l);
        }

        void Mouiller(float x1, float y1, float x2, float y2, float r)
        {
            int n = 1 + (int)(Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1)) / 4);
            for (int i = 0; i < n; i++)
            {
                float t = (i + 1f) / n, cx = (x1 + (x2 - x1) * t) / 4, cy = (y1 + (y2 - y1) * t) / 4, k = Math.Max(1.1f, r / 4 + 0.6f);
                for (int y = Math.Max(0, (int)(cy - k)); y <= Math.Min(eh - 1, (int)(cy + k)); y++)
                    for (int x = Math.Max(0, (int)(cx - k)); x <= Math.Min(el - 1, (int)(cx + k)); x++)
                    {
                        float dx = x - cx, dy = y - cy, f = 1.3f * (1 - (dx * dx + dy * dy) / (k * k));
                        if (f > eau[y * el + x]) eau[y * el + x] = Math.Min(1, f);
                    }
            }
        }

        float Pente(int e) { return e > 0 && e + 1 < eau.Length ? eau[e - 1] - eau[e + 1] : 0; }

        /// <summary>Ce qu'on voit à travers l'eau en un point : un peu plus bas, dévié par la pente, et un peu plus lumineux (la vue ne dépasse jamais 228 par couleur).</summary>
        int Coin(int[] petite, int pl, int ph, int x, int y, int e)
        {
            int c = Lire(petite, pl, ph, x + Pente(e) * 5, y + 5) & 0xFFFFFF;
            return c - ((c >> 4) & 0x0F0F0F) + ((c >> 3) & 0x1F1F1F);
        }

        /// <summary>La couleur de la petite vue à cet endroit, fondue entre les quatre points voisins.</summary>
        static int Lire(int[] petite, int pl, int ph, float x, float y)
        {
            x = Math.Max(0, Math.Min(pl - 1.01f, x)); y = Math.Max(0, Math.Min(ph - 1.01f, y));
            int cx = (int)x, cy = (int)y, p = cy * pl + cx, fx = (int)((x - cx) * 256);
            return Film.Entre(Film.Entre(petite[p], petite[p + 1], fx), Film.Entre(petite[p + pl], petite[p + pl + 1], fx), (int)((y - cy) * 256));
        }

        /// <summary>Là où une goutte vient de couler, le verre est mouillé : la ville y est étalée, floue et un peu plus lumineuse.</summary>
        void Voile(int[] vue, int[] petite, int pl, int ph, int bas)
        {
            Parallel.For(0, Math.Min(eh - 1, bas / 4), cy =>
            {
                for (int cx = 0; cx < Math.Min(el, pl) - 1; cx++)
                {
                    int e = cy * el + cx; float e1 = eau[e], e2 = eau[e + 1], e3 = eau[e + el], e4 = eau[e + el + 1];
                    if (e1 + e2 + e3 + e4 < 0.08f) continue;   // trop peu d'eau pour se voir
                    // La pente du film d'eau dévie la lumière, comme une vaguelette. On lit la ville aux quatre coins du carreau et on fond entre eux :
                    // deux carreaux voisins partagent leurs coins, donc la traînée ne se découpe pas en marches.
                    int pb = Math.Min(ph, (bas + 3) / 4);
                    int c1 = Coin(petite, pl, pb, cx, cy, e), c2 = Coin(petite, pl, pb, cx + 1, cy, e + 1), c3 = Coin(petite, pl, pb, cx, cy + 1, e + el), c4 = Coin(petite, pl, pb, cx + 1, cy + 1, e + el + 1);
                    for (int j = 0; j < 4; j++)
                    {
                        int y = cy * 4 + j; if (y >= bas) break;
                        int gauche = Film.Entre(c1, c3, j * 64), droite = Film.Entre(c2, c4, j * 64), k = y * l + cx * 4;
                        float w = (e1 * (4 - j) + e3 * j) * 50, pas = ((e2 * (4 - j) + e4 * j) * 50 - w) / 4;
                        for (int i = 0; i < 4 && cx * 4 + i < l; i++, k++, w += pas) vue[k] = Film.Entre(vue[k], Film.Entre(gauche, droite, i * 64), (int)w);
                    }
                }
            });
        }

        /// <summary>
        /// Pose les gouttes sur vue (largeur l). petite est la même vue, floue et quatre fois plus petite : c'est elle qu'on voit dans les gouttes.
        /// Rien n'est dessiné sous la ligne bas.
        /// </summary>
        public void Dessiner(int[] vue, int[] petite, int pl, int ph, int bas)
        {
            Voile(vue, petite, pl, ph, bas);
            const int bandes = 8;
            Parallel.For(0, bandes, b =>
            {
                foreach (var g in gouttes)
                {
                    float rx = g.R * (g.Coule ? 0.94f : 1.04f + 0.22f * g.Biais), ry = g.R * g.Long * (g.Coule ? 1 : 1 - 0.18f * g.Biais), champ = 7 * g.R + 26 * u;
                    int x0 = Math.Max(0, (int)(g.X - rx - 1)), x1 = Math.Min(l - 1, (int)(g.X + rx + 1)), y0 = Math.Max(bas * b / bandes, (int)(g.Y - ry - 1)), y1 = Math.Min(bas * (b + 1) / bandes - 1, (int)(g.Y + ry + 1));
                    float penche = g.Coule ? 0 : g.Biais * 0.55f;
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float nx = (x - g.X) / rx, ny = (y - g.Y) / ry, d = nx * nx + ny * ny + penche * nx * ny;
                            if (g.Coule && ny < 0) d += nx * nx * -ny * 0.9f;   // plus étroite en haut
                            if (d >= 1) continue;
                            float couvre = Math.Min(1, (1 - d) * g.R * 0.62f + 0.12f);
                            float sx = (g.X - nx * champ) / 4, sy = (g.Y - ny * champ * 0.8f) / 4;
                            sx = sx < 0 ? -sx : sx >= pl ? 2 * pl - 2 - sx : sx; sy = sy < 0 ? -sy : sy >= ph ? 2 * ph - 2 - sy : sy;   // au bord, la vue se replie comme dans un miroir
                            int c = g.R < 3 * u ? petite[(int)Math.Min(ph - 1, Math.Max(0, sy)) * pl + (int)Math.Min(pl - 1, Math.Max(0, sx))] : Lire(petite, pl, ph, sx, sy), i = y * l + x;
                            float ombre = 1.75f - 1.5f * d * d;                                   // le bord d'une goutte est sombre
                            float ex = nx + 0.34f, ey = ny + 0.42f, point = 1 - (ex * ex + ey * ey) * 15;     // et un point brille en haut à gauche
                            float eclat = point > 0 && g.R > 1.6f * u ? point * 80 : 0, bord = ny > 0 ? ny * d * 30 : 0;   // le bas ramasse la lumière du ciel
                            int r = (int)((c >> 16 & 255) * ombre + eclat + bord * 1.1f), v = (int)((c >> 8 & 255) * ombre + eclat + bord), bl = (int)((c & 255) * ombre + eclat + bord * 0.95f);
                            vue[i] = Film.Entre(vue[i], (r > 255 ? 255 : r) << 16 | (v > 255 ? 255 : v) << 8 | (bl > 255 ? 255 : bl), (int)(couvre * 256));
                        }
                }
            });
        }
    }
}
