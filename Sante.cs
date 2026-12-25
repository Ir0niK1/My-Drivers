using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;

namespace MesPilotes
{
    public enum Niveau { Bon, Attention, Grave, Inconnu }

    /// <summary>Un point du bilan de santé, avec ce qu'il faut faire.</summary>
    public class Constat
    {
        public string Titre = "", Texte = "";
        public Niveau Niveau = Niveau.Bon;
        public Outil Outil;
    }

    /// <summary>Bilan de santé du PC : lecture seule, rien n'est réglé ni réparé.</summary>
    public static class Sante
    {
        const string Stockage = @"root\Microsoft\Windows\Storage";
        const int Jours = 30;

        public static List<Constat> Examiner()
        {
            var r = new List<Constat>();
            foreach (var examen in new Action<List<Constat>>[] { Disques, Places, Ecrans, Temperatures, Memoire, Batterie, Marche })
                try { examen(r); } catch (Exception) { }   // un relevé absent n'empêche pas les autres
            return r.OrderBy(c => c.Niveau == Niveau.Grave ? 0 : c.Niveau == Niveau.Attention ? 1 : c.Niveau == Niveau.Bon ? 2 : 3).ToList();
        }

        /// <summary>Phrase pour l'écran principal, vide si tout va bien.</summary>
        public static string Phrase(List<Constat> l)
        {
            int n = l.Count(c => c.Niveau == Niveau.Grave || c.Niveau == Niveau.Attention);
            var grave = l.FirstOrDefault(c => c.Niveau == Niveau.Grave);
            if (grave != null) return "Santé du PC : " + grave.Titre.Substring(0, 1).ToLower() + grave.Titre.Substring(1) + ".";
            return n == 0 ? "" : n == 1 ? "Santé du PC : 1 point à regarder." : "Santé du PC : " + n + " points à regarder.";
        }

        static double Nombre(ManagementBaseObject o, string champ)
        {
            double d; return double.TryParse(Moteur.Txt(o, champ), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : -1;
        }

        // ---------------------------------------------------------------- Disques

        /// <summary>sante : 0 bon, 1 alerte, 2 mauvais (Windows). usure : pourcentage consommé, -1 si inconnu.</summary>
        public static Constat Disque(string nom, int sante, double usure, double erreurs, bool pannePrevue)
        {
            const string sauve = " Copie tes fichiers importants ailleurs dès maintenant, puis fais remplacer le disque.";
            if (sante == 2 || pannePrevue) return new Constat { Titre = "Un disque est en train de lâcher", Texte = nom + " : Windows annonce une panne." + sauve, Niveau = Niveau.Grave };
            if (sante == 1) return new Constat { Titre = "Un disque fatigue", Texte = nom + " : Windows signale un problème." + sauve, Niveau = Niveau.Grave };
            if (usure >= 90) return new Constat { Titre = "Un disque est très usé", Texte = nom + " : " + usure.ToString("0") + " % de sa durée de vie est consommée." + sauve, Niveau = Niveau.Attention };
            if (erreurs > 0) return new Constat { Titre = "Un disque a eu des erreurs", Texte = nom + " : " + erreurs.ToString("0") + " erreur(s) de lecture ou d'écriture non réparée(s). Garde une copie de tes fichiers importants.", Niveau = Niveau.Attention };
            if (sante != 0) return new Constat { Titre = "Disque non vérifié", Texte = nom + " : ce disque ne donne pas son état à Windows.", Niveau = Niveau.Inconnu };
            return new Constat { Titre = "Disque en bon état", Texte = nom + (usure >= 0 ? " : " + usure.ToString("0") + " % d'usure." : " : rien à signaler.") };
        }

        static void Disques(List<Constat> r)
        {
            var releves = Moteur.Wmi(Stockage, "SELECT * FROM MSFT_StorageReliabilityCounter").GroupBy(o => Moteur.Txt(o, "DeviceId")).ToDictionary(g => g.Key, g => g.First());
            var disques = Moteur.Wmi(Stockage, "SELECT * FROM MSFT_PhysicalDisk");
            foreach (var d in disques)
            {
                ManagementBaseObject c; double usure = -1, erreurs = 0;
                if (releves.TryGetValue(Moteur.Txt(d, "DeviceId"), out c))
                {
                    if (Moteur.Txt(d, "MediaType") == "4") usure = Nombre(c, "Wear");   // l'usure n'a de sens que pour un SSD
                    erreurs = Math.Max(0, Nombre(c, "ReadErrorsUncorrected")) + Math.Max(0, Nombre(c, "WriteErrorsUncorrected"));
                }
                r.Add(Disque(Moteur.Txt(d, "FriendlyName"), (int)Nombre(d, "HealthStatus"), usure, erreurs, false));
            }
            // Les disques SATA annoncent aussi leur panne ici, sans donner leur nom.
            if (!r.Any(c => c.Niveau == Niveau.Grave) && Moteur.Wmi(@"root\wmi", "SELECT * FROM MSStorageDriver_FailurePredictStatus").Any(o => Moteur.Txt(o, "PredictFailure") == "True"))
                r.Add(Disque("Un des disques du PC", 0, -1, 0, true));
        }

        public static Constat Place(string lettre, long libre, long total, bool systeme)
        {
            string t = lettre + " " + Moteur.Octets(libre) + " libres sur " + Moteur.Octets(total) + ".";
            const long Go = 1L << 30;
            var menage = new Outil { Bouton = "Faire de la place", Programme = "explorer.exe", Arguments = "ms-settings:storagesense" };
            if (systeme && libre < 5 * Go) return new Constat { Titre = "Le disque de Windows est plein", Texte = t + " Le PC peut ramer et les mises à jour échouer.", Niveau = Niveau.Grave, Outil = menage };
            if (systeme && (libre < 20 * Go || libre < total / 10)) return new Constat { Titre = "Le disque de Windows est presque plein", Texte = t + " Garde au moins 10 % de libre pour qu'il reste rapide.", Niveau = Niveau.Attention, Outil = menage };
            if (!systeme && libre < total / 20) return new Constat { Titre = "Un disque est presque plein", Texte = t, Niveau = Niveau.Attention, Outil = menage };
            return new Constat { Titre = "Assez de place", Texte = t };
        }

        static void Places(List<Constat> r)
        {
            string windows = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady && d.TotalSize > 1L << 30))
                r.Add(Place(d.Name.TrimEnd('\\'), d.AvailableFreeSpace, d.TotalSize, d.Name.Equals(windows, StringComparison.OrdinalIgnoreCase)));
        }

