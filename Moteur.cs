using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MesPilotes
{
    public enum Etat { Info, Rien, AJour, AVerifier, MiseAJour, Probleme }

    public class Composant
    {
        public string Categorie = "", Nom = "", Fournisseur = "", Version = "", Classe = "", Detail = "", Inf = "", DeviceId = "";
        public DateTime? Date;
        public Etat Etat = Etat.Info;
        public List<string> Ids = new List<string>();
        public List<Composant> Membres = new List<Composant>();   // périphériques réunis sur cette ligne
    }

    public enum ModeInstall { WindowsUpdate, Programme, Fenetre, Cab, Zip, Logiciel }

    /// <summary>Un pilote à installer, venant de Windows Update ou d'un fabricant.</summary>
    public class MajPilote
    {
        public string Titre = "", HardwareId = "", Classe = "", UpdateId = "", Source = "Windows Update", Version = "";
        public ModeInstall Mode = ModeInstall.WindowsUpdate;
        public string Url = "", Referer = null, Empreinte = "", Editeur = "", Arguments = "";
        public string[] Domaines = new string[0];
        public int[] CodesOk = new int[0], CodesRedemarrage = new int[0];
        public List<string> Ids = new List<string>();   // périphériques concernés (hors Windows Update)
        public DateTime? Date;
        public long Taille;
        public List<Composant> Appareils = new List<Composant>();   // les périphériques eux-mêmes, pour pouvoir revenir en arrière
        public bool Chipset;                     // logiciel de chipset AMD, dont la version se lit ailleurs
        public bool Retire;                      // l'utilisateur est déjà revenu en arrière sur cette version
        public DateTime? Sortie;                 // mise en ligne par le fabricant
        public bool Recent;                      // tout juste sorti : on attend de savoir s'il pose problème
        public bool ACocher;                     // logiciel que tout le monde ne veut pas mettre à jour d'office
        public string Avant = "";                // version actuelle, pour un logiciel
        /// <summary>Jamais installé d'office : à cocher dans « Choisir ».</summary>
        public bool APart { get { return Firmware || Retire || Recent || ACocher; } }
        public object Com;                       // objet IUpdate de Windows
        public bool Firmware
        {
            get
            {
                return Classe.IndexOf("firmware", StringComparison.OrdinalIgnoreCase) >= 0
                    || Regex.IsMatch(Titre, @"\b(firmware|bios|uefi)\b", RegexOptions.IgnoreCase);
            }
        }
    }

    /// <summary>L'outil ou la page officielle d'un fabricant.</summary>
    public class Outil
    {
        public string Titre = "", Explication = "", Bouton = "", Programme = "", Arguments = "";
    }

    public class Analyse
    {
        public string Ordinateur = "", Windows = "", ErreurWindowsUpdate = "", NouvelleVersion = "", VersionAmd = "", VersionWindows = "", VersionChipsetAmd = "", FabricantCarte = "", ModeleCarte = "";
        public int Build;
        public bool X64 = true;
        public List<Composant> Composants = new List<Composant>();
        public List<Composant> Pilotes = new List<Composant>();          // un par périphérique, avant regroupement
        public HashSet<string> AJour = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // déjà à la dernière version du fabricant
        public List<string> Avertissements = new List<string>();
        public List<MajPilote> Mises = new List<MajPilote>();
        public List<Outil> Outils = new List<Outil>();
        public List<Constat> Sante = new List<Constat>();
    }

    public class ResultatMaj { public string Titre = ""; public bool Ok; public bool ARedemarrer; public string Erreur = ""; }

    public static class Moteur
    {
        // ---------------------------------------------------------------- Outils de lecture

        public static List<ManagementBaseObject> Wmi(string requete) { return Wmi("root\\CIMV2", requete); }

        public static List<ManagementBaseObject> Wmi(string espace, string requete)
        {
            var liste = new List<ManagementBaseObject>();
            try
            {
                using (var s = new ManagementObjectSearcher(espace, requete))
                    foreach (ManagementBaseObject o in s.Get()) liste.Add(o);
            }
            catch (ManagementException) { }
            return liste;
        }

        public static string Txt(ManagementBaseObject o, string champ)
        {
            try { object v = o[champ]; return v == null ? "" : v.ToString().Trim(); }
            catch (ManagementException) { return ""; }
        }

        public static IEnumerable<string> Liste(ManagementBaseObject o, string champ)
        {
            try { return (o[champ] as string[]) ?? new string[0]; }
            catch (ManagementException) { return new string[0]; }
        }

        public static DateTime? DateWmi(string s)
        {
            DateTime d;
            if (s != null && s.Length >= 8 &&
                DateTime.TryParseExact(s.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return d;
            return null;
        }

        /// <summary>32.0.15.6192 devient 561.92, le numéro affiché par NVIDIA.</summary>
        public static string VersionNvidia(string v)
        {
            string c = (v ?? "").Replace(".", "");
            if (!Regex.IsMatch(c, @"^\d{6,}$")) return v;
            c = c.Substring(c.Length - 5);
            return c.Substring(0, 3).TrimStart(new[] { '0' }) + "." + c.Substring(3);
        }

        public static string Octets(double n)
        {
            if (n >= 1099511627776d * 0.9) return (n / 1099511627776d).ToString("0.#") + L.T(" To", " TB");
            if (n >= 1073741824d) return (n / 1073741824d).ToString("0") + L.T(" Go", " GB");
            return n < 1048576d ? L.T("moins de 1 Mo", "less than 1 MB") : (n / 1048576d).ToString("0") + L.T(" Mo", " MB");
        }

        static bool Contient(string s, params string[] mots)
        {
            return mots.Any(m => (s ?? "").IndexOf(m, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        // ---------------------------------------------------------------- Détection

        static readonly Dictionary<string, string> Categories = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            {"DISPLAY","Carte graphique"}, {"MEDIA","Son"}, {"NET","Réseau"}, {"BLUETOOTH","Bluetooth"},
            {"SYSTEM","Chipset et carte mère"}, {"HDC","Stockage"}, {"SCSIADAPTER","Stockage"}, {"USB","USB"},
            {"CAMERA","Webcam"}, {"IMAGE","Webcam"}, {"PRINTER","Imprimante"}, {"BIOMETRIC","Empreinte / visage"},
            {"HIDCLASS","Souris, clavier, manette"}, {"KEYBOARD","Souris, clavier, manette"}, {"MOUSE","Souris, clavier, manette"},
            {"XNACOMPOSITE","Souris, clavier, manette"}, {"FIRMWARE","Micrologiciel"}
        };

        static readonly string[] Ordre =
        {
            "Processeur", "Carte mère", "BIOS", "Mémoire", "Carte graphique", "Disque", "Réseau", "Bluetooth", "Son",
            "Chipset et carte mère", "Stockage", "USB", "Webcam", "Souris, clavier, manette", "Imprimante",
            "Empreinte / visage", "Micrologiciel", "Autre"
        };

        public static Analyse Detecter(Action<string> dire)
        {
            var a = new Analyse();
            string fabPc = "", modelePc = "", fabCarte = "", modeleCarte = "", cpu = "";

            dire(L.T("Lecture des composants…", "Reading components…"));
            foreach (var o in Wmi("SELECT Manufacturer, Model FROM Win32_ComputerSystem")) { fabPc = Txt(o, "Manufacturer"); modelePc = Txt(o, "Model"); }
            foreach (var o in Wmi("SELECT Caption, BuildNumber FROM Win32_OperatingSystem")) { a.Windows = Txt(o, "Caption") + " (" + Txt(o, "BuildNumber") + ")"; int.TryParse(Txt(o, "BuildNumber"), out a.Build); }
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) a.VersionWindows = Convert.ToString(k.GetValue("DisplayVersion")); } catch (Exception) { }
            a.X64 = Environment.Is64BitOperatingSystem && !Contient(Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER"), "arm");
            foreach (var o in Wmi("SELECT Name FROM Win32_Processor"))
            {
                cpu = Regex.Replace(Txt(o, "Name"), @"\s+", " ");
                a.Composants.Add(new Composant { Categorie = "Processeur", Nom = cpu });
            }
            foreach (var o in Wmi("SELECT Manufacturer, Product FROM Win32_BaseBoard"))
            {
                fabCarte = Txt(o, "Manufacturer"); modeleCarte = Txt(o, "Product");
                a.Composants.Add(new Composant { Categorie = "Carte mère", Nom = (fabCarte + " " + modeleCarte).Trim() });
            }
            foreach (var o in Wmi("SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS"))
                a.Composants.Add(new Composant { Categorie = "BIOS", Nom = Txt(o, "Manufacturer"), Version = Txt(o, "SMBIOSBIOSVersion"), Date = DateWmi(Txt(o, "ReleaseDate")) });

            double ram = 0; int barrettes = 0; string vitesse = "";
            foreach (var o in Wmi("SELECT Capacity, Speed FROM Win32_PhysicalMemory"))
            {
                double c; if (double.TryParse(Txt(o, "Capacity"), out c)) { ram += c; barrettes++; }
                vitesse = Txt(o, "Speed");
            }
            if (barrettes > 0)
                a.Composants.Add(new Composant { Categorie = "Mémoire", Nom = Octets(ram) + " (" + barrettes + (barrettes > 1 ? L.T(" barrettes", " sticks") : L.T(" barrette", " stick")) + (vitesse == "" ? ")" : ", " + vitesse + " MHz)") });
            foreach (var o in Wmi("SELECT Model, Size FROM Win32_DiskDrive"))
            {
                double t; double.TryParse(Txt(o, "Size"), out t);
                a.Composants.Add(new Composant { Categorie = "Disque", Nom = Txt(o, "Model") + (t > 0 ? " (" + Octets(t) + ")" : "") });
            }

            a.Ordinateur = NomOrdinateur(fabPc, modelePc, fabCarte, modeleCarte);

            // État de chaque périphérique et identifiants matériels
            dire(L.T("Lecture des périphériques…", "Reading devices…"));
            var pannes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var noms = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var ids = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var o in Wmi("SELECT DeviceID, Name, ConfigManagerErrorCode, HardwareID, CompatibleID FROM Win32_PnPEntity"))
            {
                string id = Txt(o, "DeviceID"); int code;
                int.TryParse(Txt(o, "ConfigManagerErrorCode"), out code);
                ids[id] = Liste(o, "HardwareID").Concat(Liste(o, "CompatibleID")).ToList();
                noms[id] = Txt(o, "Name");
                if (EstUnePanne(code)) pannes[id] = code;
            }

            dire(L.T("Lecture des pilotes installés (cela peut prendre une minute)…", "Reading installed drivers (this can take a minute)…"));
            var bruts = new List<Composant>();
            var vus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var o in Wmi("SELECT DeviceID, DeviceName, DeviceClass, DriverProviderName, DriverVersion, DriverDate, Manufacturer, InfName FROM Win32_PnPSignedDriver"))
            {
                string id = Txt(o, "DeviceID"), nom = Txt(o, "DeviceName"), classe = Txt(o, "DeviceClass"), four = Txt(o, "DriverProviderName");
                bool panne = pannes.ContainsKey(id);
                if (nom == "" || (!panne && !AAfficher(id, classe, four))) continue;
                vus.Add(id);
                var c = new Composant
                {
                    Nom = nom, Classe = classe, DeviceId = id, Inf = Txt(o, "InfName"), Fournisseur = four == "" ? Txt(o, "Manufacturer") : four,
                    Version = Txt(o, "DriverVersion"), Date = DateWmi(Txt(o, "DriverDate")),
                    Categorie = Categories.ContainsKey(classe) ? Categories[classe] : "Autre",
                    Etat = panne ? Etat.Probleme : Etat.Rien
                };
                List<string> hw; if (ids.TryGetValue(id, out hw)) c.Ids = hw;
                var actuel = PiloteActuel(id); if (actuel[0] != "") { c.Version = actuel[0]; c.Inf = actuel[1]; }
                if (panne) c.Detail = Panne(pannes[id]);
                if (Contient(c.Fournisseur, "nvidia") && classe.Equals("DISPLAY", StringComparison.OrdinalIgnoreCase)) c.Version = VersionNvidia(c.Version);
                bruts.Add(c);
            }
            foreach (var p in pannes.Where(p => !vus.Contains(p.Key)))
                bruts.Add(new Composant
                {
                    Categorie = "Autre", Nom = string.IsNullOrEmpty(noms[p.Key]) ? L.T("Périphérique inconnu", "Unknown device") : noms[p.Key],
                    Etat = Etat.Probleme, Detail = Panne(p.Value), Ids = ids[p.Key], DeviceId = p.Key
                });

            a.Pilotes = bruts;
            a.VersionAmd = VersionAmd(); a.VersionChipsetAmd = VersionChipsetAmd(); a.FabricantCarte = fabCarte; a.ModeleCarte = modeleCarte;
            a.Composants.AddRange(Regrouper(bruts));
            a.Outils = OutilsPour(fabPc, modelePc, fabCarte, modeleCarte, cpu, a.Composants);
            Marquer(a);
            dire(L.T("Bilan de santé du PC…", "Checking PC health…"));
            a.Sante = Sante.Examiner();
            return a;
        }

        public static string NomOrdinateur(string fabPc, string modelePc, string fabCarte, string modeleCarte)
        {
            string s = (fabPc + " " + modelePc).Trim();
            if (s == "" || Contient(s, "to be filled", "system manufacturer", "default string", "system product"))
                s = (fabCarte + " " + modeleCarte).Trim();
            else if (Contient(fabPc, "micro-star") && modeleCarte != "" && Contient(modelePc, "MS-"))
                s = "MSI " + modeleCarte;
            return s;
        }

        /// <summary>22 = désactivé exprès, 45 = débranché : ce ne sont pas des pannes.</summary>
        public static bool EstUnePanne(int code) { return code != 0 && code != 22 && code != 45; }

        public static string Panne(int code)
        {
            switch (code)
            {
                case 28: return L.T("Aucun pilote installé", "No driver installed");
                case 10: return L.T("Ne démarre pas", "Doesn't start");
                case 14: return L.T("Redémarrage nécessaire", "Restart needed");
                case 31: case 39: case 37: return L.T("Pilote illisible ou abîmé", "Driver unreadable or damaged");
                case 43: return L.T("Arrêté par Windows (erreur 43)", "Stopped by Windows (error 43)");
                case 52: return L.T("Pilote non signé", "Unsigned driver");
                default: return L.T("Erreur ", "Error ") + code;
            }
        }

        public static bool AAfficher(string id, string classe, string fournisseur)
        {
            if (id.StartsWith("SWD\\", StringComparison.OrdinalIgnoreCase) || id.StartsWith("ROOT\\", StringComparison.OrdinalIgnoreCase)) return false;
            if (!Categories.ContainsKey(classe)) return false;
            bool microsoft = Contient(fournisseur, "microsoft") || fournisseur == "";
            string[] toujours = { "DISPLAY", "MEDIA", "NET" };
            return !microsoft || toujours.Contains(classe.ToUpperInvariant());
        }

        /// <summary>Un chipset compte des dizaines d'éléments : une seule ligne par fournisseur et par catégorie.</summary>
        public static List<Composant> Regrouper(List<Composant> bruts)
        {
            var sortie = new List<Composant>();
            string[] aGrouper = { "Chipset et carte mère", "USB", "Souris, clavier, manette", "Stockage" };
            sortie.AddRange(bruts.Where(c => c.Etat == Etat.Probleme || !aGrouper.Contains(c.Categorie))
                .GroupBy(c => c.Categorie + "|" + c.Nom + "|" + c.Version + "|" + c.Etat + "|" + c.Detail).Select(Fusion));
            sortie.AddRange(bruts.Where(c => c.Etat != Etat.Probleme && aGrouper.Contains(c.Categorie))
                .GroupBy(c => c.Categorie + "|" + c.Fournisseur).Select(g =>
                {
                    var f = Fusion(g);
                    if (g.Count() > 1) f.Nom = g.Key.Split(new[] { '|' })[1] + " (" + g.Count() + L.T(" éléments)", " items)");
                    return f;
                }));
            return sortie;
        }

        static Composant Fusion(IEnumerable<Composant> g)
        {
            // Intel date exprès certains pilotes de 1968 : on garde le plus récent.
            var r = g.OrderByDescending(c => c.Date ?? DateTime.MinValue).First();
            return new Composant
            {
                Membres = g.ToList(), Categorie = r.Categorie, Nom = r.Nom, Fournisseur = r.Fournisseur, Version = r.Version, Classe = r.Classe, Detail = r.Detail, Date = r.Date, Etat = r.Etat,
                Ids = g.SelectMany(c => c.Ids).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            };
        }

        // ---------------------------------------------------------------- Outils officiels

        static bool AppStore(string famille)
        {
            const string b = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Families\";
            try { using (var k = Registry.CurrentUser.OpenSubKey(b + famille)) return k != null; }
            catch (Exception) { return false; }
        }

        static Outil Page(string titre, string explication, string url)
        {
            return new Outil { Titre = titre, Explication = explication, Bouton = L.T("Ouvrir le site", "Open the site"), Programme = "explorer.exe", Arguments = "\"" + url + "\"" };
        }

        public static List<Outil> OutilsPour(string fabPc, string modelePc, string fabCarte, string modeleCarte, string cpu, List<Composant> comps)
        {
            var r = new List<Outil>();
            var gpu = comps.Where(c => c.Categorie == "Carte graphique").ToList();
            Func<string[], bool> a = m => gpu.Any(c => Contient(c.Nom, m));

            if (a(new[] { "nvidia", "geforce", "quadro" }))
            {
                string exe = Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    @"NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe");
                if (File.Exists(exe))
                    r.Add(new Outil { Titre = L.T("Carte graphique NVIDIA", "NVIDIA graphics card"), Explication = L.T("Onglet Pilotes, puis Télécharger et Installer.", "Drivers tab, then Download and Install."), Bouton = L.T("Ouvrir NVIDIA App", "Open NVIDIA App"), Programme = "explorer.exe", Arguments = "\"" + exe + "\"" });
                else
                    r.Add(Page(L.T("Carte graphique NVIDIA", "NVIDIA graphics card"), L.T("Installe NVIDIA App, puis va dans l'onglet Pilotes.", "Install NVIDIA App, then open the Drivers tab."), "https://www.nvidia.com/en-us/software/nvidia-app/"));
            }
            if (a(new[] { "radeon", "amd" }) || Contient(cpu, "ryzen", "amd"))
                r.Add(Page(L.T("AMD (graphique et chipset)", "AMD (graphics and chipset)"), L.T("Prends l'outil de détection automatique.", "Get the auto-detect tool."), "https://www.amd.com/en/support/download/drivers.html"));

            // PC de marque : le fabricant du PC. PC monté : le fabricant de la carte mère.
            bool marque = Contient(fabPc, "dell", "alienware", "hewlett", "lenovo", "acer") || Regex.IsMatch(fabPc ?? "", @"\bHP\b", RegexOptions.IgnoreCase);
            string fab = marque ? fabPc : (string.IsNullOrEmpty(fabCarte) ? fabPc : fabCarte);
            string modele = marque ? modelePc : modeleCarte;
            string cherche = L.T("Cherche « ", "Search for “") + modele + L.T(" » : chipset, son, réseau.", "”: chipset, sound, network.");
            if (Contient(fab, "micro-star", "msi"))
            {
                if (AppStore("9426MICRO-STARINTERNATION.MSICenter_kzh8wxbdkxb8p"))
                    r.Add(new Outil { Titre = L.T("Carte mère MSI", "MSI motherboard"), Explication = L.T("Support, Live Update, Analyse. Ne coche pas Norton.", "Support, Live Update, Scan. Don't tick Norton."), Bouton = L.T("Ouvrir MSI Center", "Open MSI Center"), Programme = "explorer.exe", Arguments = @"shell:AppsFolder\9426MICRO-STARINTERNATION.MSICenter_kzh8wxbdkxb8p!App" });
                else r.Add(Page(L.T("Carte mère MSI", "MSI motherboard"), cherche, "https://www.msi.com/support/download"));
            }
            else if (Contient(fab, "asus")) r.Add(Page("ASUS", cherche, "https://www.asus.com/support/download-center/"));
            else if (Contient(fab, "gigabyte")) r.Add(Page(L.T("Carte mère Gigabyte", "Gigabyte motherboard"), cherche, "https://www.gigabyte.com/Support"));
            else if (Contient(fab, "asrock")) r.Add(Page(L.T("Carte mère ASRock", "ASRock motherboard"), cherche, "https://www.asrock.com/support/index.asp"));
            else if (Contient(fab, "dell", "alienware")) r.Add(Page("PC Dell", cherche, "https://www.dell.com/support/home"));
            else if (Contient(fab, "hewlett") || Regex.IsMatch(fab ?? "", @"\bHP\b", RegexOptions.IgnoreCase)) r.Add(Page("PC HP", cherche, "https://support.hp.com/drivers"));
            else if (Contient(fab, "lenovo")) r.Add(Page("PC Lenovo", cherche, "https://support.lenovo.com"));
            else if (Contient(fab, "acer")) r.Add(Page("PC Acer", cherche, "https://www.acer.com/support"));

            if (Contient(cpu, "intel") || a(new[] { "intel" }) || comps.Any(c => Contient(c.Nom, "intel") && (c.Categorie == "Réseau" || c.Categorie == "Bluetooth")))
                r.Add(Page(L.T("Intel (Wi-Fi, Bluetooth, graphique)", "Intel (Wi-Fi, Bluetooth, graphics)"), L.T("Installe l'assistant Intel, il cherche tout seul.", "Install the Intel assistant, it searches by itself."), "https://www.intel.com/content/www/us/en/support/detect.html"));
            return r;
        }

        public static void Ouvrir(Outil o)
        {
            // On passe par l'Explorateur pour que le navigateur ne s'ouvre pas en administrateur.
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(o.Programme, o.Arguments) { UseShellExecute = false });
        }

        // ---------------------------------------------------------------- Windows Update

        static dynamic Creer(string progId)
        {
            Type t = Type.GetTypeFromProgID(progId);
            if (t == null) throw new InvalidOperationException(L.T("Windows Update est introuvable sur ce PC.", "Windows Update is missing on this PC."));
            return Activator.CreateInstance(t);
        }

        public static void ChercherMises(Analyse a, Action<string> dire)
        {
            dire(L.T("Recherche des pilotes sur Windows Update (quelques minutes parfois)…", "Looking for drivers on Windows Update (sometimes a few minutes)…"));
            a.Mises.Clear(); a.AJour.Clear(); a.Avertissements.Clear(); a.ErreurWindowsUpdate = "";
            try
            {
                dynamic session = Creer("Microsoft.Update.Session");
                session.ClientApplicationID = "MyDrivers";
                dynamic chercheur = session.CreateUpdateSearcher();
                var vus = new HashSet<string>();
                const string b = "IsInstalled=0 and IsHidden=0 and Type='Driver'";
                Ajouter(a, vus, chercheur.Search(b));
                // Les pilotes « facultatifs » ne sortent pas dans la recherche normale.
                try { Ajouter(a, vus, chercheur.Search(b + " and DeploymentAction='OptionalInstallation'")); }
                catch (Exception) { a.ErreurWindowsUpdate = L.T("Les pilotes facultatifs n'ont pas pu être vérifiés.", "Optional drivers couldn't be checked."); }
            }
            catch (Exception e) { a.ErreurWindowsUpdate = Message(e); }
            RetirerPlusAnciens(a);
            Fabricants.Chercher(a, dire);
            Logiciels.Chercher(a, dire);
            Fabricants.Departager(a);
            Relier(a, Retour.Lire());
            Patienter(a, DateTime.Today);
            Marquer(a);
        }

        public const int Attente = 7;

        /// <summary>Un pilote sorti depuis moins d'une semaine attend, le temps que ses bugs graves soient connus. Sauf si le périphérique est en panne.</summary>
        public static void Patienter(Analyse a, DateTime jour)
        {
            foreach (var m in a.Mises) m.Recent = m.Sortie.HasValue && (jour - m.Sortie.Value.Date).TotalDays < Attente && !Cibles(a, m).Any(c => c.Etat == Etat.Probleme);
        }

        static void Ajouter(Analyse a, HashSet<string> vus, dynamic resultat)
        {
            dynamic liste = resultat.Updates;
            int n = liste.Count;
            for (int i = 0; i < n; i++)
            {
                dynamic u = liste.Item(i);
                string id = u.Identity.UpdateID;
                if (!vus.Add(id)) continue;
                var m = new MajPilote { Titre = u.Title, UpdateId = id, Com = u };
                try { m.HardwareId = (string)u.DriverHardwareID ?? ""; m.Classe = (string)u.DriverClass ?? ""; m.Date = (DateTime)u.DriverVerDate; } catch (Exception) { }
                try { m.Taille = (long)(decimal)u.MaxDownloadSize; } catch (Exception) { }
                try { m.Sortie = (DateTime)u.LastDeploymentChangeTime; } catch (Exception) { }
                a.Mises.Add(m);
            }
        }

        /// <summary>Version d'Adrenalin installée (26.12.1), que Windows ne donne pas avec celle du pilote.</summary>
        public static string VersionAmd()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                    if (k != null) foreach (string n in k.GetSubKeyNames().Where(x => Regex.IsMatch(x, @"^\d{4}$")))
                        using (var s = k.OpenSubKey(n))
                        {
                            var v = s == null ? null : s.GetValue("RadeonSoftwareVersion") as string;
                            if (!string.IsNullOrEmpty(v)) return v;
                        }
            }
            catch (Exception) { }
            return "";
        }

        /// <summary>Version du logiciel de chipset AMD, lue dans la liste des programmes installés.</summary>
        public static string VersionChipsetAmd()
        {
            foreach (string b in new[] { @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall" })
                try
                {
                    using (var k = Registry.LocalMachine.OpenSubKey(b))
                        if (k != null) foreach (string n in k.GetSubKeyNames())
                            using (var s = k.OpenSubKey(n))
                                if (s != null && Regex.IsMatch(Convert.ToString(s.GetValue("DisplayName")), "^AMD[_ ]Chipset[_ ](Software|Drivers)", RegexOptions.IgnoreCase))
                                    return Convert.ToString(s.GetValue("DisplayVersion"));
                }
                catch (Exception) { }
            return "";
        }

        /// <summary>Relie chaque pilote proposé aux périphériques qu'il va changer.</summary>
        public static void Relier(Analyse a, List<Sauvegarde> journal)
        {
            foreach (var m in a.Mises)
            {
                m.Appareils = a.Pilotes.Where(p => m.Mode == ModeInstall.WindowsUpdate ? m.HardwareId != "" && p.Ids.Contains(m.HardwareId, StringComparer.OrdinalIgnoreCase)
                    : p.Ids.Intersect(m.Ids, StringComparer.OrdinalIgnoreCase).Any()).ToList();
                m.Retire = Retour.DejaRetire(m, journal);
            }
        }

        public static IEnumerable<Composant> Cibles(Analyse a, MajPilote m)
        {
            if (m.Mode != ModeInstall.WindowsUpdate) return a.Composants.Where(c => c.Ids.Intersect(m.Ids, StringComparer.OrdinalIgnoreCase).Any());
            var u = Cible(a, m);
            return u == null ? new Composant[0] : new[] { u };
        }

        static Composant Cible(Analyse a, MajPilote m)
        {
            return m.HardwareId == "" ? null : a.Composants.FirstOrDefault(c => c.Ids.Contains(m.HardwareId, StringComparer.OrdinalIgnoreCase));
        }

        /// <summary>Windows Update propose parfois un pilote plus vieux que celui du fabricant.</summary>
        public static void RetirerPlusAnciens(Analyse a)
        {
            a.Mises.RemoveAll(m =>
            {
                if (m.Mode != ModeInstall.WindowsUpdate) return false;
                var c = Cible(a, m);
                return c != null && c.Etat != Etat.Probleme && c.Date.HasValue && m.Date.HasValue && m.Date.Value.Date < c.Date.Value.Date;
            });
        }

        public static void Marquer(Analyse a)
        {
            foreach (var c in a.Composants.Where(c => c.Etat == Etat.MiseAJour || c.Etat == Etat.AJour || c.Etat == Etat.AVerifier || c.Etat == Etat.Rien))
            {
                bool dispo = a.Mises.Any(m => Cibles(a, m).Contains(c));
                bool verifie = c.Membres.Count > 0 ? c.Membres.All(x => x.Ids.Any(a.AJour.Contains)) : c.Ids.Any(a.AJour.Contains);
                bool chezFabricant = !Contient(c.Fournisseur, "microsoft") && (
                    (c.Categorie == "Carte graphique" && a.Outils.Any(o => MemeMarque(o.Titre, c.Nom + " " + c.Fournisseur))) ||
                    ((c.Categorie == "Réseau" || c.Categorie == "Bluetooth" || c.Categorie == "Son" || c.Categorie == "Chipset et carte mère") && a.Outils.Count > 0));
                c.Etat = dispo ? Etat.MiseAJour : verifie ? Etat.AJour : chezFabricant ? Etat.AVerifier : Etat.Rien;
            }
            a.Composants = a.Composants.OrderBy(c => c.Etat == Etat.Probleme ? 0 : c.Etat == Etat.MiseAJour ? 1 : 2)
                .ThenBy(c => { int i = Array.IndexOf(Ordre, c.Categorie); return i < 0 ? 99 : i; }).ThenBy(c => c.Nom).ToList();
        }

        static bool MemeMarque(string titre, string s)
        {
            return new[] { "nvidia", "amd", "intel" }.Any(m => Contient(titre, m) && Contient(s, m));
        }

        /// <summary>Demande à Windows un point de restauration. Renvoie faux si la protection du système est coupée.</summary>
        public static bool PointDeRestauration()
        {
            try
            {
                using (var c = new ManagementClass("\\\\.\\root\\default", "SystemRestore", null))
                {
                    var p = c.GetMethodParameters("CreateRestorePoint");
                    p["Description"] = L.T("Avant My Drivers", "Before My Drivers");
                    p["RestorePointType"] = 10;   // installation de pilote
                    p["EventType"] = 100;
                    var r = c.InvokeMethod("CreateRestorePoint", p, null);
                    return Convert.ToInt64(r["ReturnValue"]) == 0;
                }
            }
            catch (Exception) { return false; }
        }

        /// <summary>À mettre à vrai pour s'arrêter après le pilote en cours.</summary>
        public static volatile bool Arreter;
        /// <summary>Pourquoi l'installation s'est arrêtée d'elle-même (batterie, jeu). Vide sinon.</summary>
        public static volatile string Interrompu = "";

        /// <summary>Installe un par un : un échec n'empêche pas les suivants. Renvoie vrai si un redémarrage est nécessaire.</summary>
        public static bool Installer(List<MajPilote> choix, List<ResultatMaj> bilan, Action<string, int> dire, bool jeuxAussi = true)
        {
            bool redemarrer = false; Interrompu = "";
            dynamic session = null;
            string dossier = null;
            try
            {
                for (int i = 0; i < choix.Count && !Arreter; i++)
                {
                    if (i > 0 && (Interrompu = Calme.Raison(jeuxAussi)) != "") break;
                    var m = choix[i];
                    int debut = i * 100 / choix.Count;
                    var res = new ResultatMaj { Titre = m.Titre };
                    bilan.Add(res);
                    Action<string, double> avance = (t, part) => dire(t + " (" + (bilan.Count) + "/" + choix.Count + ") : " + m.Titre, debut + (int)(part * 100 / choix.Count));
                    Sauvegarde avant = null;
                    try
                    {
                        if (!m.Firmware && m.Mode != ModeInstall.Logiciel)
                        {
                            avance(L.T("Copie de l'ancien pilote", "Copying the older driver"), 0);
                            try { avant = Retour.Preparer(m); } catch (Exception) { }   // sans copie, il reste le point de restauration
                        }
                        if (m.Mode == ModeInstall.WindowsUpdate)
                        {
                            if (session == null) { session = Creer("Microsoft.Update.Session"); session.ClientApplicationID = "MyDrivers"; }
                            res.ARedemarrer = InstallerWindowsUpdate(session, m, avance);
                        }
                        else if (m.Mode == ModeInstall.Logiciel) res.ARedemarrer = Logiciels.Installer(m, avance);
                        else
                        {
                            if (dossier == null) dossier = Fabricants.DossierProtege();
                            res.ARedemarrer = Fabricants.Installer(m, dossier, avance);
                            // Un installateur peut finir « sans erreur » sans rien changer : on relit la version.
                            if (!res.ARedemarrer && !VersionPosee(m)) throw new InvalidOperationException(m.Mode == ModeInstall.Fenetre
                                ? L.T("Si la fenêtre AMD est encore ouverte, termine-la, puis relance l'analyse.", "If the AMD window is still open, finish it, then scan again.") : L.T("L'installateur s'est terminé, mais la version n'a pas changé. Redémarre puis relance l'analyse.", "The installer finished, but the version didn't change. Restart, then scan again."));
                        }
                        res.Ok = true;
                        if (avant != null) { var garde = avant; avant = null; try { Retour.Garder(garde); } catch (Exception) { } }
                        if (res.ARedemarrer) redemarrer = true;
                    }
                    catch (Exception e) { res.Erreur = Message(e); if (avant != null) Retour.Effacer(avant); }
                    var cible = m.Appareils.FirstOrDefault();
                    Historique.Noter(new Evenement { Nom = cible == null ? m.Titre : cible.Nom, Source = m.Source, Avant = cible == null ? m.Avant : cible.Version, Apres = m.Version, Ok = res.Ok, Resultat = res.Ok ? (res.ARedemarrer ? L.T("installé, redémarrage demandé", "installed, restart requested") : L.T("installé", "installed")) : L.T("échec : ", "failed: ") + res.Erreur });
                }
            }
            finally { if (dossier != null) try { Directory.Delete(dossier, true); } catch (Exception) { } }
            return redemarrer;
        }

        static bool InstallerWindowsUpdate(dynamic session, MajPilote m, Action<string, double> dire)
        {
            dynamic u = m.Com;
            if (!(bool)u.EulaAccepted) u.AcceptEula();
            dynamic lot = Creer("Microsoft.Update.UpdateColl");
            lot.Add(u);
            dire(L.T("Téléchargement", "Downloading"), 0);
            dynamic tele = session.CreateUpdateDownloader();
            tele.Updates = lot;
            dynamic rt = tele.Download();
            if ((int)rt.ResultCode != 2) throw new InvalidOperationException(L.T("Téléchargement impossible ", "Download failed ") + Hex((int)rt.GetUpdateResult(0).HResult));
            dire(L.T("Installation", "Installing"), 0.5);
            dynamic inst = session.CreateUpdateInstaller();
            inst.Updates = lot;
            dynamic ri = inst.Install();
            dynamic detail = ri.GetUpdateResult(0);
            if ((int)detail.ResultCode != 2 && (int)detail.ResultCode != 3) throw new InvalidOperationException(L.T("Installation refusée par Windows ", "Installation refused by Windows ") + Hex((int)detail.HResult));
            return (bool)ri.RebootRequired;
        }

        public static bool VersionPosee(MajPilote m)
        {
            if (m.Chipset) return Fabricants.Comparer(VersionChipsetAmd(), m.Version) >= 0;
            if (m.Source == "AMD") return Fabricants.Comparer(VersionAmd(), m.Version) >= 0;
            return m.Appareils.Any(p =>
            {
                string v = PiloteActuel(p.DeviceId)[0];
                return v != "" && Fabricants.Comparer(m.Source == "NVIDIA" ? VersionNvidia(v) : v, m.Version) >= 0;
            });
        }

        /// <summary>Version et fichier INF en place, lus dans le registre : WMI donne parfois l'ancien état juste après une installation.</summary>
        public static string[] PiloteActuel(string deviceId)
        {
            try
            {
                using (var e = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + deviceId))
                using (var c = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + e.GetValue("Driver")))
                    return new[] { Convert.ToString(c.GetValue("DriverVersion")), Convert.ToString(c.GetValue("InfPath")) };
            }
            catch (Exception) { return new[] { "", "" }; }
        }

        static string Hex(int h) { return "(0x" + h.ToString("X8") + ")"; }

        public static string Message(Exception e)
        {
            uint h = (uint)e.HResult;
            if (h == 0x8024402C || h == 0x80240438 || h == 0x8024401C || h == 0x80072EE7 || h == 0x80072EE2 || h == 0x80072EFD) return L.T("Windows Update est injoignable. Vérifie la connexion Internet.", "Can't reach Windows Update. Check your internet connection.");
            if (h == 0x80070422) return L.T("Le service Windows Update est désactivé sur ce PC.", "The Windows Update service is turned off on this PC.");
            if (h == 0x80240016) return L.T("Une autre installation est en cours. Réessaie dans quelques minutes.", "Another installation is running. Try again in a few minutes.");
            return e.Message.Trim() + " " + Hex(e.HResult);
        }

        // ---------------------------------------------------------------- Rapport

        public static string TexteEtat(Composant c)
        {
            switch (c.Etat)
            {
                case Etat.Probleme: return c.Detail;
                case Etat.MiseAJour: return L.T("Mise à jour prête", "Update ready");
                case Etat.AVerifier: return L.T("Non vérifié", "Not checked");
                case Etat.AJour: return L.T("À jour (vérifié)", "Up to date (checked)");
                case Etat.Rien: return L.T("Rien à installer", "Nothing to install");
                default: return "";
            }
        }

        public static string TexteDate(Composant c)
        {
            return c.Date.HasValue && c.Date.Value.Year >= 2000 ? L.Jour(c.Date.Value) : "";
        }

        public static string Rapport(Analyse a)
        {
            var s = new StringBuilder();
            s.AppendLine("My Drivers " + Veille.Version + L.T(", rapport du ", ", report from ") + L.Heure(DateTime.Now));
            s.AppendLine(a.Ordinateur); s.AppendLine(a.Windows); s.AppendLine();
            foreach (var c in a.Composants)
                s.AppendLine(string.Join(" | ", new[] { L.Nom(c.Categorie), Aide.Nom(c), c.Version, TexteDate(c), TexteEtat(c) }.Where(x => !string.IsNullOrEmpty(x))));
            if (a.Sante.Count > 0) { s.AppendLine(); s.AppendLine(L.T("Santé du PC :", "PC health:")); foreach (var c in a.Sante) s.AppendLine((c.Niveau == Niveau.Bon ? "- " : c.Niveau == Niveau.Inconnu ? "? " : "! ") + c.Titre + ". " + c.Texte); }
            var pilotes = a.Mises.Where(m => m.Mode != ModeInstall.Logiciel).ToList();
            s.AppendLine(); s.AppendLine(L.T("Pilotes à installer : ", "Drivers to install: ") + pilotes.Count);
            foreach (var m in pilotes) s.AppendLine("- " + m.Titre + " [" + L.Nom(m.Source) + "]" + (m.Recent ? L.T(", tout juste sorti", ", just released") : ""));
            // La liste des logiciels en dit long sur quelqu'un : seulement leur nombre.
            s.AppendLine(L.T("Logiciels à mettre à jour : ", "Apps to update: ") + (a.Mises.Count - pilotes.Count));
            foreach (var t in a.Avertissements) s.AppendLine("! " + t);
            if (a.ErreurWindowsUpdate != "") s.AppendLine("Windows Update : " + a.ErreurWindowsUpdate);
            var j = Retour.Lire();
            if (j.Count > 0) { s.AppendLine(); s.AppendLine(L.T("Anciens pilotes gardés :", "Older drivers kept:")); foreach (var v in j) s.AppendLine("- " + v.Nom + L.T(" : ", ": ") + v.Avant + L.T(" vers ", " to ") + v.Apres + ", " + v.Date + (v.Remis ? L.T(", remis", ", restored") : "")); }
            s.AppendLine(); s.AppendLine(L.T("Outils du fabricant :", "Manufacturer tools:"));
            foreach (var o in a.Outils) s.AppendLine("- " + o.Titre);
            return s.ToString();
        }
    }
}
