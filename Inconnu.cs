using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace MesPilotes
{
    /// <summary>
    /// Donne un vrai nom à un appareil sans pilote, d'après ses numéros de fabricant et de modèle.
    /// Listes publiques pci.ids et usb.ids, rangées dans l'application : rien n'est envoyé sur Internet.
    /// </summary>
    public static class Inconnu
    {
        /// <summary>{ fabricant, modèle }, vides si la liste ne les connaît pas.</summary>
        public static string[] Chercher(TextReader liste, string fabricant, string modele)
        {
            string f = "", l; bool dedans = false;
            while ((l = liste.ReadLine()) != null)
            {
                if (l.Length < 6 || l[0] == '#') continue;
                if (l[0] != '\t')
                {
                    if (dedans) break;
                    if (l.StartsWith("C ", StringComparison.Ordinal)) break;   // les fabricants sont finis
                    if (l.StartsWith(fabricant + " ", StringComparison.OrdinalIgnoreCase)) { dedans = true; f = l.Substring(4).Trim(); }
                }
                else if (dedans && l[1] != '\t' && l.Substring(1).StartsWith(modele + " ", StringComparison.OrdinalIgnoreCase)) return new[] { f, l.Substring(5).Trim() };
            }
            return new[] { f, "" };
        }

        static string[] Chercher(string fichier, string fabricant, string modele)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(fichier))
                return s == null ? new[] { "", "" } : Chercher(new StreamReader(s, Encoding.UTF8), fabricant, modele);
        }

        /// <summary>« Realtek Semiconductor Co., Ltd. » devient « Realtek ».</summary>
        public static string Marque(string f)
        {
            f = Regex.Replace(f, @"\s*\[.*?\]", "");
            return Regex.Replace(f, @"[\s,]+(Semiconductor|Corporation|Corp|Co|Inc|Ltd|Limited|Technology|Technologies|Electronics|Systems|LLC|GmbH|AG|International|Micro Devices)\b.*$", "", RegexOptions.IgnoreCase).Trim();
        }

        /// <summary>Un nom lisible, ou vide si rien n'est sûr.</summary>
        public static string Nom(Composant c)
        {
            var pci = c.Ids.Select(i => Regex.Match(i, @"^PCI\\VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})", RegexOptions.IgnoreCase)).FirstOrDefault(m => m.Success);
            var usb = c.Ids.Select(i => Regex.Match(i, @"^USB\\VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", RegexOptions.IgnoreCase)).FirstOrDefault(m => m.Success);
            var x = pci ?? usb; if (x == null) return "";
            var r = Chercher(pci != null ? "pci.ids" : "usb.ids", x.Groups[1].Value, x.Groups[2].Value);
            if (r[0] == "") return "";
            var joli = Regex.Match(r[1], @"\[(.+)\]");   // « GB205 [GeForce RTX 5070] » : le nom de vente est entre crochets
            string modele = joli.Success ? joli.Groups[1].Value : r[1];
            return Marque(r[0]) + " " + (modele != "" ? modele : L.T("(modèle ", "(model ") + x.Groups[2].Value.ToUpperInvariant() + ")");
        }

        /// <summary>La famille de l'appareil, annoncée par l'appareil lui-même.</summary>
        public static string Famille(Composant c)
        {
            var m = c.Ids.Select(i => Regex.Match(i, @"&CC_([0-9A-F]{4})", RegexOptions.IgnoreCase)).FirstOrDefault(x => x.Success);
            string cc = m == null ? "" : m.Groups[1].Value.ToUpperInvariant();
            if (cc.StartsWith("02")) return "Réseau";
            if (cc.StartsWith("04")) return "Son";
            if (cc.StartsWith("01")) return "Stockage";
            if (cc == "0C03") return "USB";
            if (cc.StartsWith("03")) return "Carte graphique";
            return cc.StartsWith("05") || cc.StartsWith("06") || cc.StartsWith("07") || cc.StartsWith("08") || cc.StartsWith("0C") || cc.StartsWith("11") ? "Chipset et carte mère" : c.Categorie;
        }

        /// <summary>Seulement pour un appareil sans pilote : les autres ont déjà un bon nom.</summary>
        public static void Identifier(Composant c, int panne)
        {
            if (panne != 28) return;
            try { string n = Nom(c); if (n != "") { c.Nom = n; c.Identifie = true; } if (c.Categorie == "Autre") c.Categorie = Famille(c); } catch (Exception) { }
        }
    }
}
