using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace MesPilotes
{
    /// <summary>
    /// Lit une vidéo H.264 rangée dans l'exécutable avec le lecteur de Windows (Media Foundation), sans rien installer ni écrire sur le disque.
    /// Les images sortent une par une, quand on les demande : la voiture peut ralentir sans saccade. Tout se passe dans un seul fil d'exécution.
    /// Le décodage est fait par le processeur : il continue pendant qu'on change le pilote de la carte graphique.
    /// </summary>
    class Video : IDisposable
    {
        [DllImport("mfplat.dll")] static extern int MFStartup(int version, int options);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IntPtr type);
        [DllImport("mfplat.dll")] static extern int MFCreateMFByteStreamOnStream(IntPtr flux, out IntPtr octets);
        [DllImport("mfreadwrite.dll")] static extern int MFCreateSourceReaderFromByteStream(IntPtr octets, IntPtr reglages, out IntPtr lecteur);
        [DllImport("shlwapi.dll")] static extern IntPtr SHCreateMemStream(byte[] donnees, int taille);

        // Les fonctions de Media Foundation sont appelées par leur rang dans la table de chaque objet, comme dans mfobjects.h et mfreadwrite.h.
        delegate int EcrireGuid(IntPtr o, ref Guid cle, ref Guid valeur);
        delegate int Choisir(IntPtr o, uint piste, IntPtr reserve, IntPtr type);
        delegate int Placer(IntPtr o, ref Guid format, ref Instant quand);
        delegate int Suivante(IntPtr o, uint piste, int options, IntPtr vraiePiste, out int etat, out long quand, out IntPtr image);
        delegate int Reunir(IntPtr o, out IntPtr tampon);
        delegate int Verrouiller(IntPtr o, out IntPtr points, out int place, out int taille);
        delegate int Liberer(IntPtr o);
        [StructLayout(LayoutKind.Explicit, Size = 24)] struct Instant { [FieldOffset(0)] public short Genre; [FieldOffset(8)] public long Valeur; }

        const uint Piste = 0xFFFFFFFC;
        readonly int l, h; readonly double cadence;
        IntPtr lecteur; readonly Suivante suivante; readonly Placer placer; bool ouvert;

        public Video(byte[] fichier, int l, int h, double cadence)
        {
            this.l = l; this.h = h; this.cadence = cadence;
            Verifier(MFStartup(0x20070, 1)); ouvert = true;
            IntPtr flux = IntPtr.Zero, octets = IntPtr.Zero, type = IntPtr.Zero;
            try
            {
                flux = SHCreateMemStream(fichier, fichier.Length); if (flux == IntPtr.Zero) throw new OutOfMemoryException();
                Verifier(MFCreateMFByteStreamOnStream(flux, out octets));
                Verifier(MFCreateSourceReaderFromByteStream(octets, IntPtr.Zero, out lecteur));
                Verifier(MFCreateMediaType(out type));
                var ecrire = Fonction<EcrireGuid>(type, 24);
                Guid genre = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), video = new Guid("73646976-0000-0010-8000-00AA00389B71"), detail = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), nv12 = new Guid("3231564E-0000-0010-8000-00AA00389B71");
                Verifier(ecrire(type, ref genre, ref video)); Verifier(ecrire(type, ref detail, ref nv12));
                Verifier(Fonction<Choisir>(lecteur, 7)(lecteur, Piste, IntPtr.Zero, type));
                suivante = Fonction<Suivante>(lecteur, 9); placer = Fonction<Placer>(lecteur, 8);
            }
            catch { Dispose(); throw; }
            finally { Lacher(ref type); Lacher(ref octets); Lacher(ref flux); }
        }

        static T Fonction<T>(IntPtr o, int rang) { return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), rang * IntPtr.Size), typeof(T)); }
        static void Verifier(int resultat) { if (resultat < 0) Marshal.ThrowExceptionForHR(resultat); }
        static void Lacher(ref IntPtr o) { if (o != IntPtr.Zero) Marshal.Release(o); o = IntPtr.Zero; }

        /// <summary>Se place sur l'image clé qui précède l'image n : les suivantes sortent dans l'ordre.</summary>
        public void Aller(int n)
        {
            var libre = Guid.Empty; var i = new Instant { Genre = 20, Valeur = (long)((n + 0.25) / cadence * 1e7) };
            Verifier(placer(lecteur, ref libre, ref i));
        }

        /// <summary>L'image suivante, rangée dans vers si voulue(numéro) est vrai. Renvoie son numéro, ou -1 à la fin du film.</summary>
        public int Lire(int[] vers, Func<int, bool> voulue)
        {
            for (int essai = 0; essai < 100; essai++)
            {
                int etat; long quand; IntPtr image;
                Verifier(suivante(lecteur, Piste, 0, IntPtr.Zero, out etat, out quand, out image));
                try
                {
                    if ((etat & 2) != 0) return -1;
                    if (image == IntPtr.Zero) continue;
                    int n = (int)Math.Round(quand * cadence / 1e7);
                    if (voulue(n)) Copier(image, vers);
                    return n;
                }
                finally { Lacher(ref image); }
            }
            throw new InvalidOperationException("La vidéo ne donne plus d'image");
        }

        void Copier(IntPtr image, int[] vers)
        {
            IntPtr tampon; Verifier(Fonction<Reunir>(image, 41)(image, out tampon));
            try
            {
                IntPtr p; int place, taille; Verifier(Fonction<Verrouiller>(tampon, 3)(tampon, out p, out place, out taille));
                try
                {
                    if (taille < l * h * 3 / 2) throw new InvalidOperationException("Image vidéo de " + taille + " octets");
                    Convertir(p, taille / 3 * 2 / l, vers);
                }
                finally { Fonction<Liberer>(tampon, 4)(tampon); }
            }
            finally { Lacher(ref tampon); }
        }

        /// <summary>De NV12 (BT.709, de 0 à 255) vers des points rouge, vert, bleu. lignes : la hauteur du tampon, parfois un peu plus grande que l'image.</summary>
        void Convertir(IntPtr p, int lignes, int[] vers)
        {
            Parallel.For(0, 8, b =>
            {
                var y = new byte[l]; var c = new byte[l + 2];
                for (int j = h / 8 * b; j < (b == 7 ? h : h / 8 * (b + 1)); j++)
                {
                    Marshal.Copy(new IntPtr(p.ToInt64() + (long)j * l), y, 0, l);
                    if ((j & 1) == 0 || j == h / 8 * b) { Marshal.Copy(new IntPtr(p.ToInt64() + (long)(lignes + j / 2) * l), c, 0, l); c[l] = c[l - 2]; c[l + 1] = c[l - 1]; }
                    for (int x = 0, i = j * l; x < l; x += 2, i += 2)
                    {
                        int u = c[x] - 128, v = c[x + 1] - 128, u2 = (u + c[x + 2] - 128) >> 1, v2 = (v + c[x + 3] - 128) >> 1;
                        vers[i] = Point(y[x], u, v); vers[i + 1] = Point(y[x + 1], u2, v2);
                    }
                }
            });
        }

        static int Point(int y, int u, int v)
        {
            y = (y << 16) + 32768;
            int r = (y + 103206 * v) >> 16, g = (y - 12276 * u - 30679 * v) >> 16, b = (y + 121609 * u) >> 16;
            if (((r | g | b) & ~255) != 0) { r = r < 0 ? 0 : r > 255 ? 255 : r; g = g < 0 ? 0 : g > 255 ? 255 : g; b = b < 0 ? 0 : b > 255 ? 255 : b; }
            return unchecked((int)0xFF000000) | r << 16 | g << 8 | b;
        }

        public void Dispose() { Lacher(ref lecteur); if (ouvert) { ouvert = false; MFShutdown(); } }
    }
}
