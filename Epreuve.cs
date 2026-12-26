using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace MesPilotes
{
    public class AppareilVu { public string Id = "", Nom = "", Classe = ""; public int Code; public List<string> Ids = new List<string>(); }

    /// <summary>Ce qui marchait dans le PC à un instant donné.</summary>
    public class Cliche
    {
        public string Date = "";
        public bool Son, Wifi, Cable;
        public List<AppareilVu> Appareils = new List<AppareilVu>();
        public Chrono Course;                                   // vitesse de la carte graphique, si son pilote allait changer
        public string Verdict = "";                             // ce que dit le test refait après
        public List<string> Sauvegardes = new List<string>();   // copies d'anciens pilotes déjà là avant l'installation
    }

    /// <summary>Quelque chose qui marchait avant et ne répond plus.</summary>
    public class Souci { public string Texte = ""; public List<string> Ids = new List<string>(); }

    /// <summary>Vérifie après une installation que le son, l'écran, le réseau et le Bluetooth répondent encore.</summary>
    public static class Epreuve
    {
        static readonly string[] Classes = { "MEDIA", "NET", "BLUETOOTH", "DISPLAY" };
        static string Fichier { get { return Path.Combine(Dossiers.Racine, "epreuve.json"); } }

        static bool SansFil(string nom) { return Regex.IsMatch(nom ?? "", @"wi-?fi|wireless|802\.11|wlan", RegexOptions.IgnoreCase); }

        public static Cliche Photographier()
        {
            var c = new Cliche { Date = DateTime.Now.ToString("o"), Sauvegardes = Retour.Lire().Select(s => s.Id).ToList() };
            foreach (var o in Moteur.Wmi("SELECT DeviceID, Name, PNPClass, ConfigManagerErrorCode, HardwareID FROM Win32_PnPEntity"))
            {
                string id = Moteur.Txt(o, "DeviceID"), classe = Moteur.Txt(o, "PNPClass").ToUpperInvariant(); int code;
                if (!Classes.Contains(classe) || !Regex.IsMatch(id, @"^(PCI|USB|HDAUDIO|INTELAUDIO)\\", RegexOptions.IgnoreCase)) continue;
                int.TryParse(Moteur.Txt(o, "ConfigManagerErrorCode"), out code);
                c.Appareils.Add(new AppareilVu { Id = id, Nom = Moteur.Txt(o, "Name"), Classe = classe, Code = code, Ids = Moteur.Liste(o, "HardwareID").ToList() });
            }
            try
            {
                foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0))
                    if (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) c.Wifi = true;
                    else if (n.NetworkInterfaceType == NetworkInterfaceType.Ethernet) c.Cable = true;
            }
            catch (NetworkInformationException) { }
            c.Son = SortieAudio();
            return c;
        }

        /// <summary>Vrai si Windows a au moins une sortie de son active.</summary>
        static bool SortieAudio()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render"))
                    foreach (string n in k.GetSubKeyNames())
                        using (var s = k.OpenSubKey(n)) if (s != null && Convert.ToString(s.GetValue("DeviceState")) == "1") return true;
            }
            catch (Exception) { }
            return false;
        }

        static string Nom(AppareilVu a)
        {
            return a.Classe == "MEDIA" ? L.T("Le son", "Sound") : a.Classe == "BLUETOOTH" ? L.T("Le Bluetooth", "Bluetooth") : a.Classe == "DISPLAY" ? L.T("La carte graphique", "The graphics card") : SansFil(a.Nom) ? L.T("Le Wi-Fi", "Wi-Fi") : L.T("Le réseau par câble", "Wired network");
        }

        public static List<Souci> Comparer(Cliche avant, Cliche apres)
        {
            var r = new List<Souci>();
            foreach (var a in avant.Appareils.Where(a => a.Code == 0))
            {
                var b = apres.Appareils.FirstOrDefault(x => x.Id.Equals(a.Id, StringComparison.OrdinalIgnoreCase));
                bool perdu = b == null ? a.Classe == "BLUETOOTH" || !a.Id.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)   // une clé ou un casque USB a pu être débranché
                    : b.Code != 14 && Moteur.EstUnePanne(b.Code);
                if (perdu) r.Add(new Souci { Texte = Nom(a) + L.T(" ne répond plus (", " no longer responds (") + a.Nom + ").", Ids = a.Ids });
            }
            Func<string, List<string>> ids = c => avant.Appareils.Where(a => a.Classe == c).SelectMany(a => a.Ids).ToList();
            Func<string, bool> dit = debut => r.Any(s => s.Texte.StartsWith(debut));
            if (avant.Son && !apres.Son && !dit(L.T("Le son", "Sound"))) r.Add(new Souci { Texte = L.T("Windows ne trouve plus de sortie de son.", "Windows can't find a sound output any more."), Ids = ids("MEDIA") });
            if ((avant.Wifi || avant.Cable) && !apres.Wifi && !apres.Cable && !dit(L.T("Le Wi-Fi", "Wi-Fi")) && !dit(L.T("Le réseau", "Wired")))
                r.Add(new Souci { Texte = L.T("La connexion au réseau est perdue.", "The network connection is lost."), Ids = ids("NET") });
            return r;
        }

        /// <summary>Le Wi-Fi et le son mettent quelques secondes à revenir : on laisse 45 secondes avant de conclure.</summary>
        public static List<Souci> Tester(Cliche avant)
        {
            for (int i = 0; ; i++)
            {
                var s = Comparer(avant, Photographier());
                if (s.Count == 0) return Chronometrer(avant);
                if (i >= 9) return s;
                Thread.Sleep(5000);
            }
        }

        /// <summary>Refait le test de la carte graphique : nettement plus lente, c'est un souci comme un autre.</summary>
        static List<Souci> Chronometrer(Cliche avant)
        {
            var r = new List<Souci>(); if (avant.Course == null) return r;
            var e = Course.Comparer(avant.Course); if (!e.HasValue) return r;
            avant.Verdict = Course.Phrase(e.Value);
            if (e.Value <= -Course.Seuil) r.Add(new Souci { Texte = avant.Verdict, Ids = avant.Appareils.Where(a => a.Classe == "DISPLAY").SelectMany(a => a.Ids).ToList() });
            return r;
        }

        public static string Bilan(Cliche c)
        {
            var l = new List<string>();
            if (c.Son) l.Add(L.T("le son", "sound")); if (c.Wifi || c.Cable) l.Add(L.T("le réseau", "network"));
            if (c.Appareils.Any(a => a.Code == 0 && a.Classe == "BLUETOOTH")) l.Add(L.T("le Bluetooth", "Bluetooth"));
            if (l.Count == 0) return c.Verdict;
            string s = l.Count == 1 ? l[0] : string.Join(", ", l.Take(l.Count - 1)) + L.T(" et ", " and ") + l.Last();
            return L.T("Vérifié : ", "Checked: ") + s + (l.Count == 1 ? L.T(" répond toujours.", " still responds.") : L.T(" répondent toujours.", " still respond.")) + (c.Verdict == "" ? "" : " " + c.Verdict);
        }

        /// <summary>Les anciens pilotes de cette installation qui peuvent réparer ces soucis.</summary>
        public static List<Sauvegarde> Remedes(Cliche avant, List<Souci> soucis, List<Sauvegarde> journal)
        {
            var ids = new HashSet<string>(soucis.SelectMany(s => s.Ids), StringComparer.OrdinalIgnoreCase);
            return journal.Where(s => !s.Remis && !avant.Sauvegardes.Contains(s.Id) && s.Appareils.Any(a => ids.Contains(a.HardwareId))).ToList();
        }

        // ---------------------------------------------------------------- Après un redémarrage

        public static void Garder(Cliche c)
        {
            Dossiers.Preparer(); File.WriteAllText(Fichier, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(c), new UTF8Encoding(false));
        }

        /// <summary>L'état d'avant, si une installation attendait un redémarrage qui a eu lieu. Null sinon. Ne sert qu'une fois.</summary>
        public static Cliche EnAttente()
        {
            try
            {
                if (!File.Exists(Fichier)) return null;
                var c = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Cliche>(File.ReadAllText(Fichier, Encoding.UTF8));
                if (Sante.Demarrage() < DateTime.Parse(c.Date, null, System.Globalization.DateTimeStyles.RoundtripKind)) return null;
                File.Delete(Fichier);
                return c;
            }
            catch (Exception) { return null; }
        }
    }
}
