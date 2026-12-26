using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MesPilotes
{
    /// <summary>Un pilote rangé dans la réserve de Windows, utilisé ou non.</summary>
    public class PiloteRange
    {
        public string Inf = "", Origine = "", Fournisseur = "", Classe = "", Version = ""; public DateTime Date; public long Taille; public bool Extension;
    }

    /// <summary>
    /// Windows garde toutes les anciennes versions des pilotes (environ 1 Go chacune pour une carte graphique).
    /// On retire celles qui ne servent plus, en gardant toujours la version utilisée et celle d'avant.
    /// </summary>
    public static class Menage
    {
        static string Pnputil { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "pnputil.exe"); } }

        /// <summary>Lit « pnputil /enum-drivers ». Les étiquettes changent avec la langue : seul l'ordre des lignes et la forme des valeurs comptent.</summary>
        public static List<PiloteRange> Decoder(string texte)
        {
            var r = new List<PiloteRange>(); PiloteRange p = null; int rang = 0;
            foreach (string brut in texte.Split('\n'))
            {
                int i = brut.IndexOf(':'); if (i < 0) continue;
                string v = brut.Substring(i + 1).Trim();
                if (Regex.IsMatch(v, @"^oem\d+\.inf$", RegexOptions.IgnoreCase)) { p = new PiloteRange { Inf = v.ToLowerInvariant() }; r.Add(p); rang = 0; continue; }
                if (p == null) continue;
                rang++;
                if (rang == 1) p.Origine = v.ToLowerInvariant(); else if (rang == 2) p.Fournisseur = v; else if (rang == 3) p.Classe = v;
                else
                {
                    var m = Regex.Match(v, @"^(\d\d/\d\d/\d{4}) (\d+(\.\d+)+)$");
                    if (m.Success) { DateTime.TryParseExact(m.Groups[1].Value, "MM/dd/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out p.Date); p.Version = m.Groups[2].Value; }
                    else if (rang > 4 && Regex.IsMatch(v, @"^\{[0-9a-fA-F\-]{36}\}$")) p.Extension = true;   // second numéro : ce pilote en complète un autre
                }
            }
            return r;
        }

        /// <summary>
        /// Les versions qui ne servent plus. Restent toujours : ce qu'un appareil utilise (même débranché), la version la plus récente et celle juste avant.
        /// Les extensions, micrologiciels et imprimantes ne sont pas touchés : rien ne dit de façon sûre s'ils servent encore.
        /// </summary>
        public static List<PiloteRange> Superflus(List<PiloteRange> tous, HashSet<string> utilises)
        {
            var r = new List<PiloteRange>();
            foreach (var g in tous.Where(p => p.Origine != "" && p.Version != "" && !p.Extension && !Regex.IsMatch(p.Classe, "printer|firmware|extension|imprimante|micrologiciel", RegexOptions.IgnoreCase))
                .GroupBy(p => p.Origine + "|" + p.Fournisseur + "|" + p.Classe, StringComparer.OrdinalIgnoreCase))
            {
                var l = g.OrderByDescending(p => p.Date).ThenByDescending(p => p.Version, Comparer<string>.Create(Fabricants.Comparer)).ToList();
                int actuel = l.FindIndex(p => utilises.Contains(p.Inf));
                if (actuel < 0) continue;   // aucun appareil connu : on ne juge pas
                r.AddRange(l.Skip(actuel + 2).Where(p => !utilises.Contains(p.Inf)));
            }
            return r;
        }

        /// <summary>Les pilotes liés à un appareil, branché ou non.</summary>
        static HashSet<string> Utilises()
        {
            var r = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var classes = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class"))
                foreach (string c in classes.GetSubKeyNames())
                    using (var classe = classes.OpenSubKey(c))
                        foreach (string n in classe.GetSubKeyNames().Where(n => Regex.IsMatch(n, @"^\d{4}$")))
                            using (var k = classe.OpenSubKey(n)) r.Add(Convert.ToString(k.GetValue("InfPath")));
            return r;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetupGetInfDriverStoreLocationW(string inf, IntPtr plateforme, string langue, StringBuilder chemin, int taille, out int voulu);

        static long Poids(string inf)
        {
            var s = new StringBuilder(1024); int n;
            if (!SetupGetInfDriverStoreLocationW(inf, IntPtr.Zero, null, s, s.Capacity, out n)) return 0;
            try { return new DirectoryInfo(Path.GetDirectoryName(s.ToString())).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); } catch (Exception) { return 0; }
        }

        /// <summary>Lecture seule.</summary>
        public static List<PiloteRange> Chercher()
        {
            int code; string t = Logiciels.Lire(Pnputil, "/enum-drivers", 2, out code);
            if (code != 0) return new List<PiloteRange>();
            var l = Superflus(Decoder(t), Utilises());
            foreach (var p in l) p.Taille = Poids(p.Inf);
            return l;
        }

        public static Constat Bilan(List<PiloteRange> l)
        {
            long total = l.Sum(p => p.Taille);
            if (total < 200L << 20) return null;   // trop peu pour en parler
            return new Constat
            {
                Titre = L.T("Anciens pilotes à nettoyer", "Older drivers to clean up"), Geste = Geste.Menage, Valeur = l.Count.ToString(),
                Texte = Moteur.Octets(total) + L.T(" à récupérer. La version utilisée et celle d'avant sont gardées.", " to get back. The version in use and the one before are kept.")
            };
        }

        /// <summary>Retire les versions superflues, relues juste avant. Windows refuse lui-même de retirer un pilote utilisé. Rend la place récupérée.</summary>
        public static long Nettoyer(Action<int, int> avance)
        {
            var l = Chercher(); long rendu = 0; int retires = 0;
            for (int i = 0; i < l.Count; i++)
            {
                avance(i, l.Count);
                if (!Regex.IsMatch(l[i].Inf, @"^oem\d+\.inf$")) continue;
                int code = Fabricants.Lancer(Pnputil, "/delete-driver " + l[i].Inf, false, 5);   // sans /force ni /uninstall
                if (code == 0 || code == 3010) { rendu += l[i].Taille; retires++; }
            }
            if (retires > 0) Historique.Noter(new Evenement { Nom = L.T("Anciens pilotes", "Older drivers"), Ok = true, Resultat = retires + L.T(" retiré(s), ", " removed, ") + Moteur.Octets(rendu) + L.T(" récupérés", " freed") });
            return rendu;
        }
    }
}
