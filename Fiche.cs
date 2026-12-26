using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MesPilotes
{
    /// <summary>La fiche du PC, à copier pour demander de l'aide ou le revendre. Sans numéro de série, nom de personne ni nom du PC.</summary>
    public static class Fiche
    {
        public class Ligne { public string Icone = "", Quoi = "", Valeur = ""; }   // Icone : la catégorie, en français

        static readonly string[] Ordre = { "Processeur", "Carte graphique", "Mémoire", "Carte mère", "BIOS", "Disque", "Réseau", "Son" };

        /// <summary>« 21 » et « 34 » sont les codes DDR3/DDR4/DDR5 de la norme SMBIOS.</summary>
        public static string TypeMemoire(string code) { return code == "24" ? "DDR3" : code == "26" ? "DDR4" : code == "34" ? "DDR5" : code == "30" ? "LPDDR4" : code == "35" ? "LPDDR5" : ""; }

        public static string Net(string s) { return System.Text.RegularExpressions.Regex.Replace(s.Replace("(R)", "").Replace("(TM)", "").Replace("(tm)", ""), @"\s+", " ").Trim(); }

        public static List<Ligne> Lignes(Analyse a, List<string> ecrans, string memoire, string video)
        {
            var r = new List<Ligne>();
            foreach (string cat in Ordre)
                foreach (var c in a.Composants.Where(c => c.Categorie == cat && c.Etat != Etat.Probleme && !Aide.EstPersonnel(c)).GroupBy(c => c.Nom).Select(g => new { C = g.First(), N = g.Count() }))
                {
                    string v = Net(c.C.Nom) + (c.N > 1 ? " × " + c.N : "");
                    if (cat == "BIOS") v = "Version " + c.C.Version + (c.C.Date.HasValue ? L.T(" du ", " from ") + L.Jour(c.C.Date.Value) : "");
                    else if (cat == "Mémoire" && memoire != "") v += ", " + memoire;
                    else if (cat == "Carte graphique" && video != "" && a.Composants.Count(x => x.Categorie == cat) == 1) v += ", " + video;
                    r.Add(new Ligne { Icone = cat, Quoi = L.Nom(cat), Valeur = v });
                }
            foreach (string e in ecrans) r.Add(new Ligne { Icone = "Écran", Quoi = L.T("Écran", "Screen"), Valeur = e });
            r.Add(new Ligne { Icone = "Windows", Quoi = "Windows", Valeur = a.Windows.Replace("Microsoft ", "") });
            return r;
        }

        public static List<Ligne> Lire(Analyse a)
        {
            string type = Moteur.Wmi("SELECT SMBIOSMemoryType FROM Win32_PhysicalMemory").Select(o => TypeMemoire(Moteur.Txt(o, "SMBIOSMemoryType"))).FirstOrDefault(t => t != "") ?? "";
            return Lignes(a, Screen.AllScreens.Select(s => Reglages.Resume(s.DeviceName)).Where(s => s != "").ToList(), type, Video(a));
        }

        /// <summary>Mémoire de la carte graphique : WMI s'arrête à 4 Go, le registre donne la vraie valeur.</summary>
        static string Video(Analyse a)
        {
            var g = a.Pilotes.FirstOrDefault(p => p.Classe.Equals("DISPLAY", StringComparison.OrdinalIgnoreCase)); if (g == null) return "";
            try
            {
                using (var e = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + g.DeviceId))
                using (var c = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + e.GetValue("Driver")))
                { long n = Convert.ToInt64(c.GetValue("HardwareInformation.qwMemorySize", 0L)); return n >= 1L << 30 ? Moteur.Octets(n) : ""; }
            }
            catch (Exception) { return ""; }
        }

        public static string Texte(Analyse a, List<Ligne> l)
        {
            var s = new StringBuilder(); s.AppendLine(a.Ordinateur); s.AppendLine();
            foreach (var x in l) s.AppendLine(x.Quoi + L.T(" : ", ": ") + x.Valeur);
            return s.ToString();
        }
    }
}
