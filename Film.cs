using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace MesPilotes
{
    /// <summary>
    /// La route filmée depuis la voiture : un trajet de 720 mètres calculé en 3D par nos soins (dossier « scene »), qui recommence sans raccord.
    /// Les images sont décodées à l'avance, en arrière-plan : la fenêtre n'attend jamais.
    /// Si Windows ne sait pas lire la vidéo (éditions N), la vue reste sur une image fixe, avec la pluie.
    /// </summary>
    public class Film : IDisposable
    {
        public const int L = 1920, H = 800, Nombre = 1440, ParMetre = 2;   // deux images par mètre
        const double Cadence = 30;                                         // celle du fichier ; à l'écran, c'est la voiture qui décide
        /// <summary>Les endroits où la voiture peut s'arrêter, en mètres. Ces images existent aussi au matin.</summary>
        public static readonly int[] Arrets = { 40, 130, 400, 490, 590, 680 };
        public const int Tunnel = 210, Pont = 360, Longueur = Nombre / ParMetre;

        /// <summary>Pour les essais sans Windows : donne l'image n à la place de la vidéo.</summary>
        internal static Action<int, int[]> Autre = null;
        /// <summary>Pourquoi la vidéo n'est pas lue, ou vide si tout va bien.</summary>
        public static string Souci { get; private set; }
        public static long Lues;

        class Case { public int Numero = -1; public int[] Points; public long Servi; }

        static byte[] nuit, aube;
        static List<int> nuits, aubes;

        readonly Case[] cases = new Case[8];
        readonly object verrou = new object();
        readonly int[] melange = new int[L * H];
        int[] matin, fixe; int cleMatin = -1, cleFixe = -1;
        int voulu = Arrets[0] * ParMetre;
        long compteur;
        bool fini, panne;
        double cleMelange = -1; float cleJour = -1;
        int[] derniere;

        public Film()
        {
            if (nuits == null) { nuit = Lire("nuit.mjpg"); aube = Lire("matin.mjpg"); aubes = Debuts(aube); nuits = Debuts(nuit); }
            Souci = "";
            for (int i = 0; i < cases.Length; i++) cases[i] = new Case();
            derniere = Fixe(voulu);   // en attendant la vidéo
            var fil = new Thread(Prevoir) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Film" };
            fil.SetApartmentState(ApartmentState.MTA); fil.Start();
        }

        static byte[] Lire(string nom)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nom))
            {
                if (s == null) return new byte[0];
                var b = new byte[s.Length];
                for (int lu = 0; lu < b.Length;) lu += s.Read(b, lu, b.Length - lu);
                return b;
            }
        }

        /// <summary>Des images JPEG mises bout à bout : chacune commence par FF D8 FF, une suite impossible à l'intérieur d'une image.</summary>
        static List<int> Debuts(byte[] b)
        {
            var l = new List<int>();
            for (int i = 0; i + 2 < b.Length; i++) if (b[i] == 0xFF && b[i + 1] == 0xD8 && b[i + 2] == 0xFF) l.Add(i);
            return l;
        }

        static void Decoder(byte[] b, List<int> ou, int n, int[] vers)
        {
            if (n >= ou.Count) { for (int i = 0; i < vers.Length; i++) vers[i] = unchecked((int)0xFF080F13); return; }
            using (var m = new MemoryStream(b, ou[n], (n + 1 < ou.Count ? ou[n + 1] : b.Length) - ou[n], false))
            using (var image = new Bitmap(m))
            {
                var d = image.LockBits(new Rectangle(0, 0, L, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                try { for (int y = 0; y < H; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), vers, y * L, L); }
                finally { image.UnlockBits(d); }
            }
        }

        /// <summary>Le rang, dans Arrets, de l'endroit le plus proche de l'image n.</summary>
        static int Proche(int n)
        {
            int choix = 0, ecart = int.MaxValue;
            for (int i = 0; i < Arrets.Length; i++) { int e = Tour(n - Arrets[i] * ParMetre); e = Math.Min(e, Nombre - e); if (e < ecart) { ecart = e; choix = i; } }
            return choix;
        }

        /// <summary>L'image fixe la plus proche : au tout début, et quand la vidéo manque.</summary>
        int[] Fixe(int n)
        {
            int k = Proche(n);
            if (cleFixe != k) { var p = new int[L * H]; Decoder(nuit, nuits, k, p); fixe = p; cleFixe = k; }
            return fixe;
        }

        /// <summary>Le premier endroit où s'arrêter à partir de là, en mètres.</summary>
        public static double Arret(double metres)
        {
            double tour = Math.Floor(metres / Longueur) * Longueur;
            foreach (int a in Arrets) if (tour + a >= metres) return tour + a;
            return tour + Longueur + Arrets[0];
        }

        static int Tour(int n) { return ((n % Nombre) + Nombre) % Nombre; }

        /// <summary>L'image demandée, ou la plus récente si elle n'est pas encore prête (sauf si on accepte d'attendre).</summary>
        int[] Obtenir(int n, bool attendre)
        {
            lock (verrou)
            {
                var fin = DateTime.Now.AddSeconds(10);
                while (!panne)
                {
                    foreach (var c in cases) if (c.Numero == n && c.Points != null) { c.Servi = ++compteur; return derniere = c.Points; }
                    if (!attendre || DateTime.Now > fin) return derniere;
                    Monitor.Wait(verrou, 100);
                }
            }
            return derniere = Fixe(n);
        }

        /// <summary>La case la moins utile : jamais l'image affichée, ni une image qui va servir.</summary>
        Case Libre()
        {
            Case choix = null;
            foreach (var c in cases)
            {
                if (c.Points != null && (c.Points == derniere || (c.Numero >= 0 && Tour(c.Numero - voulu) < 5))) continue;
                if (choix == null || c.Servi < choix.Servi) choix = c;
            }
            return choix ?? cases[0];
        }

        void Prevoir()
        {
            Video video = null; int suivante = -1;   // la prochaine image que la vidéo donnera ; -1 : inconnue
            try
            {
                if (Autre == null) video = new Video(Lire("route.mp4"), L, H, Cadence);
                while (true)
                {
                    Case c = null; int n = -1; int[] p;
                    lock (verrou)
                    {
                        while (!fini)
                        {
                            for (int i = 0; i < 5 && n < 0; i++) { int k = Tour(voulu + i); if (Array.FindIndex(cases, x => x.Numero == k) < 0) n = k; }
                            if (n >= 0) break;
                            Monitor.Wait(verrou);
                        }
                        if (fini) return;
                        c = Libre(); p = c.Points ?? new int[L * H]; c.Numero = -1; c.Points = null;
                    }
                    if (video == null) Autre(n, p);
                    else
                    {
                        if (suivante < 0 || n < suivante || n > suivante + 45) video.Aller(n);
                        int lue; do lue = video.Lire(p, x => x >= n); while (lue >= 0 && lue < n);
                        if (lue < 0) { suivante = -1; throw new InvalidOperationException("La vidéo s'arrête avant l'image " + n); }
                        n = lue; suivante = Tour(lue + 1); if (suivante == 0) suivante = -1;
                    }
                    lock (verrou) { c.Numero = n; c.Points = p; c.Servi = ++compteur; Lues++; Monitor.PulseAll(verrou); }
                }
            }
            catch (Exception e) { Souci = e.GetType().Name + ", " + e.Message; lock (verrou) { panne = true; Monitor.PulseAll(verrou); } }
            finally { if (video != null) video.Dispose(); }
        }

        /// <summary>
        /// La vue à cet endroit de la route. À petite vitesse, deux images voisines sont fondues l'une dans l'autre pour que l'arrêt reste doux.
        /// jour : de 0 (nuit) à 1 (matin), seulement à l'arrêt.
        /// </summary>
        public int[] Vue(double metres, bool lent, float jour, bool attendre)
        {
            double pos = metres * ParMetre; pos -= Math.Floor(pos / Nombre) * Nombre;
            int n = Tour((int)Math.Floor(pos + (lent ? 1e-6 : 0.5))); double reste = lent ? pos - Math.Floor(pos + 1e-6) : 0;
            lock (verrou) { voulu = n; Monitor.PulseAll(verrou); }
            var a = Obtenir(n, attendre);
            int poids = (int)(reste * 256);
            if (poids > 3)
            {
                var b = Obtenir(Tour(n + 1), attendre); cleJour = -1;
                if (b == a) return a;
                if (cleMelange != pos) { Fondre(a, b, poids); cleMelange = pos; }
                lock (verrou) derniere = a;
                return melange;
            }
            cleMelange = -1;
            if (jour <= 0) { cleJour = -1; return a; }
            if (cleMatin != n) { if (matin == null) matin = new int[L * H]; Decoder(aube, aubes, Proche(n), matin); cleMatin = n; cleJour = -1; }
            if (jour >= 1) return matin;
            if (cleJour != jour) { Fondre(a, matin, (int)(jour * 256)); cleJour = jour; }
            return melange;
        }

        void Fondre(int[] a, int[] b, int k)
        {
            Parallel.For(0, 8, t =>
            {
                for (int i = L * H / 8 * t, fin = t == 7 ? L * H : L * H / 8 * (t + 1); i < fin; i++) melange[i] = Entre(a[i], b[i], k);
            });
        }

        /// <summary>Mélange deux couleurs ; k va de 0 à 256.</summary>
        public static int Entre(int a, int b, int k)
        {
            int rb = a & 0xFF00FF, g = a & 0xFF00;
            return unchecked((int)0xFF000000) | ((rb + (((b & 0xFF00FF) - rb) * k >> 8)) & 0xFF00FF) | ((g + (((b & 0xFF00) - g) * k >> 8)) & 0xFF00);
        }

        public void Dispose() { lock (verrou) { fini = true; Monitor.PulseAll(verrou); } }
    }
}
