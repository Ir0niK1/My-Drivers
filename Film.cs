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
    /// La route filmée depuis la voiture : une boucle d'images calculées en 3D par nos soins (dossier « scene »), lue à la vitesse de la voiture.
    /// Les images sont décodées à l'avance, en arrière-plan : la fenêtre n'attend jamais.
    /// </summary>
    public class Film : IDisposable
    {
        public const int L = 1920, H = 800;   // la boucle fait 90 mètres, une image par mètre
        /// <summary>La voiture s'arrête toujours entre deux lampadaires : aux images 12, 42 ou 72. Ce sont celles qui existent aussi au matin.</summary>
        public const int Repos = 12, Ecart = 30;

        class Case { public int Numero = -1; public int[] Points; public long Servi; }

        static byte[] tout, aube;
        static List<int> debuts, aubes;

        readonly Case[] cases = new Case[8];
        readonly object verrou = new object();
        readonly int[] melange = new int[L * H];
        int[] matin; int cleMatin = -1;
        int voulu = Repos, sens = 1;
        long compteur;
        bool fini;
        double cleMelange = -1; float cleJour = -1;
        int[] derniere;

        public Film()
        {
            if (debuts == null) Ouvrir();
            for (int i = 0; i < cases.Length; i++) cases[i] = new Case();
            derniere = Obtenir(Repos, true);
            for (int i = 0; i < 2; i++) new Thread(Prevoir) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Film" }.Start();
        }

        public static int Nombre { get { if (debuts == null) Ouvrir(); return Math.Max(1, debuts.Count); } }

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
        static void Ouvrir()
        {
            tout = Lire("route.mjpg"); aube = Lire("matin.mjpg");
            aubes = Debuts(aube); debuts = Debuts(tout);
        }

        static List<int> Debuts(byte[] b)
        {
            var l = new List<int>();
            for (int i = 0; i + 2 < b.Length; i++) if (b[i] == 0xFF && b[i + 1] == 0xD8 && b[i + 2] == 0xFF) l.Add(i);
            return l;
        }

        static void Decoder(byte[] b, int debut, int taille, int[] vers)
        {
            if (taille <= 0) { for (int i = 0; i < vers.Length; i++) vers[i] = unchecked((int)0xFF080F13); return; }
            using (var m = new MemoryStream(b, debut, taille, false))
            using (var image = new Bitmap(m))
            {
                var d = image.LockBits(new Rectangle(0, 0, L, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                try { for (int y = 0; y < H; y++) Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), vers, y * L, L); }
                finally { image.UnlockBits(d); }
            }
        }

        static void Decoder(int n, int[] vers)
        {
            Decoder(tout, debuts, n, vers);
        }

        static void Decoder(byte[] b, List<int> ou, int n, int[] vers)
        {
            if (n >= ou.Count) Decoder(b, 0, 0, vers); else Decoder(b, ou[n], (n + 1 < ou.Count ? ou[n + 1] : b.Length) - ou[n], vers);
        }

        static int Tour(int n) { int t = Nombre; return ((n % t) + t) % t; }

        /// <summary>L'image demandée, ou la plus récente si elle n'est pas encore prête (sauf si on accepte d'attendre).</summary>
        int[] Obtenir(int n, bool attendre)
        {
            lock (verrou)
            {
                foreach (var c in cases) if (c.Numero == n && c.Points != null) { c.Servi = ++compteur; return derniere = c.Points; }
                if (!attendre) return derniere;
            }
            var p = new int[L * H]; Decoder(n, p);
            lock (verrou) { var c = Libre(); c.Numero = n; c.Points = p; c.Servi = ++compteur; }
            return derniere = p;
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
            while (true)
            {
                Case c = null; int n = -1; int[] p;
                lock (verrou)
                {
                    while (!fini)
                    {
                        for (int i = 0; i < 5 && n < 0; i++) { int k = Tour(voulu + i * sens); if (Array.FindIndex(cases, x => x.Numero == k) < 0) n = k; }
                        if (n >= 0) break;
                        Monitor.Wait(verrou);
                    }
                    if (fini) return;
                    c = Libre(); p = c.Points ?? new int[L * H]; c.Numero = n; c.Points = null; c.Servi = ++compteur;   // Numero déjà posé : l'autre fil prend la suivante
                }
                try { Decoder(n, p); } catch (Exception) { }
                lock (verrou) c.Points = p;
            }
        }

        /// <summary>
        /// La vue à cet endroit de la route. À petite vitesse, deux images voisines sont fondues l'une dans l'autre pour que l'arrêt reste doux.
        /// jour : de 0 (nuit) à 1 (matin), seulement à l'arrêt.
        /// </summary>
        public int[] Vue(double metres, bool lent, float jour, bool attendre)
        {
            double pos = metres - Math.Floor(metres / Nombre) * Nombre;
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
            if (cleMatin != n) { if (matin == null) matin = new int[L * H]; Decoder(aube, aubes, n / Ecart, matin); cleMatin = n; cleJour = -1; }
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
