using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Win32;

namespace MesPilotes
{
    /// <summary>Français ou anglais. Dans le code, les deux textes sont côte à côte : L.T("français", "anglais").</summary>
    public static class L
    {
        const string Cle = @"Software\My Drivers";
        public static bool Anglais = Depart();

        /// <summary>Le choix fait dans l'application, sinon la langue de Windows : français si Windows est en français, anglais partout ailleurs.</summary>
        static bool Depart()
        {
            string c = Reglage("Langue");
            return c == "" ? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "fr" : c == "en";
        }

        public static void Choisir(bool anglais) { Anglais = anglais; Regler("Langue", anglais ? "en" : "fr"); }

        public static string Reglage(string nom)
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(Cle)) return k == null ? "" : Convert.ToString(k.GetValue(nom, "")); } catch (Exception) { return ""; }
        }
        public static void Regler(string nom, string valeur)
        {
            try { using (var k = Registry.CurrentUser.CreateSubKey(Cle)) k.SetValue(nom, valeur); } catch (Exception) { }
        }

        public static string T(string francais, string anglais) { return Anglais ? anglais : francais; }

        public static string Jour(DateTime d) { return d.ToString(T("dd/MM/yyyy", "d MMM yyyy"), CultureInfo.InvariantCulture); }
        public static string Heure(DateTime d) { return Jour(d) + d.ToString(" HH:mm", CultureInfo.InvariantCulture); }

        /// <summary>Relit ce qu'a écrit Heure, dans une langue ou dans l'autre.</summary>
        public static DateTime? LireHeure(string s)
        {
            DateTime d; return DateTime.TryParseExact(s, new[] { "dd/MM/yyyy HH:mm", "d MMM yyyy HH:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : (DateTime?)null;
        }

        // Les catégories et les sources servent aussi de repères dans le code : elles y restent en français et sont traduites à l'affichage.
        static readonly Dictionary<string, string> Mots = new Dictionary<string, string>
        {
            { "Carte graphique", "Graphics card" }, { "Son", "Sound" }, { "Réseau", "Network" }, { "Chipset et carte mère", "Chipset and motherboard" }, { "Stockage", "Storage" },
            { "Imprimante", "Printer" }, { "Empreinte / visage", "Fingerprint / face" }, { "Souris, clavier, manette", "Mouse, keyboard, gamepad" }, { "Micrologiciel", "Firmware" },
            { "Processeur", "Processor" }, { "Carte mère", "Motherboard" }, { "Mémoire", "Memory" }, { "Disque", "Drive" }, { "Autre", "Other" },
            { "Logiciel", "App" }, { "Catalogue Microsoft", "Microsoft catalog" }, { "Chipset AMD", "AMD chipset" }
        };

        public static string Nom(string mot) { string m; return Anglais && Mots.TryGetValue(mot, out m) ? m : mot; }
    }
}
