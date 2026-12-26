using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MesPilotes
{
    /// <summary>Un passage du test : la carte, la charge utilisée et le résultat (plus il est haut, plus la carte va vite).</summary>
    public class Chrono { public string Carte = "", Marque = ""; public int Charge; public double Score; }

    /// <summary>
    /// Petit test de la carte graphique, avant et après un nouveau pilote : un calcul toujours identique, fait par OpenGL,
    /// dans une image que personne ne voit. Il repère un pilote nettement plus lent, pas un gain propre à un jeu.
    /// </summary>
    public static class Course
    {
        const int Large = 1280, Haut = 720;

        [StructLayout(LayoutKind.Sequential)]
        struct Format { public short Taille, Version; public int Options; public byte Type, Couleur, R, Rd, V, Vd, B, Bd, A, Ad, Cumul, Cr, Cv, Cb, Ca, Fond, Pochoir, Aux, Plan, Reserve; public int M1, M2, M3; }

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr f);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr f, IntPtr dc);
        [DllImport("gdi32.dll")] static extern int ChoosePixelFormat(IntPtr dc, ref Format f);
        [DllImport("gdi32.dll")] static extern bool SetPixelFormat(IntPtr dc, int n, ref Format f);
        [DllImport("opengl32.dll")] static extern IntPtr wglGetCurrentContext();
        [DllImport("opengl32.dll")] static extern IntPtr wglCreateContext(IntPtr dc);
        [DllImport("opengl32.dll")] static extern bool wglMakeCurrent(IntPtr dc, IntPtr c);
        [DllImport("opengl32.dll")] static extern bool wglDeleteContext(IntPtr c);
        [DllImport("opengl32.dll", CharSet = CharSet.Ansi)] static extern IntPtr wglGetProcAddress(string nom);
        [DllImport("opengl32.dll")] static extern IntPtr glGetString(int nom);
        [DllImport("opengl32.dll")] static extern void glFinish();
        [DllImport("opengl32.dll")] static extern int glGetError();
        [DllImport("opengl32.dll")] static extern void glViewport(int x, int y, int l, int h);
        [DllImport("opengl32.dll")] static extern void glGenTextures(int n, out int t);
        [DllImport("opengl32.dll")] static extern void glBindTexture(int genre, int t);
        [DllImport("opengl32.dll")] static extern void glTexParameteri(int genre, int quoi, int v);
        [DllImport("opengl32.dll")] static extern void glTexImage2D(int genre, int niveau, int interne, int l, int h, int bord, int format, int type, IntPtr d);
        [DllImport("opengl32.dll")] static extern void glBegin(int m);
        [DllImport("opengl32.dll")] static extern void glEnd();
        [DllImport("opengl32.dll")] static extern void glVertex2f(float x, float y);
        [DllImport("opengl32.dll")] static extern void glReadPixels(int x, int y, int l, int h, int format, int type, byte[] d);

        delegate int Creer(int genre);
        delegate int Creer0();
        delegate void Source(int s, int n, string[] t, int[] l);
        delegate void Un(int a);
        delegate void Deux(int a, int b);
        delegate void Lire(int a, int quoi, out int v);
        delegate void Fabriquer(int n, out int t);
        delegate int Trouver(int p, string nom);
        delegate void Attacher(int cible, int point, int genre, int t, int niveau);
        delegate int Etat_(int cible);

        static T F<T>(string nom) where T : class
        {
            IntPtr p = wglGetProcAddress(nom); long v = p.ToInt64();
            if (v >= -1 && v <= 3) throw new NotSupportedException(nom);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
        }

        const string Sommet = "#version 110\nvoid main(){gl_Position=gl_Vertex;}";
        // Le résultat de chaque tour sert au suivant : la carte ne peut rien sauter.
        const string Calcul = "#version 110\nuniform int tours;\nvoid main(){vec2 p=gl_FragCoord.xy*0.0021;vec4 v=vec4(p,p.yx+1.3);for(int i=0;i<tours;i++){v=fract(v*vec4(1.137,1.311,1.519,1.713)+v.yzwx*v.zwxy+vec4(0.31,0.17,0.53,0.11));v=sqrt(v*0.97+0.01)+sin(v.wxyz*3.1)*0.1;}gl_FragColor=v;}";

        /// <summary>Environ 8 secondes. Null si la carte ne se laisse pas mesurer. reference : le passage d'avant, pour refaire exactement le même calcul.</summary>
        public static Chrono Mesurer(Chrono reference)
        {
            Chrono r = null;
            var t = new Thread(() => { try { r = Rouler(reference); } catch (Exception) { } }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA); t.Start();
            return t.Join(60000) ? r : null;
        }

        static Chrono Rouler(Chrono reference)
        {
            var f = new NativeWindow(); f.CreateHandle(new CreateParams { Width = 16, Height = 16, Style = unchecked((int)0x80000000) });
            wglGetCurrentContext();   // charge opengl32 : sans lui, Windows refuse SetPixelFormat
            IntPtr dc = GetDC(f.Handle), gl = IntPtr.Zero;
            try
            {
                var pf = new Format { Taille = 40, Version = 1, Options = 4 | 0x20, Couleur = 32 };
                if (!SetPixelFormat(dc, ChoosePixelFormat(dc, ref pf), ref pf)) return null;
                gl = wglCreateContext(dc); if (gl == IntPtr.Zero || !wglMakeCurrent(dc, gl)) return null;
                var c = new Chrono { Carte = Marshal.PtrToStringAnsi(glGetString(0x1F01)) ?? "", Marque = Marshal.PtrToStringAnsi(glGetString(0x1F00)) ?? "" };
                if (reference != null && reference.Carte != c.Carte) return null;
                Preparer();
                int prog = Programme(), tours = F<Trouver>("glGetUniformLocation")(prog, "tours"); var regler = F<Deux>("glUniform1i");
                Action<int> image = n => { regler(tours, n); glBegin(4); glVertex2f(-1, -1); glVertex2f(3, -1); glVertex2f(-1, 3); glEnd(); glFinish(); };

                // La charge vise 12 ms par image : assez pour mesurer, trop court pour gêner Windows.
                int charge = reference == null ? 16 : reference.Charge; var h = Stopwatch.StartNew();
                for (int i = 0; i < 20; i++) image(16);   // réveille la carte
                if (reference == null)
                    for (int i = 0; i < 12; i++)
                    {
                        double debut = h.Elapsed.TotalMilliseconds; for (int k = 0; k < 4; k++) image(charge);
                        double ms = (h.Elapsed.TotalMilliseconds - debut) / 4;
                        if (ms > 9 && ms < 16) break;
                        charge = (int)Math.Max(4, Math.Min(100000, charge * Math.Max(0.25, Math.Min(4, 12 / Math.Max(0.05, ms)))));
                    }
                c.Charge = charge;
                h.Restart(); while (h.ElapsedMilliseconds < 1500) image(charge);   // le temps que la carte prenne sa vitesse
                var notes = new List<double>();
                for (int s = 0; s < 10; s++)
                {
                    int n = 0; h.Restart(); while (h.ElapsedMilliseconds < 600) { image(charge); n++; }
                    notes.Add(n * (double)charge / h.Elapsed.TotalSeconds);
                }
                var pixel = new byte[4]; glReadPixels(Large / 2, Haut / 2, 1, 1, 0x1908, 0x1401, pixel);
                if (glGetError() != 0 || pixel.All(x => x == 0)) return null;   // rien n'a été calculé
                c.Score = Retenir(notes); return c;
            }
            finally
            {
                wglMakeCurrent(IntPtr.Zero, IntPtr.Zero); if (gl != IntPtr.Zero) wglDeleteContext(gl);
                ReleaseDC(f.Handle, dc); f.DestroyHandle();
            }
        }

        static void Preparer()
        {
            int t, fbo;
            glGenTextures(1, out t); glBindTexture(0x0DE1, t); glTexParameteri(0x0DE1, 0x2801, 0x2600); glTexParameteri(0x0DE1, 0x2800, 0x2600);
            glTexImage2D(0x0DE1, 0, 0x8058, Large, Haut, 0, 0x1908, 0x1401, IntPtr.Zero);
            F<Fabriquer>("glGenFramebuffers")(1, out fbo); F<Deux>("glBindFramebuffer")(0x8D40, fbo); F<Attacher>("glFramebufferTexture2D")(0x8D40, 0x8CE0, 0x0DE1, t, 0);
            if (F<Etat_>("glCheckFramebufferStatus")(0x8D40) != 0x8CD5) throw new NotSupportedException("image");
            glViewport(0, 0, Large, Haut);
        }

        static int Programme()
        {
            int p = F<Creer0>("glCreateProgram")(), ok;
            foreach (var x in new[] { new { G = 0x8B31, T = Sommet }, new { G = 0x8B30, T = Calcul } })
            {
                int s = F<Creer>("glCreateShader")(x.G); F<Source>("glShaderSource")(s, 1, new[] { x.T }, new[] { x.T.Length }); F<Un>("glCompileShader")(s);
                F<Lire>("glGetShaderiv")(s, 0x8B81, out ok); if (ok == 0) throw new NotSupportedException("calcul");
                F<Deux>("glAttachShader")(p, s);
            }
            F<Un>("glLinkProgram")(p); F<Lire>("glGetProgramiv")(p, 0x8B82, out ok); if (ok == 0) throw new NotSupportedException("lien");
            F<Un>("glUseProgram")(p); return p;
        }

        /// <summary>La médiane des meilleurs passages : un ralentissement passager (Windows occupé) ne compte pas.</summary>
        public static double Retenir(List<double> notes) { var l = notes.OrderByDescending(x => x).Take(Math.Max(1, notes.Count / 2)).ToList(); return l[l.Count / 2]; }

        /// <summary>Variation en pourcentage, null si les deux passages ne se comparent pas.</summary>
        public static double? Ecart(Chrono avant, Chrono apres)
        {
            return avant == null || apres == null || avant.Score <= 0 || avant.Charge != apres.Charge || avant.Carte != apres.Carte ? null : (double?)(100 * (apres.Score / avant.Score - 1));
        }

        /// <summary>En dessous de 5 %, l'écart peut venir du hasard.</summary>
        public const double Seuil = 5;

        public static string Phrase(double ecart)
        {
            return Math.Abs(ecart) < Seuil ? L.T("Test graphique : même vitesse qu'avant.", "Graphics test: same speed as before.")
                : L.T("Test graphique : ", "Graphics test: ") + Math.Abs(ecart).ToString("0") + (ecart > 0 ? L.T(" % plus rapide qu'avant.", "% faster than before.") : L.T(" % plus lent qu'avant.", "% slower than before."));
        }

        /// <summary>Refait le test. Une baisse n'est annoncée que si un second passage la confirme.</summary>
        public static double? Comparer(Chrono avant)
        {
            var e = Ecart(avant, Mesurer(avant));
            if (e.HasValue && e.Value <= -Seuil) { Thread.Sleep(10000); var e2 = Ecart(avant, Mesurer(avant)); if (e2.HasValue) e = Math.Max(e.Value, e2.Value); }
            return e;
        }
    }
}
