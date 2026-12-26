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
    public enum Geste { Aucun, Menage, Propre }

    /// <summary>Un point du bilan de santé, avec ce qu'il faut faire.</summary>
    public class Constat
    {
        public string Titre = "", Texte = "", Valeur = "";   // Valeur : ce que montre le cadran
        public double Jauge = -1;                               // de 0 à 1, -1 sans mesure
        public Niveau Niveau = Niveau.Bon;
        public Outil Outil;
        public Geste Geste;                                     // ce que My Drivers peut faire lui-même, sur un clic
        public Sauvegarde Ancien;                               // ancien pilote à remettre
    }

    /// <summary>Bilan de santé du PC : lecture seule, rien n'est réglé ni réparé.</summary>
    public static class Sante
    {
        const string Stockage = @"root\Microsoft\Windows\Storage";
        const int Jours = 30;

        public static List<Constat> Examiner()
        {
            var r = new List<Constat>();
            foreach (var examen in new Action<List<Constat>>[] { Disques, Places, Ecrans, Temperatures, Memoire, l => l.AddRange(Reglages.Ecrans()), Batterie, Marche })
                try { examen(r); } catch (Exception) { }   // un relevé absent n'empêche pas les autres
            return Ranger(r);
        }

        public static List<Constat> Ranger(IEnumerable<Constat> l) { return l.OrderBy(c => c.Niveau == Niveau.Grave ? 0 : c.Niveau == Niveau.Attention ? 1 : c.Geste != Geste.Aucun ? 2 : c.Niveau == Niveau.Bon ? 3 : 4).ToList(); }

        /// <summary>Ajoute ce qui dépend du reste de l'analyse : BIOS, mémoire, pilote en cause, anciens pilotes. Se refait après la recherche des mises à jour.</summary>
        public static void Completer(Analyse a)
        {
            var r = new List<Constat>(a.Releve);
            r.AddRange(Reglages.Examiner(a));
            try { var c = Enquete.Dire(a.Plantage, a, Retour.Lire()); if (c != null) r.Add(c); } catch (Exception) { }
            var m = Menage.Bilan(a.Superflus); if (m != null) r.Add(m);
            a.Sante = Ranger(r);
        }

        /// <summary>Phrase pour l'écran principal, vide si tout va bien.</summary>
        public static string Phrase(List<Constat> l)
        {
            int n = l.Count(c => c.Niveau == Niveau.Grave || c.Niveau == Niveau.Attention);
            var grave = l.FirstOrDefault(c => c.Niveau == Niveau.Grave);
            if (grave != null) return L.T("Santé du PC : ", "PC health: ") + grave.Titre.Substring(0, 1).ToLower() + grave.Titre.Substring(1) + ".";
            return n == 0 ? "" : n == 1 ? L.T("Santé du PC : 1 point à regarder.", "PC health: 1 thing to look at.") : L.T("Santé du PC : ", "PC health: ") + n + L.T(" points à regarder.", " things to look at.");
        }

        static double Nombre(ManagementBaseObject o, string champ)
        {
            double d; return double.TryParse(Moteur.Txt(o, champ), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : -1;
        }

        // ---------------------------------------------------------------- Disques

        /// <summary>sante : 0 bon, 1 alerte, 2 mauvais (Windows). usure : pourcentage consommé, -1 si inconnu.</summary>
        public static Constat Disque(string nom, int sante, double usure, double erreurs, bool pannePrevue)
        {
            string sauve = L.T(" Copie tes fichiers importants ailleurs dès maintenant, puis fais remplacer le disque.", " Copy your important files elsewhere now, then have the drive replaced.");
            if (sante == 2 || pannePrevue) return new Constat { Titre = L.T("Un disque est en train de lâcher", "A drive is failing"), Texte = nom + L.T(" : Windows annonce une panne.", ": Windows predicts a failure.") + sauve, Niveau = Niveau.Grave };
            if (sante == 1) return new Constat { Titre = L.T("Un disque fatigue", "A drive is wearing out"), Texte = nom + L.T(" : Windows signale un problème.", ": Windows reports a problem.") + sauve, Niveau = Niveau.Grave };
            if (usure >= 90) return new Constat { Titre = L.T("Un disque est très usé", "A drive is heavily worn"), Texte = nom + L.T(" : ", ": ") + usure.ToString("0") + L.T(" % de sa durée de vie est consommée.", "% of its life is used up.") + sauve, Niveau = Niveau.Attention };
            if (erreurs > 0) return new Constat { Titre = L.T("Un disque a eu des erreurs", "A drive had errors"), Texte = nom + L.T(" : ", ": ") + erreurs.ToString("0") + L.T(" erreur(s) de lecture ou d'écriture non réparée(s). Garde une copie de tes fichiers importants.", " uncorrected read or write error(s). Keep a copy of your important files."), Niveau = Niveau.Attention };
            if (sante != 0) return new Constat { Titre = L.T("Disque non vérifié", "Drive not checked"), Texte = nom + L.T(" : ce disque ne donne pas son état à Windows.", ": this drive doesn't report its condition to Windows."), Niveau = Niveau.Inconnu };
            return new Constat { Titre = L.T("Disque en bon état", "Drive in good condition"), Texte = nom + (usure >= 0 ? " : " + usure.ToString("0") + L.T(" % d'usure.", "% worn.") : L.T(" : rien à signaler.", ": nothing to report.")) };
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
                r.Add(Disque(L.T("Un des disques du PC", "One of the PC's drives"), 0, -1, 0, true));
        }

        static Constat Mesure(Constat c, double jauge, string valeur) { c.Jauge = jauge; c.Valeur = valeur; return c; }

        public static Constat Place(string lettre, long libre, long total, bool systeme)
        {
            double pris = 1 - (double)libre / total;
            return Mesure(Place_(lettre, libre, total, systeme), pris, (pris * 100).ToString("0") + " %");
        }

        static Constat Place_(string lettre, long libre, long total, bool systeme)
        {
            string t = lettre + " " + Moteur.Octets(libre) + L.T(" libres sur ", " free of ") + Moteur.Octets(total) + ".";
            const long Go = 1L << 30;
            var menage = new Outil { Bouton = L.T("Faire de la place", "Free up space"), Programme = "explorer.exe", Arguments = "ms-settings:storagesense" };
            if (systeme && libre < 5 * Go) return new Constat { Titre = L.T("Le disque de Windows est plein", "The Windows drive is full"), Texte = t + L.T(" Le PC peut ramer et les mises à jour échouer.", " The PC may slow down and updates may fail."), Niveau = Niveau.Grave, Outil = menage };
            if (systeme && (libre < 20 * Go || libre < total / 10)) return new Constat { Titre = L.T("Le disque de Windows est presque plein", "The Windows drive is almost full"), Texte = t + L.T(" Garde au moins 10 % de libre pour qu'il reste rapide.", " Keep at least 10% free so it stays fast."), Niveau = Niveau.Attention, Outil = menage };
            if (!systeme && libre < total / 20) return new Constat { Titre = L.T("Un disque est presque plein", "A drive is almost full"), Texte = t, Niveau = Niveau.Attention, Outil = menage };
            return new Constat { Titre = L.T("Assez de place", "Enough space"), Texte = t };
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
                case 0x116: case 0x117: case 0x119: case 0x113: case 0x10E: return L.T("Le pilote de la carte graphique est en cause, ou la carte elle-même.", "The graphics driver is to blame, or the card itself.");
                case 0x9F: case 0xD1: case 0xC4: case 0xD8: case 0xCE: case 0x133: case 0x1D3: return L.T("Un pilote est sans doute en cause.", "A driver is probably to blame.");
                case 0x1A: case 0x50: case 0x4E: case 0x2E: case 0x109: return L.T("La mémoire est peut-être en cause. Windows sait la tester : cherche « Diagnostic de mémoire » dans le menu Démarrer.", "Memory may be to blame. Windows can test it: search for “Memory Diagnostic” in the Start menu.");
                case 0x7A: case 0x77: case 0x7B: case 0xF4: case 0x154: case 0x24: return L.T("Un disque est peut-être en cause. Garde une copie de tes fichiers importants.", "A drive may be to blame. Keep a copy of your important files.");
                case 0x124: case 0x101: case 0x9C: return L.T("Un composant est peut-être en cause : surchauffe, alimentation, overclocking ou processeur.", "A component may be to blame: overheating, power supply, overclocking or processor.");
                default: return L.T("La cause n'est pas évidente : si ça recommence, demande de l'aide avec le bouton « Aide ».", "The cause isn't obvious: if it happens again, ask for help with the “Help” button.");
            }
        }

        public static Constat Plantages(List<string> codes, DateTime? dernier, int coupures)
        {
            if (codes.Count > 0)
                return new Constat
                {
                    Valeur = codes.Count.ToString(), Titre = codes.Count == 1 ? L.T("1 écran bleu récent", "1 recent blue screen") : codes.Count + L.T(" écrans bleus récents", " recent blue screens"), Niveau = codes.Count > 2 ? Niveau.Grave : Niveau.Attention,
                    Texte = (dernier.HasValue ? L.T("Le dernier date du ", "The last one was on ") + L.Jour(dernier.Value) + ". " : "") + Explication(codes[0]) + (codes[0] == "" ? "" : " (code " + codes[0] + ")")
                };
            if (coupures > 1) return new Constat { Valeur = coupures.ToString(), Titre = coupures + L.T(" arrêts brutaux récents", " recent sudden shutdowns"), Texte = L.T("Le PC s'est éteint sans prévenir en ", "The PC turned off without warning within ") + Jours + L.T(" jours : coupure de courant, bouton maintenu, surchauffe ou alimentation.", " days: power cut, power button held down, overheating or power supply."), Niveau = Niveau.Attention };
            return new Constat { Titre = L.T("Aucun écran bleu", "No blue screens"), Texte = L.T("Rien depuis ", "Nothing in the last ") + Jours + L.T(" jours dans le journal de Windows.", " days in the Windows log.") };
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
            catch (Exception) { r.Add(new Constat { Titre = L.T("Écrans bleus non vérifiés", "Blue screens not checked"), Texte = L.T("Le journal de Windows est illisible.", "The Windows log can't be read."), Niveau = Niveau.Inconnu }); }
        }

        // ---------------------------------------------------------------- Températures

        public static Constat Chaleur(string quoi, double degres, double limite)
        {
            string t = quoi + L.T(" : ", ": ") + degres.ToString("0") + " °C.";
            return Mesure(degres >= limite ? new Constat { Titre = L.T("Ça chauffe", "Running hot"), Texte = t + L.T(" Dépoussière le PC et dégage ses aérations.", " Dust the PC and clear its air vents."), Niveau = Niveau.Attention } : new Constat { Titre = L.T("Température normale", "Normal temperature"), Texte = t }, degres / 100, degres.ToString("0") + "°");
        }

        static void Temperatures(List<Constat> r)
        {
            var noms = Moteur.Wmi(Stockage, "SELECT DeviceId, FriendlyName FROM MSFT_PhysicalDisk").GroupBy(o => Moteur.Txt(o, "DeviceId")).ToDictionary(g => g.Key, g => Moteur.Txt(g.First(), "FriendlyName"));
            foreach (var o in Moteur.Wmi(Stockage, "SELECT * FROM MSFT_StorageReliabilityCounter"))
            {
                double t = Nombre(o, "Temperature"); string nom;
                if (t > 10 && t < 120 && noms.TryGetValue(Moteur.Txt(o, "DeviceId"), out nom)) r.Add(Chaleur(L.T("Disque ", "Drive ") + nom, t, 70));
            }
            string smi = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvidia-smi.exe");
            if (File.Exists(smi))
            {
                int code; double t;
                string s = Logiciels.Lire(smi, "--query-gpu=temperature.gpu --format=csv,noheader", 1, out code).Trim().Split('\n')[0];
                if (code == 0 && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out t)) r.Add(Chaleur(L.Nom("Carte graphique"), t, 87));
            }
            r.Add(new Constat { Titre = L.T("Température du processeur non lue", "Processor temperature not read"), Texte = L.T("Windows ne la donne pas aux applications. Le BIOS ou l'outil de ta carte mère l'affiche.", "Windows doesn't share it with apps. The BIOS or your motherboard's tool shows it."), Niveau = Niveau.Inconnu });
        }

        // ---------------------------------------------------------------- Mémoire, batterie, durée de marche

        public static Constat Ram(double totalKo, double libreKo)
        {
            double pris = 1 - libreKo / totalKo;
            return Mesure(Ram_(totalKo, libreKo), pris, (pris * 100).ToString("0") + " %");
        }

        static Constat Ram_(double totalKo, double libreKo)
        {
            double go = totalKo / 1048576; int pris = (int)Math.Round(100 - 100 * libreKo / totalKo);
            string t = pris + L.T(" % utilisés sur ", "% used of ") + go.ToString("0") + L.T(" Go.", " GB.");
            if (go < 7) return new Constat { Titre = L.T("Peu de mémoire", "Low memory"), Texte = t + L.T(" Avec moins de 8 Go, Windows rame vite. En ajouter aide souvent plus que tout le reste.", " With less than 8 GB, Windows slows down quickly. Adding more often helps more than anything else."), Niveau = Niveau.Attention };
            if (pris >= 90) return new Constat { Titre = L.T("Mémoire presque pleine", "Memory almost full"), Texte = t + L.T(" Ferme les logiciels et les onglets dont tu ne te sers pas.", " Close the apps and tabs you aren't using."), Niveau = Niveau.Attention };
            return new Constat { Titre = L.T("Mémoire suffisante", "Enough memory"), Texte = t };
        }

        static void Memoire(List<Constat> r)
        {
            foreach (var o in Moteur.Wmi("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem"))
                if (Nombre(o, "TotalVisibleMemorySize") > 0) r.Add(Ram(Nombre(o, "TotalVisibleMemorySize"), Nombre(o, "FreePhysicalMemory")));
        }

        public static Constat Pile(double neuve, double pleine)
        {
            int p = (int)Math.Min(100, Math.Round(100 * pleine / neuve));
            return Mesure(p < 60 ? new Constat { Titre = L.T("Batterie usée", "Worn battery"), Texte = L.T("Elle ne garde plus que ", "It only holds ") + p + L.T(" % de sa capacité d'origine. La remplacer rendra de l'autonomie.", "% of its original capacity. Replacing it will bring back battery life."), Niveau = Niveau.Attention }
                : new Constat { Titre = L.T("Batterie en bon état", "Battery in good condition"), Texte = L.T("Elle garde ", "It holds ") + p + L.T(" % de sa capacité d'origine.", "% of its original capacity.") }, p / 100.0, p + " %");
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
            if (j >= 14) r.Add(new Constat { Titre = L.T("Pas redémarré depuis ", "Not restarted for ") + j + L.T(" jours", " days"), Texte = L.T("Choisis « Redémarrer » dans le menu Démarrer. Éteindre ne suffit pas toujours à repartir de zéro.", "Choose “Restart” in the Start menu. Shutting down isn't always enough for a fresh start."), Niveau = Niveau.Attention });
        }
    }
}
