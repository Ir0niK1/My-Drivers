using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace MesPilotes
{
    /// <summary>
    /// Télécharge les mises à jour suivantes pendant qu'une autre s'installe. Seuls les téléchargements se font à plusieurs :
    /// les installations restent une par une, sinon deux pilotes pourraient se gêner. Un téléchargement raté est refait au moment voulu.
    /// </summary>
    public class Reserve : IDisposable
    {
        public const long Garde = 8L << 30;   // place libre à laisser sur le disque

        class Tache
        {
            public MajPilote Maj; public string Fichier; public volatile bool Prise, Voulue; public long Recu, Total;
            public readonly ManualResetEvent Fini = new ManualResetEvent(false);
        }

        readonly List<Tache> taches;
        readonly Func<MajPilote, Action<long, long>, string> telecharger;
        readonly Func<MajPilote, bool> place;
        readonly List<Thread> fils = new List<Thread>();
        volatile bool annule;

        /// <summary>telecharger rend le chemin du fichier (vide pour Windows Update, qui le garde lui-même) ; place dit s'il reste assez de disque.</summary>
        public Reserve(IEnumerable<MajPilote> paquets, Func<MajPilote, Action<long, long>, string> telecharger, Func<MajPilote, bool> place)
        {
            this.telecharger = telecharger; this.place = place;
            taches = paquets.Where(m => m.Mode != ModeInstall.Logiciel).Select(m => new Tache { Maj = m }).ToList();
            foreach (var t in taches) t.Maj.Telecharge = false;
            // Windows Update refuse d'être bousculé : un seul à la fois de son côté.
            Demarrer(taches.Where(t => t.Maj.Mode == ModeInstall.WindowsUpdate).ToList(), 1);
            Demarrer(taches.Where(t => t.Maj.Mode != ModeInstall.WindowsUpdate).ToList(), 3);
        }

        void Demarrer(List<Tache> liste, int nombre)
        {
            for (int i = 0; i < Math.Min(nombre, liste.Count); i++)
            {
                var f = new Thread(() => { foreach (var t in liste) if (!Stop(t) && place(t.Maj) && Prendre(t)) Faire(t); }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
                f.SetApartmentState(ApartmentState.MTA);
                fils.Add(f); f.Start();
            }
        }

        bool Stop(Tache t) { return annule || (Moteur.Arreter && !t.Voulue); }
        static bool Prendre(Tache t) { lock (t) { if (t.Prise) return false; return t.Prise = true; } }

        void Faire(Tache t)
        {
            try
            {
                t.Fichier = telecharger(t.Maj, (r, total) => { if (Stop(t)) throw new OperationCanceledException(); Interlocked.Exchange(ref t.Recu, r); Interlocked.Exchange(ref t.Total, total); });
                t.Maj.Telecharge = true;
            }
            catch (Exception) { t.Fichier = null; }   // refait au moment de l'installer, où l'erreur sera montrée
            finally { t.Fini.Set(); }
        }

        /// <summary>Le fichier de cette mise à jour : déjà prêt, en route, ou téléchargé maintenant.</summary>
        public string Obtenir(MajPilote m, Action<long, long> avance)
        {
            var t = taches.First(x => x.Maj == m);
            t.Voulue = true;
            if (!Prendre(t))
            {
                while (!t.Fini.WaitOne(300)) avance(Interlocked.Read(ref t.Recu), Interlocked.Read(ref t.Total));
                if (t.Fichier != null) return t.Fichier;
            }
            t.Fichier = telecharger(m, avance); m.Telecharge = true; t.Fini.Set();
            return t.Fichier;
        }

        /// <summary>À appeler avant de toucher au réseau : attend les téléchargements en route.</summary>
        public void Attendre(Action dire)
        {
            foreach (var f in fils) while (!Moteur.Arreter && !f.Join(300)) dire();
        }

        public void Dispose()
        {
            annule = true;
            var fin = DateTime.Now.AddSeconds(10);
            foreach (var f in fils) f.Join(Math.Max(0, (int)(fin - DateTime.Now).TotalMilliseconds));
        }
    }
}
