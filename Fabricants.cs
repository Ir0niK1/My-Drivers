using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Xml;

namespace MesPilotes
{
    /// <summary>Téléchargements : seulement depuis les serveurs officiels de chaque source.</summary>
    public static class Reseau
    {
        const string Agent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) MyDrivers/2.9";

        public static readonly string[] Nvidia = { "nvidia.com", "geforce.com" };
        public static readonly string[] Intel = { "intel.com" };
        public static readonly string[] Amd = { "amd.com" };
        public static readonly string[] Asus = { "asus.com" };
        public static readonly string[] GitHub = { "raw.githubusercontent.com" };
        public static readonly string[] Microsoft = { "update.microsoft.com", "windowsupdate.com", "delivery.mp.microsoft.com" };

        public static bool HoteOfficiel(string url, string[] domaines)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https") return false;
            return domaines.Any(d => u.Host.Equals(d, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + d, StringComparison.OrdinalIgnoreCase));
        }

        static Reseau() { ServicePointManager.DefaultConnectionLimit = 8; }   // deux seulement par serveur, sinon

        static HttpWebResponse Repondre(string url, string[] domaines, string corps, string referer)
        {
            if (!HoteOfficiel(url, domaines)) throw new InvalidOperationException(L.T("Adresse non officielle refusée : ", "Unofficial address refused: ") + url);
            var q = (HttpWebRequest)WebRequest.Create(url);
            q.UserAgent = Agent; q.Timeout = 30000; q.ReadWriteTimeout = 60000;
            q.Headers["Accept-Language"] = "en-US,en;q=0.8";
            q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            if (referer != null) q.Referer = referer;
            if (corps != null)
            {
                byte[] b = Encoding.UTF8.GetBytes(corps);
                q.Method = "POST"; q.ContentType = "application/x-www-form-urlencoded"; q.ContentLength = b.Length;
                using (var s = q.GetRequestStream()) s.Write(b, 0, b.Length);
            }
            var r = (HttpWebResponse)q.GetResponse();
            if (!HoteOfficiel(r.ResponseUri.AbsoluteUri, domaines))
            {
                string ou = r.ResponseUri.Host; r.Close();
                throw new InvalidOperationException(L.T("Redirection vers un site non officiel refusée : ", "Redirect to an unofficial site refused: ") + ou);
            }
            return r;
        }

        public static byte[] Octets(string url, string[] domaines, string corps)
        {
            using (var r = Repondre(url, domaines, corps, null))
            using (var s = r.GetResponseStream())
            using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }

        public static string Texte(string url, string[] domaines, string corps)
        {
            return Encoding.UTF8.GetString(Octets(url, domaines, corps));
        }

        /// <summary>Télécharge en vérifiant que le fichier est complet. avance reçoit (octets reçus, total).</summary>
        public static void Fichier(string url, string[] domaines, string referer, string cible, Action<long, long> avance)
        {
            using (var r = Repondre(url, domaines, null, referer))
            using (var s = r.GetResponseStream())
            using (var f = new FileStream(cible, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                long total = r.ContentLength, recu = 0, dernier = 0; int n; var t = new byte[131072];
                while ((n = s.Read(t, 0, t.Length)) > 0)
                {
                    f.Write(t, 0, n); recu += n;
                    if (recu - dernier > 2000000) { dernier = recu; avance(recu, total); }
                }
                if (total > 0 && recu != total) throw new IOException(L.T("Téléchargement interrompu.", "Download interrupted."));
            }
        }
    }

    /// <summary>Contrôle de la signature numérique d'un fichier par Windows.</summary>
    public static class Signature
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct InfoFichier { public uint Taille; public string Chemin; public IntPtr Poignee; public IntPtr Sujet; }

        [StructLayout(LayoutKind.Sequential)]
        struct Donnees
        {
            public uint Taille; public IntPtr Politique, Sip; public uint Interface, Revocation, Choix; public IntPtr Fichier;
            public uint Action; public IntPtr Etat, Url; public uint Options, Contexte; public IntPtr Reglages;
        }

        [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        static extern int WinVerifyTrust(IntPtr fenetre, ref Guid action, ref Donnees d);

        static bool Valide(string chemin)
        {
            var info = new InfoFichier { Taille = (uint)Marshal.SizeOf(typeof(InfoFichier)), Chemin = chemin };
            IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(InfoFichier)));
            try
            {
                Marshal.StructureToPtr(info, p, false);
                // 2 = aucune fenêtre ; choix 1 = fichier ; 0x80 = vérifier la révocation sauf pour la racine
                var d = new Donnees { Interface = 2, Revocation = 0, Choix = 1, Fichier = p, Action = 1, Options = 0x80 };
                d.Taille = (uint)Marshal.SizeOf(typeof(Donnees));
                var generique = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                int r = WinVerifyTrust(new IntPtr(-1), ref generique, ref d);
                d.Action = 2;
                WinVerifyTrust(new IntPtr(-1), ref generique, ref d);
                return r == 0;
            }
            finally { Marshal.DestroyStructure(p, typeof(InfoFichier)); Marshal.FreeHGlobal(p); }
        }

        /// <summary>Lit le champ O= (organisation) du certificat.</summary>
        public static string Organisation(string sujet)
        {
            var m = Regex.Match(sujet ?? "", "(?:^|,\\s*)O=(?:\"([^\"]*)\"|([^,]*))");
            return m.Success ? (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim() : "";
        }

        public static bool EditeurAccepte(string organisation, string editeur)
        {
            return editeur != "" && (organisation.Equals(editeur, StringComparison.OrdinalIgnoreCase)
                || organisation.StartsWith(editeur + " ", StringComparison.OrdinalIgnoreCase)
                || organisation.StartsWith(editeur + ",", StringComparison.OrdinalIgnoreCase));
        }

        public static void Exiger(string chemin, string editeur)
        {
            if (!Valide(chemin)) throw new InvalidOperationException(L.T("Signature numérique invalide : le fichier n'a pas été lancé.", "Invalid digital signature: the file was not run."));
            string o;
            using (var c = X509Certificate.CreateFromSignedFile(chemin)) o = Organisation(c.Subject);
            if (!EditeurAccepte(o, editeur)) throw new InvalidOperationException(L.T("Signé par « ", "Signed by “") + o + L.T(" » au lieu de « ", "” instead of “") + editeur + L.T(" » : le fichier n'a pas été lancé.", "”: the file was not run."));
        }
    }

    /// <summary>Recherche des pilotes chez les fabricants, sans passer par Windows Update.</summary>
    public static class Fabricants
    {
        // ---------------------------------------------------------------- Versions et identifiants

        public static int Comparer(string a, string b)
        {
            var x = Nombres(a); var y = Nombres(b);
            for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
            {
                long p = i < x.Length ? x[i] : 0, q = i < y.Length ? y[i] : 0;
                if (p != q) return p < q ? -1 : 1;
            }
            return 0;
        }

        static long[] Nombres(string v)
        {
            return Regex.Matches(v ?? "", @"\d+").Cast<Match>().Select(m => { long n; return long.TryParse(m.Value, out n) ? n : 0; }).ToArray();
        }

        /// <summary>Compare un motif d'Intel (VEN_8086&amp;DEV_2723&amp;SUBSYS_*8086) aux identifiants d'un périphérique.</summary>
        public static bool Correspond(string motif, IEnumerable<string> ids)
        {
            if (string.IsNullOrEmpty(motif) || !Regex.IsMatch(motif, @"^((VEN|VID)_|(PCI|USB)\\)", RegexOptions.IgnoreCase) || !Regex.IsMatch(motif, "(DEV|PID)_", RegexOptions.IgnoreCase)) return false;
            string m = motif.Substring(motif.IndexOf('\\') + 1);
            var re = new Regex(@"^(PCI|USB)\\" + Regex.Escape(m).Replace(@"\*", "[^&]*") + "(&|$)", RegexOptions.IgnoreCase);
            return ids.Any(re.IsMatch);
        }

        /// <summary>Écarte les identifiants génériques (PCI\CC_0300, USB\Class_E0) que partagent des périphériques différents.</summary>
        public static List<string> Precis(IEnumerable<string> ids)
        {
            return ids.Where(i => Regex.IsMatch(i, "(DEV|PID)_", RegexOptions.IgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static object Json(string s) { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 }.DeserializeObject(s); }

        public static object Champ(object o, string nom)
        {
            var d = o as IDictionary<string, object>; object v;
            return d != null && d.TryGetValue(nom, out v) ? v : null;
        }
        public static string Chaine(object o, string nom) { return Convert.ToString(Champ(o, nom), CultureInfo.InvariantCulture) ?? ""; }
        public static IEnumerable<object> Suite(object o)
        {
            var e = o as IEnumerable;
            return e == null || o is string || o is IDictionary<string, object> ? new object[0] : e.Cast<object>();
        }

        // ---------------------------------------------------------------- Ensemble

        /// <summary>Interroge chaque fabricant présent dans le PC. Une source en panne n'empêche pas les autres.</summary>
        public static void Chercher(Analyse a, Action<string> dire)
        {
            if (!a.X64) { a.Avertissements.Add(L.T("Recherche chez les fabricants impossible sur ce type de Windows (il faut un Windows 64 bits classique)", "Manufacturer search isn't available on this kind of Windows (a standard 64-bit Windows is needed)")); return; }
            var pil = a.Pilotes;
            var nv = pil.FirstOrDefault(p => p.Classe.Equals("DISPLAY", StringComparison.OrdinalIgnoreCase) && p.Ids.Any(i => i.StartsWith(@"PCI\VEN_10DE", StringComparison.OrdinalIgnoreCase)));
            if (nv != null) Essayer(a, dire, "NVIDIA", () => ChercherNvidia(a, nv));
            if (pil.Any(p => p.Ids.Any(i => Regex.IsMatch(i, "VEN_8086|VID_8087", RegexOptions.IgnoreCase)))) Essayer(a, dire, "Intel", () => ChercherIntel(a));
            var amd = pil.FirstOrDefault(p => p.Classe.Equals("DISPLAY", StringComparison.OrdinalIgnoreCase) && p.Ids.Any(i => i.StartsWith(@"PCI\VEN_1002", StringComparison.OrdinalIgnoreCase)));
            if (amd != null) Essayer(a, dire, "AMD", () => ChercherAmd(a, amd));
            if (CarteMere.ChipsetAmd(a)) Essayer(a, dire, "Chipset AMD", () => CarteMere.ChercherChipsetAmd(a));
            if (CarteMere.EstAsus(a)) Essayer(a, dire, "ASUS", () => CarteMere.ChercherAsus(a));
            Essayer(a, dire, "Catalogue Microsoft", () => ChercherCatalogue(a, dire));
        }

        /// <summary>Lit les dates de sortie : « Tue Dec 01, 2026 », « 2026-12-03 », « 2026/12/03 », « 2026-12-03T00:00:00Z », « 261203 ».</summary>
        public static DateTime? Jour(string s)
        {
            DateTime d; s = (s ?? "").Trim(); int t = s.IndexOf('T'); if (t == 10) s = s.Substring(0, 10);
            return DateTime.TryParseExact(s, new[] { "ddd MMM dd, yyyy", "yyyy-MM-dd", "yyyy/MM/dd", "yyyy/M/d", "yyMMdd" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : (DateTime?)null;
        }

        static void Essayer(Analyse a, Action<string> dire, string repere, Action travail)
        {
            string nom = L.Nom(repere);
            dire(L.T("Recherche des derniers pilotes : ", "Looking for the latest drivers: ") + nom + "…");
            try { travail(); }
            catch (Exception e) { a.Avertissements.Add(nom + L.T(" n'a pas répondu correctement (", " didn't answer properly (") + e.Message.Trim() + ")"); }
        }

        // ---------------------------------------------------------------- NVIDIA

        const string NvidiaListe = "https://www.nvidia.com/Download/API/lookupValueSearch.aspx?TypeID=3";
        const string NvidiaPilote = "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup&pfid={0}&osID={1}&languageCode=1033&beta=0&isWHQL=1&dltype=-1&dch=1&upCRD=0&sort1=0&numberOfResults=1";

        public static string NomNvidia(string nom)
        {
            string n = Regex.Replace(nom ?? "", @"\bNVIDIA\b|\(R\)|\(TM\)", " ", RegexOptions.IgnoreCase);
            return Regex.Replace(n, @"\s+", " ").Trim();
        }

        /// <summary>Numéro interne de la carte dans la liste publiée par NVIDIA.</summary>
        public static string CarteNvidia(string xml, string nom)
        {
            var d = new XmlDocument { XmlResolver = null };
            d.LoadXml(xml.TrimStart('\uFEFF', ' ', '\r', '\n'));
            string voulu = NomNvidia(nom);
            var cartes = d.GetElementsByTagName("LookupValue").Cast<XmlNode>().Where(n => n["Name"] != null && n["Value"] != null)
                .Select(n => new { Nom = NomNvidia(n["Name"].InnerText), Id = n["Value"].InnerText.Trim() }).ToList();
            var c = cartes.FirstOrDefault(x => x.Nom.Equals(voulu, StringComparison.OrdinalIgnoreCase));
            if (c == null)
            {
                // « GeForce GTX 1060 6GB » figure sous « GeForce GTX 1060 »
                string court = Regex.Replace(voulu, @"\s+(\d+\s?GB|with Max-Q Design)$", "", RegexOptions.IgnoreCase);
                c = cartes.FirstOrDefault(x => x.Nom.Equals(court, StringComparison.OrdinalIgnoreCase));
            }
            return c == null ? null : c.Id;
        }

        public static MajPilote LireNvidia(string json)
        {
            var o = Json(json);
            if (Chaine(o, "Success") != "1") return null;
            var info = Champ(Suite(Champ(o, "IDS")).FirstOrDefault(), "downloadInfo");
            string v = Chaine(info, "Version"), url = Uri.UnescapeDataString(Chaine(info, "DownloadURL"));
            if (!Regex.IsMatch(v, @"^\d+\.\d+$") || !url.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
            return new MajPilote
            {
                Source = "NVIDIA", Version = v, Titre = L.T("Carte graphique NVIDIA ", "NVIDIA graphics card ") + v, Url = url, Domaines = Reseau.Nvidia, Editeur = "NVIDIA",
                Sortie = Jour(Chaine(info, "ReleaseDateTime")), Mode = ModeInstall.Programme, Arguments = "-s -noreboot -noeula", Nouveautes = MesPilotes.Nouveautes.Nvidia(Uri.UnescapeDataString(Chaine(info, "ReleaseNotes"))), Page = PageSure(Uri.UnescapeDataString(Chaine(info, "DetailsURL")), Reseau.Nvidia), CodesOk = new[] { 0 }, CodesRedemarrage = new[] { 1 }
            };
        }

        static void ChercherNvidia(Analyse a, Composant gpu)
        {
            string id = CarteNvidia(Reseau.Texte(NvidiaListe, Reseau.Nvidia, null), gpu.Nom);
            if (id == null) { string vrai = Inconnu.Nom(gpu); if (vrai != "") id = CarteNvidia(Reseau.Texte(NvidiaListe, Reseau.Nvidia, null), vrai); }   // Windows tout neuf : la carte n'a pas encore son nom
            if (id == null) throw new InvalidOperationException(L.T("carte « ", "card “") + gpu.Nom + L.T(" » absente de sa liste", "” is not on its list"));
            string os = a.Build >= 22000 ? "135" : "57";
            var m = LireNvidia(Reseau.Texte(string.Format(NvidiaPilote, id, os), Reseau.Nvidia, null));
            if (m == null) throw new InvalidOperationException(L.T("aucun pilote trouvé pour cette carte", "no driver found for this card"));
            m.Ids = Precis(gpu.Ids); a.Graphique = m;
            if (gpu.Etat != Etat.Probleme && Comparer(m.Version, gpu.Version) <= 0) { a.AJour.UnionWith(Precis(gpu.Ids)); return; }
            a.Mises.Add(m);
        }

        // ---------------------------------------------------------------- Intel

        const string IntelListe = "https://dsadata.intel.com/data/en";

        static void ChercherIntel(Analyse a)
        {
            string json = null;
            using (var z = new ZipArchive(new MemoryStream(Reseau.Octets(IntelListe, Reseau.Intel, null))))
            {
                var e = z.Entries.FirstOrDefault(x => x.Name.Equals("software-configurations.json", StringComparison.OrdinalIgnoreCase));
                if (e == null) throw new InvalidOperationException(L.T("liste illisible", "unreadable list"));
                using (var r = new StreamReader(e.Open(), Encoding.UTF8)) json = r.ReadToEnd();
            }
            a.Mises.AddRange(LireIntel(json, a));
        }

        /// <summary>Même liste que l'assistant Intel : garde, pour chaque périphérique, le paquet le plus récent.</summary>
        public static List<MajPilote> LireIntel(string json, Analyse a)
        {
            var parPilote = new Dictionary<Composant, MajPilote>();
            var connus = new HashSet<Composant>();
            var racine = Json(json);
            foreach (var paquet in Suite(racine is IDictionary<string, object> ? Champ(racine, "SoftwareConfigurations") : racine))
            {
                string nom = Regex.Replace(Chaine(paquet, "Name"), "<[^>]+>|[®™*]", "").Trim();
                if (nom.IndexOf("Killer", StringComparison.OrdinalIgnoreCase) >= 0) continue;   // suite logicielle, pas un simple pilote
                var fichiers = Suite(Champ(paquet, "Files")).Where(f => FichierIntel(Chaine(f, "Url")) && PourCeWindows(Champ(f, "OperatingSystems"), a, false)).ToList();
                if (fichiers.Count == 0) continue;
                foreach (var comp in Suite(Champ(paquet, "Components")))
                {
                    if (!new[] { "Graphics", "Wireless", "Bluetooth" }.Contains(Chaine(comp, "Category")) || !PourCeWindows(Champ(comp, "OperatingSystemOverrides"), a, true)) continue;
                    string v = Chaine(comp, "Version");
                    if (!Regex.IsMatch(v, @"^\d+(\.\d+)+$")) continue;
                    var motifs = Suite(Champ(comp, "DetectionValues")).Select(x => Convert.ToString(x)).ToList();
                    foreach (var p in a.Pilotes.Where(p => motifs.Any(m => Correspond(m, p.Ids))))
                    {
                        // Un pilote d'un autre fournisseur n'a pas la même numérotation.
                        if (p.Etat != Etat.Probleme && p.Fournisseur.IndexOf("intel", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        connus.Add(p);
                        MajPilote deja;
                        if (parPilote.TryGetValue(p, out deja) && Comparer(v, deja.Version) <= 0) continue;
                        var f = fichiers[0];
                        string url = Chaine(f, "Url"), hash = Chaine(f, "Hash"); long taille; long.TryParse(Chaine(f, "Size"), out taille);
                        parPilote[p] = new MajPilote
                        {
                            Source = "Intel", Version = v, Titre = (nom == "" ? L.T("Pilote Intel", "Intel driver") : nom) + " " + v, Taille = taille, Url = url, Domaines = Reseau.Intel,
                            Editeur = "Intel", Empreinte = hash, Sortie = Jour(Chaine(paquet, "DisplayReleaseDate")), Mode = ModeInstall.Programme, Page = PageSure(Chaine(paquet, "Url"), Reseau.Intel), Arguments = ArgumentsIntel(url, Chaine(paquet, "InstallOptions")),
                            CodesOk = new[] { 0 }, CodesRedemarrage = new[] { 3010, 1641, 14 }
                        };
                    }
                }
            }
            foreach (var p in connus.Where(p => p.Etat != Etat.Probleme && Comparer(parPilote[p].Version, p.Version) <= 0)) { a.AJour.UnionWith(Precis(p.Ids)); parPilote.Remove(p); }
            return parPilote.GroupBy(x => x.Value.Url).Select(g =>
            {
                var m = g.First().Value;
                m.Ids = Precis(g.SelectMany(x => x.Key.Ids));
                return m;
            }).ToList();
        }

        static bool FichierIntel(string url) { return Reseau.HoteOfficiel(url, Reseau.Intel) && url.EndsWith(".exe", StringComparison.OrdinalIgnoreCase); }

        /// <summary>Intel nomme les systèmes « windows-11-25h2-64 ». Une version plus récente que la liste prend la dernière connue.</summary>
        static bool PourCeWindows(object liste, Analyse a, bool siVide)
        {
            var l = Suite(liste).Select(x => Convert.ToString(x)).ToList();
            if (l.Count == 0) return siVide;
            string debut = a.Build >= 22000 ? "windows-11-" : "windows-10-";
            if (l.Contains(debut + a.VersionWindows.ToLowerInvariant() + "-64")) return true;
            var v = l.Where(x => x.StartsWith(debut) && x.EndsWith("-64")).Select(x => Semestre(x)).ToList();
            return v.Count > 0 && Semestre(a.VersionWindows) > v.Max();
        }

        /// <summary>« 25H2 » devient 252, pour comparer deux versions de Windows. 0 si absent.</summary>
        static int Semestre(string s)
        {
            var m = Regex.Match(s ?? "", @"\b(\d\d)H(\d)\b", RegexOptions.IgnoreCase);
            return m.Success ? int.Parse(m.Groups[1].Value + m.Groups[2].Value) : 0;
        }

        public static string ArgumentsIntel(string url, string options)
        {
            string f = url.Substring(url.LastIndexOf('/') + 1);
            if (Regex.IsMatch(f, "^WiFi", RegexOptions.IgnoreCase)) return "-q -s";
            // Le paquet Bluetooth a ses propres options : il refuse « -q -s » et redémarrerait le PC sans « /norestart ».
            if (Regex.IsMatch(f, "^BT", RegexOptions.IgnoreCase)) return "/quiet /norestart";
            // Les options viennent du serveur : on n'accepte que des commutateurs simples.
            options = Regex.IsMatch(options ?? "", @"^[A-Za-z\- ]*$") ? (options ?? "").Trim() : "";
            return Regex.IsMatch(options, @"(^| )-s( |$)") ? options : ("-s " + options).Trim();
        }

        // ---------------------------------------------------------------- AMD

        const string AmdPage = "https://www.amd.com/en/support/download/drivers.html";

        public static MajPilote LireAmd(string html)
        {
            var m = Regex.Match(html, @"https://drivers\.amd\.com/[^""'\s<>]*?edition-(\d+\.\d+\.\d+)-minimalsetup[^""'\s<>]*?\.exe", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            return new MajPilote
            {
                Sortie = Jour(Regex.Match(m.Value, @"minimalsetup-(\d{6})", RegexOptions.IgnoreCase).Groups[1].Value),
                Source = "AMD", Version = m.Groups[1].Value, Titre = "AMD Adrenalin " + m.Groups[1].Value + L.T(" (une fenêtre AMD s'ouvrira)", " (an AMD window will open)"), Url = m.Value, Referer = AmdPage,
                Domaines = Reseau.Amd, Editeur = "Advanced Micro Devices", Mode = ModeInstall.Fenetre, Arguments = "", CodesOk = new[] { 0 }, CodesRedemarrage = new[] { 3010, 1641 }
            };
        }

        static void ChercherAmd(Analyse a, Composant gpu)
        {
            var m = LireAmd(Reseau.Texte(AmdPage, Reseau.Amd, null));
            if (m == null) throw new InvalidOperationException(L.T("lien de téléchargement introuvable", "download link not found"));
            if (gpu.Etat != Etat.Probleme && a.VersionAmd != "" && Comparer(m.Version, a.VersionAmd) <= 0) { a.AJour.UnionWith(Precis(gpu.Ids)); return; }
            m.Page = MesPilotes.Nouveautes.PageAmd(m.Version);
            try { m.Nouveautes = MesPilotes.Nouveautes.Amd(Reseau.Texte(m.Page, Reseau.Amd, null)); } catch (Exception) { m.Page = ""; }   // les notes manquent parfois : sans gravité
            m.Ids = Precis(gpu.Ids); a.Mises.Add(m);
        }

        /// <summary>Un lien n'est montré que s'il mène chez le fabricant.</summary>
        static string PageSure(string url, string[] domaines) { return Reseau.HoteOfficiel(url, domaines) ? url : ""; }

        // ---------------------------------------------------------------- Catalogue Microsoft (pilotes déposés par les fabricants)

        const string Catalogue = "https://www.catalog.update.microsoft.com/";

        public class Ligne { public string Id = "", Titre = "", Produits = "", Classe = "", Version = ""; public DateTime? Date; public long Taille; }

        public static List<Ligne> LireCatalogue(string html)
        {
            var r = new List<Ligne>();
            foreach (Match tr in Regex.Matches(html, @"<tr[^>]*\bid=""([0-9a-f\-]{36})_R\d+""[^>]*>(.*?)</tr>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                var c = Regex.Matches(tr.Groups[2].Value, @"<td[^>]*>(.*?)</td>", RegexOptions.IgnoreCase | RegexOptions.Singleline).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
                if (c.Count < 7) continue;
                var l = new Ligne { Id = tr.Groups[1].Value, Titre = Propre(c[1]), Produits = Propre(c[2]), Classe = Propre(c[3]), Version = Propre(c[5]) };
                DateTime d;
                if (DateTime.TryParseExact(Propre(c[4]), "M/d/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) l.Date = d;
                var o = Regex.Match(c[6], @"_originalSize""[^>]*>\s*(\d+)"); if (o.Success) long.TryParse(o.Groups[1].Value, out l.Taille);
                if (!Regex.IsMatch(l.Version, @"^\d+(\.\d+)+$")) { var v = Regex.Match(l.Titre, @"\d+(\.\d+){2,}"); l.Version = v.Success ? v.Value : ""; }
                r.Add(l);
            }
            return r;
        }

        static string Propre(string h) { return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(h, "<[^>]+>", " ")), @"\s+", " ").Trim(); }

        /// <summary>L'identifiant précis (avec SUBSYS) évite de poser le pilote d'un autre modèle de PC.</summary>
        public static string IdPrecis(Composant p)
        {
            return p.Ids.FirstOrDefault(i => Regex.IsMatch(i, @"^(PCI|HDAUDIO|INTELAUDIO)\\.*SUBSYS_[0-9A-F]{8}$", RegexOptions.IgnoreCase))
                ?? p.Ids.FirstOrDefault(i => Regex.IsMatch(i, @"^USB\\VID_[0-9A-F]{4}&PID_[0-9A-F]{4}(&MI_\d\d)?$", RegexOptions.IgnoreCase));
        }

        public static Ligne Choisir(IEnumerable<Ligne> lignes, Composant p, Analyse a)
        {
            string marque = Regex.Match(p.Fournisseur ?? "", @"^[A-Za-z]+").Value;
            // « 10.x » et « 1168.x » sont deux familles différentes : on ne passe pas de l'une à l'autre.
            Func<string, string> famille = v => v.Split('.')[0];
            return lignes.Where(l => l.Version != "" && Produit(l.Produits, a) >= 0
                    && !Regex.IsMatch(l.Titre + " " + l.Classe, @"\b(firmware|bios|uefi)\b", RegexOptions.IgnoreCase)
                    && (p.Etat == Etat.Probleme || (marque.Length > 1 && l.Titre.StartsWith(marque, StringComparison.OrdinalIgnoreCase) && famille(l.Version) == famille(p.Version)
                        && Comparer(l.Version, p.Version) > 0 && !(l.Date.HasValue && p.Date.HasValue && l.Date.Value.Year > 1990 && l.Date < p.Date))))
                .OrderByDescending(l => l.Version, Comparer<string>.Create(Comparer)).ThenByDescending(l => Produit(l.Produits, a)).FirstOrDefault();
        }

        /// <summary>Le fabricant a bien déposé ce pilote pour ce modèle, et celui du PC est au moins aussi récent.</summary>
        public static bool Couvert(IEnumerable<Ligne> lignes, Composant p, Analyse a)
        {
            string marque = Regex.Match(p.Fournisseur ?? "", @"^[A-Za-z]+").Value;
            var l = lignes.Where(x => x.Version != "" && Produit(x.Produits, a) >= 0 && marque.Length > 1 && x.Titre.StartsWith(marque, StringComparison.OrdinalIgnoreCase) && x.Version.Split('.')[0] == p.Version.Split('.')[0]).ToList();
            return p.Etat != Etat.Probleme && p.Version != "" && l.Count > 0 && l.All(x => Comparer(x.Version, p.Version) <= 0);
        }

        /// <summary>-1 si la ligne ne vise pas ce Windows, sinon la version visée (la plus proche est la meilleure).</summary>
        static int Produit(string produits, Analyse a)
        {
            if (Regex.IsMatch(produits, "Windows 10 and later", RegexOptions.IgnoreCase)) return 0;
            if (a.Build < 22000) return Regex.IsMatch(produits, @"Windows 10\b", RegexOptions.IgnoreCase) ? 0 : -1;
            int ici = Semestre(a.VersionWindows);
            var v = Regex.Matches(produits, @"Windows (11|-) Client( S)?,\s*version (\d\dH\d) and later", RegexOptions.IgnoreCase).Cast<Match>().Select(m => Semestre(m.Groups[3].Value)).Where(x => x <= ici).ToList();
            return v.Count == 0 ? -1 : v.Max();
        }

        /// <summary>Un élément du chipset Intel (pilote « 10.1.x »). Son identifiant sans SUBSYS suffit : ce pilote est le même sur toutes les cartes mères.</summary>
        public static string IdChipsetIntel(Composant p)
        {
            if (!p.Classe.Equals("SYSTEM", StringComparison.OrdinalIgnoreCase) || p.Fournisseur.IndexOf("intel", StringComparison.OrdinalIgnoreCase) < 0 || !p.Version.StartsWith("10.1.")) return null;
            var m = p.Ids.Select(i => Regex.Match(i, @"^PCI\\VEN_8086&DEV_[0-9A-F]{4}", RegexOptions.IgnoreCase)).FirstOrDefault(x => x.Success);
            return m == null ? null : m.Value;
        }

        static string IdCatalogue(Composant p) { return p.Etat == Etat.Probleme ? IdPrecis(p) : IdChipsetIntel(p) ?? IdPrecis(p); }

        static readonly string[] ClassesCatalogue = { "MEDIA", "NET", "BLUETOOTH", "HDC", "SCSIADAPTER", "USB", "CAMERA", "IMAGE", "BIOMETRIC" };

        static void ChercherCatalogue(Analyse a, Action<string> dire)
        {
            var aVoir = a.Pilotes.Where(p => IdCatalogue(p) != null && !p.Ids.Any(a.AJour.Contains) && !a.Mises.Any(m => m.Source != "Windows Update" && m.Ids.Intersect(p.Ids, StringComparer.OrdinalIgnoreCase).Any())
                && (p.Etat == Etat.Probleme || (p.Fournisseur.IndexOf("microsoft", StringComparison.OrdinalIgnoreCase) < 0 && (ClassesCatalogue.Contains(p.Classe.ToUpperInvariant()) || IdChipsetIntel(p) != null))))
                .GroupBy(p => IdCatalogue(p), StringComparer.OrdinalIgnoreCase).Select(g => g.First()).OrderBy(p => IdChipsetIntel(p) == null ? 0 : 1).Take(40).ToList();
            int n = 0;
            foreach (var p in aVoir)
            {
                dire(L.T("Catalogue Microsoft (", "Microsoft catalog (") + (++n) + "/" + aVoir.Count + ") : " + p.Nom + "…");
                var lignes = LireCatalogue(Reseau.Texte(Catalogue + "Search.aspx?q=" + Uri.EscapeDataString(IdCatalogue(p)), Reseau.Microsoft, null));
                var l = Choisir(lignes, p, a);
                if (l == null && Couvert(lignes, p, a)) a.Publies.UnionWith(Precis(p.Ids));
                if (l == null) { if (IdChipsetIntel(p) != null) a.AJour.UnionWith(Precis(p.Ids)); continue; }
                var deja = a.Mises.FirstOrDefault(m => m.UpdateId.Equals(l.Id, StringComparison.OrdinalIgnoreCase));
                if (deja != null) { deja.Ids = deja.Ids.Union(Precis(p.Ids), StringComparer.OrdinalIgnoreCase).ToList(); continue; }
                a.Mises.Add(new MajPilote
                {
                    Source = "Catalogue Microsoft", UpdateId = l.Id, Version = l.Version, Titre = p.Nom + " " + l.Version, Classe = l.Classe, Date = l.Date, Sortie = l.Date, Taille = l.Taille,
                    Ids = Precis(p.Ids), Domaines = Reseau.Microsoft, Mode = ModeInstall.Cab, CodesOk = new[] { 0 }, CodesRedemarrage = new[] { 3010, 1641 }
                });
            }
            // Deux lignes de la même version sont souvent le même fichier : son adresse le dira.
            foreach (var m in a.Mises.Where(m => m.Mode == ModeInstall.Cab && a.Mises.Any(x => x != m && x.Mode == ModeInstall.Cab && x.Version == m.Version)))
                try { LireLien(Reseau.Texte(Catalogue + "DownloadDialog.aspx", Reseau.Microsoft, DemandeLien(m.UpdateId)), m); } catch (Exception) { }   // relu au téléchargement
        }

        public static string DemandeLien(string id)
        {
            return "updateIDs=" + Uri.EscapeDataString("[{\"size\":0,\"languages\":\"\",\"uidInfo\":\"" + id + "\",\"updateID\":\"" + id + "\"}]");
        }

        /// <summary>Adresse et empreinte du fichier .cab d'une ligne du catalogue.</summary>
        public static void LireLien(string html, MajPilote m)
        {
            var u = Regex.Matches(html, @"\.files\[\d+\]\.url\s*=\s*'([^']+\.cab)'", RegexOptions.IgnoreCase).Cast<Match>().FirstOrDefault();
            if (u == null) throw new InvalidOperationException(L.T("Lien introuvable dans le catalogue Microsoft.", "Link not found in the Microsoft catalog."));
            m.Url = Regex.Replace(u.Groups[1].Value, "^http://", "https://", RegexOptions.IgnoreCase);
            string prefixe = Regex.Escape(Regex.Match(u.Value, @"^\.files\[\d+\]").Value);
            var h = Regex.Match(html, prefixe + @"\.sha256\s*=\s*'([^']+)'", RegexOptions.IgnoreCase);
            if (!h.Success) h = Regex.Match(html, prefixe + @"\.digest\s*=\s*'([^']+)'", RegexOptions.IgnoreCase);
            if (h.Success) m.Empreinte = h.Groups[1].Value;
        }

        // ---------------------------------------------------------------- Tri entre les sources

        /// <summary>Le fabricant passe avant Windows Update pour un même périphérique.</summary>
        public static void Departager(Analyse a)
        {
            var directs = a.Mises.Where(m => m.Mode != ModeInstall.WindowsUpdate).ToList();
            a.Mises.RemoveAll(m =>
            {
                if (m.Mode != ModeInstall.WindowsUpdate || m.HardwareId == "" || m.Firmware) return false;
                if (a.AJour.Contains(m.HardwareId)) return true;
                return directs.Any(d => d.Ids.Contains(m.HardwareId, StringComparer.OrdinalIgnoreCase));
            });
            // Le réseau en dernier : une coupure ne gêne plus les téléchargements. AMD demande un clic : tout à la fin.
            a.Mises = a.Mises.OrderBy(m => m.Chipset ? 4 : m.Mode == ModeInstall.Fenetre ? 3 : Reseau_(a, m) ? 2 : m.Mode == ModeInstall.Logiciel ? 1 : 0).ToList();
        }

        static bool Reseau_(Analyse a, MajPilote m)
        {
            return a.Pilotes.Any(p => (p.Classe.Equals("NET", StringComparison.OrdinalIgnoreCase) || p.Classe.Equals("BLUETOOTH", StringComparison.OrdinalIgnoreCase))
                && (m.HardwareId != "" ? p.Ids.Contains(m.HardwareId, StringComparer.OrdinalIgnoreCase) : m.Ids.Intersect(p.Ids, StringComparer.OrdinalIgnoreCase).Any()));
        }

        // ---------------------------------------------------------------- Téléchargement et installation

        /// <summary>Dossier où seuls les administrateurs écrivent : personne ne peut échanger un fichier entre le contrôle et le lancement.</summary>
        public static string DossierProtege()
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp", "MyDrivers-" + Guid.NewGuid().ToString("N"));
            var s = new DirectorySecurity();
            s.SetAccessRuleProtection(true, false);
            foreach (var t in new[] { WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalSystemSid })
                s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(t, null), FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            Directory.CreateDirectory(d, s);
            return d;
        }

        /// <summary>Accepte une empreinte SHA-1 ou SHA-256, en hexadécimal ou en base 64.</summary>
        public static bool EmpreinteOk(string fichier, string attendue)
        {
            byte[] voulu;
            if (Regex.IsMatch(attendue, "^([0-9a-fA-F]{40}|[0-9a-fA-F]{64})$"))
                voulu = Enumerable.Range(0, attendue.Length / 2).Select(i => Convert.ToByte(attendue.Substring(i * 2, 2), 16)).ToArray();
            else { try { voulu = Convert.FromBase64String(attendue); } catch (FormatException) { return false; } }
            if (voulu.Length != 20 && voulu.Length != 32) return false;
            using (HashAlgorithm h = voulu.Length == 20 ? (HashAlgorithm)SHA1.Create() : SHA256.Create())
            using (var f = File.OpenRead(fichier)) return h.ComputeHash(f).SequenceEqual(voulu);
        }

        public static int Lancer(string programme, string arguments, bool visible, int minutes)
        {
            using (var p = Process.Start(new ProcessStartInfo(programme, arguments) { UseShellExecute = false, CreateNoWindow = !visible, WorkingDirectory = Path.GetDirectoryName(programme) }))
            {
                if (!p.WaitForExit(minutes * 60000)) throw new TimeoutException(L.T("L'installation dure depuis plus de ", "The installation has been running for over ") + minutes + L.T(" minutes. Elle continue peut-être en arrière-plan.", " minutes. It may still be running in the background."));
                return p.ExitCode;
            }
        }

        static string Systeme(string exe) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), exe); }

        /// <summary>Télécharge dans son propre sous-dossier et rend le chemin du fichier.</summary>
        public static string Telecharger(MajPilote m, string dossier, Action<long, long> avance)
        {
            if (m.Mode == ModeInstall.Cab && m.Url == "")
                LireLien(Reseau.Texte(Catalogue + "DownloadDialog.aspx", Reseau.Microsoft, DemandeLien(m.UpdateId)), m);
            string sous = Path.Combine(dossier, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(sous);
            try
            {
                avance(0, 0);
                string f = Path.Combine(sous, m.Mode == ModeInstall.Cab ? "pilote.cab" : m.Mode == ModeInstall.Zip ? "pilote.zip" : NomFichier(m.Url));
                Reseau.Fichier(m.Url, m.Domaines, m.Referer, f, avance);
                return f;
            }
            catch (Exception) { try { Directory.Delete(sous, true); } catch (Exception) { } throw; }
        }

        /// <summary>Contrôle puis installe un fichier téléchargé. Renvoie vrai si un redémarrage est nécessaire.</summary>
        public static bool Poser(MajPilote m, string f, Action<string, double> dire)
        {
            string sous = Path.GetDirectoryName(f);
            dire(L.T("Vérification", "Checking"), 0.6);
            if (m.Empreinte != "" && !EmpreinteOk(f, m.Empreinte)) throw new InvalidOperationException(L.T("Le fichier téléchargé est abîmé ou modifié : il n'a pas été lancé.", "The downloaded file is damaged or modified: it was not run."));

            int code;
            if (m.Mode == ModeInstall.Cab || m.Mode == ModeInstall.Zip)
            {
                string x = Path.Combine(sous, "x"); Directory.CreateDirectory(x);
                dire(L.T("Installation", "Installing"), 0.7);
                if (m.Mode == ModeInstall.Zip) Deballer(f, x);
                else if (Lancer(Systeme("expand.exe"), "-F:* \"" + f + "\" \"" + x + "\"", false, 10) != 0) throw new InvalidOperationException(L.T("Archive illisible.", "Unreadable archive."));
                // pnputil refuse les pilotes non signés et garde l'ancien s'il convient mieux.
                code = Lancer(Systeme("pnputil.exe"), "/add-driver \"" + Path.Combine(x, "*.inf") + "\" /subdirs /install", false, 20);
                if (code == 259 && m.Mode == ModeInstall.Zip) return false;   // plusieurs pilotes dans l'archive : c'est la version relue qui compte
                if (code == 259 && Moteur.VersionPosee(m)) return false;   // déjà posé, par un autre fichier du même lot
                if (code == 259) throw new Refus(L.T("Windows garde le pilote actuel, qui convient mieux. Il n'y a rien à faire.", "Windows keeps the current driver, which fits better. Nothing to do."));
            }
            else
            {
                Signature.Exiger(f, m.Editeur);
                dire(m.Mode == ModeInstall.Fenetre ? L.T("Suis la fenêtre du fabricant", "Follow the manufacturer's window") : L.T("Installation (l'écran peut clignoter)", "Installing (the screen may flicker)"), 0.7);
                code = Lancer(f, m.Arguments, m.Mode == ModeInstall.Fenetre, m.Mode == ModeInstall.Fenetre ? 120 : 45);
            }
            if (m.CodesRedemarrage.Contains(code)) return true;
            if (!m.CodesOk.Contains(code)) throw new InvalidOperationException(L.T("L'installateur a renvoyé l'erreur ", "The installer returned error ") + code + ".");
            return false;
        }

        /// <summary>Sort l'archive sans jamais écrire hors du dossier prévu.</summary>
        public static void Deballer(string zip, string dossier)
        {
            string racine = Path.GetFullPath(dossier).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar; bool inf = false;
            using (var z = new ZipArchive(File.OpenRead(zip)))
                foreach (var e in z.Entries)
                {
                    if (e.Name == "") continue;
                    string c = Path.GetFullPath(Path.Combine(racine, e.FullName));
                    if (!c.StartsWith(racine, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException(L.T("Archive piégée : rien n'a été installé.", "Unsafe archive: nothing was installed."));
                    Directory.CreateDirectory(Path.GetDirectoryName(c));
                    using (var s = e.Open()) using (var t = new FileStream(c, FileMode.Create)) s.CopyTo(t);
                    inf |= c.EndsWith(".inf", StringComparison.OrdinalIgnoreCase);
                }
            if (!inf) throw new InvalidOperationException(L.T("Aucun pilote dans l'archive.", "No driver in the archive."));
        }

        public static string NomFichier(string url)
        {
            string n = Regex.Replace(Path.GetFileName(new Uri(url).AbsolutePath), @"[^A-Za-z0-9._\-]", "_");
            return n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? n : "installateur.exe";
        }
    }
}
