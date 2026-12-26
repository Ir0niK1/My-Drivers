using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MesPilotes
{
    /// <summary>
    /// Pilotes de carte mère. ASUS publie une liste lisible par une application.
    /// MSI et Gigabyte bloquent tout ce qui n'est pas un navigateur : on garde leur outil officiel.
    /// </summary>
    public static class CarteMere
    {
        const string Api = "https://www.asus.com/support/api/product.asmx/", Fichiers = "https://dlcdnets.asus.com";

        public static bool EstAsus(Analyse a) { return a.FabricantCarte.IndexOf("asus", StringComparison.OrdinalIgnoreCase) >= 0 && a.ModeleCarte != ""; }

        static object Demander(string suite)
        {
            var o = Fabricants.Json(Reseau.Texte(Api + suite, Reseau.Asus, null));
            return Fabricants.Champ(o, "Result");
        }

        public static void ChercherAsus(Analyse a)
        {
            string id = null, hash = "";
            var series = Fabricants.Champ(Fabricants.Champ(Demander("GetPDLevel?website=global&type=1&typeid=1156&productflag=0"), "ProductLevel"), "Products");
            foreach (var s in Fabricants.Suite(Fabricants.Champ(series, "Items")))
            {
                var p = TrouverCarte(Demander("GetPDLevel?website=global&type=2&typeid=" + Uri.EscapeDataString(Fabricants.Chaine(s, "Id")) + "&productflag=1"), a.ModeleCarte);
                if (p == null) continue;
                id = Fabricants.Chaine(p, "PDId"); hash = Fabricants.Chaine(p, "PDHashedId"); break;
            }
            if (string.IsNullOrEmpty(id)) throw new InvalidOperationException(L.T("carte « ", "card “") + a.ModeleCarte + L.T(" » absente de sa liste", "” is not on its list"));
            var liste = Demander("GetPDDrivers?website=global&pdid=" + Uri.EscapeDataString(id) + "&pdhashedid=" + Uri.EscapeDataString(hash) + "&model=" + Uri.EscapeDataString(a.ModeleCarte)
                + "&osid=" + (a.Build >= 22000 ? "52" : "45") + "&cpu=");
            Ajouter(liste, a);
            a.DernierBios = LireBios(Demander("GetPDBIOS?website=global&pdid=" + Uri.EscapeDataString(id) + "&pdhashedid=" + Uri.EscapeDataString(hash) + "&model=" + Uri.EscapeDataString(a.ModeleCarte) + "&cpu="));
        }

        /// <summary>La version de BIOS publiée la plus récente, hors versions d'essai. Sert à prévenir : elle n'est jamais téléchargée.</summary>
        public static string LireBios(object resultat)
        {
            return Fabricants.Suite(Fabricants.Champ(resultat, "Obj")).Where(g => Fabricants.Chaine(g, "Name") == "BIOS").SelectMany(g => Fabricants.Suite(Fabricants.Champ(g, "Files")))
                .Where(f => Fabricants.Chaine(f, "IsRelease") == "1").Select(f => Fabricants.Chaine(f, "Version").Trim()).Where(v => Regex.IsMatch(v, @"^\d{3,5}$")).OrderByDescending(int.Parse).FirstOrDefault() ?? "";
        }

        /// <summary>Le nom doit être exactement celui de la carte : « WIFI » ou « II » changent les composants.</summary>
        public static object TrouverCarte(object resultat, string modele)
        {
            return Fabricants.Suite(Fabricants.Champ(resultat, "Product")).FirstOrDefault(p => Fabricants.Chaine(p, "PDName").Trim().Equals(modele.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        static readonly Dictionary<string, string> Classes = new Dictionary<string, string>
        { { "Audio", "MEDIA" }, { "LAN", "NET" }, { "Wireless", "NET" }, { "Bluetooth", "BLUETOOTH" } };

        /// <summary>Le fabricant de la puce, d'après son identifiant.</summary>
        public static string Puce(Composant p)
        {
            foreach (var x in new[] { "VEN_10EC|VID_0BDA|Realtek", "VEN_14C3|VID_0E8D|MediaTek", "VEN_8086|VID_8087|Intel", "VEN_168C|VEN_17CB|Qualcomm", "VEN_1D6A|VEN_1D6A|Marvell" })
            {
                var t = x.Split('|');
                if (p.Ids.Any(i => i.IndexOf(t[0], StringComparison.OrdinalIgnoreCase) >= 0 || i.IndexOf(t[1], StringComparison.OrdinalIgnoreCase) >= 0)) return t[2];
            }
            return "";
        }

        /// <summary>Vrai si ce fichier d'ASUS peut remplacer le pilote de ce périphérique.</summary>
        public static bool Convient(string categorie, string titre, string version, Composant p)
        {
            string classe, puce = Puce(p);
            if (!Classes.TryGetValue(categorie, out classe) || !p.Classe.Equals(classe, StringComparison.OrdinalIgnoreCase) || p.Etat == Etat.Probleme || puce == "") return false;
            if (p.Fournisseur.IndexOf(puce, StringComparison.OrdinalIgnoreCase) < 0) return false;
            if (titre.IndexOf(puce, StringComparison.OrdinalIgnoreCase) < 0 && !(puce == "Realtek" && Regex.IsMatch(titre, @"\bRTL ?\d", RegexOptions.IgnoreCase))) return false;
            string famille = version.Split('.')[0];
            // Réseau Realtek : 1168.x, 1125.x, 1126.x portent le numéro de la puce.
            if (categorie == "LAN" && puce == "Realtek" && Regex.IsMatch(famille, "^1(168|125|126)$")) return p.Ids.Any(i => i.IndexOf("DEV_8" + famille.Substring(1), StringComparison.OrdinalIgnoreCase) >= 0);
            var x = version.Split('.'); var y = p.Version.Split('.');
            return x.Length > 2 && y.Length > 2 && x[0] == y[0] && (categorie != "Audio" || x[1] == y[1]);
        }

        public static void Ajouter(object resultat, Analyse a)
        {
            var parFichier = new Dictionary<string, MajPilote>();
            foreach (var p in a.Pilotes.Where(p => !p.Ids.Any(a.AJour.Contains) && !a.Mises.Any(m => m.Mode != ModeInstall.WindowsUpdate && m.Ids.Intersect(p.Ids, StringComparer.OrdinalIgnoreCase).Any())).ToList())
            {
                object mieux = null; string version = "", cat = "";
                foreach (var g in Fabricants.Suite(Fabricants.Champ(resultat, "Obj")))
                    foreach (var f in Fabricants.Suite(Fabricants.Champ(g, "Files")))
                    {
                        string v = Fabricants.Chaine(f, "Version").Trim().TrimStart('V', 'v');
                        if (!Regex.IsMatch(v, @"^\d+(\.\d+)+$") || Fabricants.Chaine(f, "IsRelease") == "0" || !Convient(Fabricants.Chaine(g, "Name"), Fabricants.Chaine(f, "Title"), v, p)) continue;
                        if (mieux == null || Fabricants.Comparer(v, version) > 0) { mieux = f; version = v; cat = Fabricants.Chaine(g, "Name"); }
                    }
                if (mieux == null) continue;
                if (Fabricants.Comparer(version, p.Version) <= 0) { a.AJour.UnionWith(Fabricants.Precis(p.Ids)); continue; }
                string url = Adresse(Fabricants.Chaine(Fabricants.Champ(mieux, "DownloadUrl"), "Global")), sha = Fabricants.Chaine(mieux, "sha256");
                if (url == null || !Regex.IsMatch(sha, "^[0-9A-Fa-f]{64}$")) continue;   // sans empreinte publiée, on s'abstient
                MajPilote m;
                if (parFichier.TryGetValue(url, out m)) { m.Ids = m.Ids.Union(Fabricants.Precis(p.Ids), StringComparer.OrdinalIgnoreCase).ToList(); continue; }
                m = new MajPilote
                {
                    Source = "ASUS", Version = version, Titre = p.Nom + " " + version, Url = url, Domaines = Reseau.Asus, Empreinte = sha, Sortie = Fabricants.Jour(Fabricants.Chaine(mieux, "ReleaseDate")), Mode = ModeInstall.Zip,
                    Taille = Taille(Fabricants.Chaine(mieux, "FileSize")), Ids = Fabricants.Precis(p.Ids), CodesOk = new[] { 0 }, CodesRedemarrage = new[] { 3010, 1641 }
                };
                parFichier[url] = m; a.Mises.Add(m);
            }
        }

        public static string Adresse(string s)
        {
            int q = s.IndexOf('?'); if (q >= 0) s = s.Substring(0, q);
            if (s.StartsWith("/")) s = Fichiers + s;
            return s.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && Reseau.HoteOfficiel(s, Reseau.Asus) ? s : null;
        }

        static long Taille(string s)
        {
            var m = Regex.Match(s, @"^([\d.]+)\s*(KB|MB|GB)$", RegexOptions.IgnoreCase); double n;
            if (!m.Success || !double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out n)) return 0;
            return (long)(n * (m.Groups[2].Value.ToUpperInvariant() == "GB" ? 1073741824d : m.Groups[2].Value.ToUpperInvariant() == "MB" ? 1048576d : 1024d));
        }

        // ---------------------------------------------------------------- Chipset AMD, quelle que soit la carte mère

        const string AmdPage = "https://www.amd.com/en/support/downloads/drivers.html/chipsets/am5/b650.html";

        public static bool ChipsetAmd(Analyse a)
        {
            return a.Composants.Any(c => c.Categorie == "Processeur" && Regex.IsMatch(c.Nom, @"\b(Ryzen|Threadripper)\b", RegexOptions.IgnoreCase))
                && a.Pilotes.Any(p => p.Classe.Equals("SYSTEM", StringComparison.OrdinalIgnoreCase) && p.Ids.Any(i => i.StartsWith(@"PCI\VEN_1022", StringComparison.OrdinalIgnoreCase)));
        }

        public static MajPilote LireChipsetAmd(string html)
        {
            var m = Regex.Match(html, @"https://drivers\.amd\.com/drivers/amd_chipset_software_(\d+(?:\.\d+)+)\.exe", RegexOptions.IgnoreCase);
            var j = Regex.Match(m.Success ? html.Substring(0, m.Index) : "", @"Release Date\s*</strong>[^0-9]{0,200}(\d{4}-\d\d-\d\d)", RegexOptions.IgnoreCase | RegexOptions.RightToLeft);
            return !m.Success ? null : new MajPilote
            {
                Sortie = Fabricants.Jour(j.Groups[1].Value),
                Source = "AMD", Chipset = true, Version = m.Groups[1].Value, Titre = L.T("Chipset AMD ", "AMD chipset ") + m.Groups[1].Value + L.T(" (une fenêtre AMD s'ouvrira)", " (an AMD window will open)"), Url = m.Value, Referer = AmdPage,
                Domaines = Reseau.Amd, Editeur = "Advanced Micro Devices", Mode = ModeInstall.Fenetre, CodesOk = new[] { 0 }, CodesRedemarrage = new[] { 3010, 1641 }
            };
        }

        public static void ChercherChipsetAmd(Analyse a)
        {
            var m = LireChipsetAmd(Reseau.Texte(AmdPage, Reseau.Amd, null));
            if (m == null) throw new InvalidOperationException(L.T("lien du chipset introuvable", "chipset link not found"));
            var ids = Fabricants.Precis(a.Pilotes.Where(p => p.Classe.Equals("SYSTEM", StringComparison.OrdinalIgnoreCase)).SelectMany(p => p.Ids).Where(i => i.StartsWith(@"PCI\VEN_1022", StringComparison.OrdinalIgnoreCase)));
            if (a.VersionChipsetAmd != "" && Fabricants.Comparer(m.Version, a.VersionChipsetAmd) <= 0) { a.AJour.UnionWith(ids); return; }
            m.Ids = ids; a.Mises.Add(m);
        }
    }
}