        // ---------------------------------------------------------------- Écrans bleus et coupures

        /// <summary>Ce que veut dire un code d'écran bleu, en une phrase.</summary>
        public static string Explication(string code)
        {
            uint c; var m = Regex.Match(code ?? "", "0x([0-9a-f]{1,8})", RegexOptions.IgnoreCase);
            if (!m.Success || !uint.TryParse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out c)) return "";
            switch (c & 0x0FFFFFFF)
            {
                case 0x116: case 0x117: case 0x119: case 0x113: case 0x10E: return "Le pilote de la carte graphique est en cause, ou la carte elle-même.";
                case 0x9F: case 0xD1: case 0xC4: case 0xD8: case 0xCE: case 0x133: case 0x1D3: return "Un pilote est sans doute en cause.";
                case 0x1A: case 0x50: case 0x4E: case 0x2E: case 0x109: return "La mémoire est peut-être en cause. Windows sait la tester : cherche « Diagnostic de mémoire » dans le menu Démarrer.";
                case 0x7A: case 0x77: case 0x7B: case 0xF4: case 0x154: case 0x24: return "Un disque est peut-être en cause. Garde une copie de tes fichiers importants.";
                case 0x124: case 0x101: case 0x9C: return "Un composant est peut-être en cause : surchauffe, alimentation, overclocking ou processeur.";
                default: return "La cause n'est pas évidente : si ça recommence, demande de l'aide avec le bouton « Aide ».";
            }
        }

        public static Constat Plantages(List<string> codes, DateTime? dernier, int coupures)
        {
            if (codes.Count > 0)
                return new Constat
                {
                    Titre = codes.Count == 1 ? "1 écran bleu récent" : codes.Count + " écrans bleus récents", Niveau = codes.Count > 2 ? Niveau.Grave : Niveau.Attention,
                    Texte = (dernier.HasValue ? "Le dernier date du " + dernier.Value.ToString("dd/MM/yyyy") + ". " : "") + Explication(codes[0]) + (codes[0] == "" ? "" : " (code " + codes[0] + ")")
                };
            if (coupures > 1) return new Constat { Titre = coupures + " arrêts brutaux récents", Texte = "Le PC s'est éteint sans prévenir en " + Jours + " jours : coupure de courant, bouton maintenu, surchauffe ou alimentation.", Niveau = Niveau.Attention };
            return new Constat { Titre = "Aucun écran bleu", Texte = "Rien depuis " + Jours + " jours dans le journal de Windows." };
        }

        static List<KeyValuePair<DateTime?, string>> Evenements(string source, int numero)
        {
            var r = new List<KeyValuePair<DateTime?, string>>();
            string q = "*[System[Provider[@Name='" + source + "'] and (EventID=" + numero + ") and TimeCreated[timediff(@SystemTime) <= " + Jours * 86400000L + "]]]";
            using (var l = new EventLogReader(new EventLogQuery("System", PathType.LogName, q) { ReverseDirection = true }))
                for (var e = l.ReadEvent(); e != null; e = l.ReadEvent())
                    using (e) r.Add(new KeyValuePair<DateTime?, string>(e.TimeCreated, e.Properties.Count > 0 ? Convert.ToString(e.Properties[0].Value) : ""));
            return r;
        }

        static void Ecrans(List<Constat> r)
        {
            try
            {
                var bleus = Evenements("Microsoft-Windows-WER-SystemErrorReporting", 1001);
                int coupures = Evenements("Microsoft-Windows-Kernel-Power", 41).Count - bleus.Count;
                r.Add(Plantages(bleus.Select(b => Regex.Match(b.Value, "0x[0-9a-f]{1,8}", RegexOptions.IgnoreCase).Value).ToList(), bleus.Count == 0 ? null : bleus[0].Key, coupures));
            }
            catch (Exception) { r.Add(new Constat { Titre = "Écrans bleus non vérifiés", Texte = "Le journal de Windows est illisible.", Niveau = Niveau.Inconnu }); }
        }

        // ---------------------------------------------------------------- Températures

        public static Constat Chaleur(string quoi, double degres, double limite)
        {
            string t = quoi + " : " + degres.ToString("0") + " °C.";
            return degres >= limite ? new Constat { Titre = "Ça chauffe", Texte = t + " Dépoussière le PC et dégage ses aérations.", Niveau = Niveau.Attention } : new Constat { Titre = "Température normale", Texte = t };
        }

        static void Temperatures(List<Constat> r)
        {
            var noms = Moteur.Wmi(Stockage, "SELECT DeviceId, FriendlyName FROM MSFT_PhysicalDisk").GroupBy(o => Moteur.Txt(o, "DeviceId")).ToDictionary(g => g.Key, g => Moteur.Txt(g.First(), "FriendlyName"));
            foreach (var o in Moteur.Wmi(Stockage, "SELECT * FROM MSFT_StorageReliabilityCounter"))
            {
                double t = Nombre(o, "Temperature"); string nom;
                if (t > 10 && t < 120 && noms.TryGetValue(Moteur.Txt(o, "DeviceId"), out nom)) r.Add(Chaleur("Disque " + nom, t, 70));
            }
            string smi = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvidia-smi.exe");
            if (File.Exists(smi))
            {
                int code; double t;
                string s = Logiciels.Lire(smi, "--query-gpu=temperature.gpu --format=csv,noheader", 1, out code).Trim().Split('\n')[0];
                if (code == 0 && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out t)) r.Add(Chaleur("Carte graphique", t, 87));
            }
            r.Add(new Constat { Titre = "Température du processeur non lue", Texte = "Windows ne la donne pas aux applications. Le BIOS ou l'outil de ta carte mère l'affiche.", Niveau = Niveau.Inconnu });
        }

        // ---------------------------------------------------------------- Mémoire, batterie, durée de marche

        public static Constat Ram(double totalKo, double libreKo)
        {
            double go = totalKo / 1048576; int pris = (int)Math.Round(100 - 100 * libreKo / totalKo);
            string t = pris + " % utilisés sur " + go.ToString("0") + " Go.";
            if (go < 7) return new Constat { Titre = "Peu de mémoire", Texte = t + " Avec moins de 8 Go, Windows rame vite. En ajouter aide souvent plus que tout le reste.", Niveau = Niveau.Attention };
            if (pris >= 90) return new Constat { Titre = "Mémoire presque pleine", Texte = t + " Ferme les logiciels et les onglets dont tu ne te sers pas.", Niveau = Niveau.Attention };
            return new Constat { Titre = "Mémoire suffisante", Texte = t };
        }

        static void Memoire(List<Constat> r)
        {
            foreach (var o in Moteur.Wmi("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem"))
                if (Nombre(o, "TotalVisibleMemorySize") > 0) r.Add(Ram(Nombre(o, "TotalVisibleMemorySize"), Nombre(o, "FreePhysicalMemory")));
        }

        public static Constat Pile(double neuve, double pleine)
        {
            int p = (int)Math.Min(100, Math.Round(100 * pleine / neuve));
            return p < 60 ? new Constat { Titre = "Batterie usée", Texte = "Elle ne garde plus que " + p + " % de sa capacité d'origine. La remplacer rendra de l'autonomie.", Niveau = Niveau.Attention }
                : new Constat { Titre = "Batterie en bon état", Texte = "Elle garde " + p + " % de sa capacité d'origine." };
        }

        static void Batterie(List<Constat> r)
        {
            var neuve = Moteur.Wmi(@"root\wmi", "SELECT DesignedCapacity FROM BatteryStaticData").Select(o => Nombre(o, "DesignedCapacity")).FirstOrDefault();
            var pleine = Moteur.Wmi(@"root\wmi", "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity").Select(o => Nombre(o, "FullChargedCapacity")).FirstOrDefault();
            if (neuve > 0 && pleine > 0) r.Add(Pile(neuve, pleine));
        }

        /// <summary>Dernier vrai démarrage de Windows.</summary>
        public static DateTime Demarrage()
        {
            foreach (var o in Moteur.Wmi("SELECT LastBootUpTime FROM Win32_OperatingSystem"))
                try { return ManagementDateTimeConverter.ToDateTime(Moteur.Txt(o, "LastBootUpTime")); } catch (Exception) { }
            return DateTime.MinValue;
        }

        static void Marche(List<Constat> r)
        {
            var d = Demarrage(); if (d == DateTime.MinValue) return;
            int j = (int)(DateTime.Now - d).TotalDays;
            if (j >= 14) r.Add(new Constat { Titre = "Pas redémarré depuis " + j + " jours", Texte = "Choisis « Redémarrer » dans le menu Démarrer. Éteindre ne suffit pas toujours à repartir de zéro.", Niveau = Niveau.Attention });
        }
    }
}
