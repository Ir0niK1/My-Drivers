using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace MesPilotes
{
    /// <summary>Joue en boucle un fichier audio choisi sur le PC. Aucun morceau n'est fourni avec l'application.</summary>
    public class Musique
    {
        const string Cle = @"Software\My Drivers";
        public const string PageNightcall = "https://kavinsky.bandcamp.com/track/nightcall";
        dynamic lecteur;

        public bool EnLecture { get; private set; }

        public string Fichier
        {
            get { string f = Lire("Musique"); return f != "" && File.Exists(f) ? f : Trouver(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)); }
            set { Ecrire("Musique", value); }
        }
        public bool Coupee { get { return Lire("Coupee") == "1"; } set { Ecrire("Coupee", value ? "1" : "0"); } }

        /// <summary>Sans choix à la main : le premier fichier audio du dossier Musique dont le nom contient « Nightcall ».</summary>
        public static string Trouver(string dossier)
        {
            var file = new Queue<KeyValuePair<string, int>>();
            if (!string.IsNullOrEmpty(dossier)) file.Enqueue(new KeyValuePair<string, int>(dossier, 0));
            for (int vus = 0; file.Count > 0 && vus < 2000; vus++)
            {
                var d = file.Dequeue();
                try
                {
                    foreach (var f in Directory.GetFiles(d.Key).OrderBy(x => x))
                        if (Path.GetFileName(f).IndexOf("nightcall", StringComparison.OrdinalIgnoreCase) >= 0 && Audio.Contains(Path.GetExtension(f).ToLowerInvariant())) return f;
                    if (d.Value < 3) foreach (var s in Directory.GetDirectories(d.Key)) file.Enqueue(new KeyValuePair<string, int>(s, d.Value + 1));
                }
                catch (Exception) { }   // dossier interdit : on passe au suivant
            }
            return "";
        }
        static readonly string[] Audio = { ".m4a", ".mp3", ".wav", ".wma", ".flac", ".aac" };

        static string Lire(string nom)
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(Cle)) return k == null ? "" : Convert.ToString(k.GetValue(nom, "")); } catch (Exception) { return ""; }
        }
        static void Ecrire(string nom, string valeur)
        {
            try { using (var k = Registry.CurrentUser.CreateSubKey(Cle)) k.SetValue(nom, valeur); } catch (Exception) { }
        }

        /// <summary>Lance le fichier choisi. Renvoie faux si Windows n'a pas de lecteur (éditions N) ou pas de fichier.</summary>
        public bool Jouer()
        {
            Arreter();
            string f = Fichier;
            if (f == "") return false;
            try
            {
                Type t = Type.GetTypeFromProgID("WMPlayer.OCX");
                if (t == null) return false;
                lecteur = Activator.CreateInstance(t);
                lecteur.settings.volume = 60;
                lecteur.settings.setMode("loop", true);
                lecteur.settings.enableErrorDialogs = false;
                lecteur.URL = f;
                lecteur.controls.play();
                return EnLecture = true;
            }
            catch (Exception) { Arreter(); return false; }
        }

        /// <summary>Vrai si le lecteur a refusé le fichier (à demander quelques secondes après Jouer).</summary>
        public bool Refuse()
        {
            try { return EnLecture && (int)lecteur.Error.errorCount > 0; } catch (Exception) { return true; }
        }

        public void Arreter()
        {
            try { if (lecteur != null) { lecteur.controls.stop(); lecteur.close(); } } catch (Exception) { }
            lecteur = null; EnLecture = false;
        }
    }
}
