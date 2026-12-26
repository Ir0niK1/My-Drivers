using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace MesPilotes
{
    /// <summary>Ne pas déranger : pas d'installation pendant un jeu ou sur batterie.</summary>
    public static class Calme
    {
        [DllImport("shell32.dll")]
        static extern int SHQueryUserNotificationState(out int etat);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(int droits, bool heritage, int id);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageNameW(IntPtr p, int options, StringBuilder nom, ref int taille);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr h);

        /// <summary>Jeu, film ou présentation en plein écran.</summary>
        public static bool PleinEcran()
        {
            try { int e; return SHQueryUserNotificationState(out e) == 0 && (e == 2 || e == 3 || e == 4); }
            catch (Exception) { return false; }
        }

        public static bool SurBatterie()
        {
            var p = SystemInformation.PowerStatus;
            return p.PowerLineStatus == PowerLineStatus.Offline && (p.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0;
        }

        /// <summary>Vrai si ce programme est rangé dans le dossier de jeux d'une boutique connue.</summary>
        public static bool EstUnJeu(string chemin)
        {
            return Regex.IsMatch(chemin ?? "", @"\\(steamapps\\common|Epic Games|Riot Games|XboxGames|GOG Galaxy\\Games|GOG Games|Ubisoft Game Launcher\\games|EA Games|Battle\.net\\Games)\\", RegexOptions.IgnoreCase)
                && !Regex.IsMatch(chemin, @"\\(Epic Games\\(Launcher|Epic Online Services)|Riot Games\\Riot Client|steamapps\\common\\(wallpaper_engine|SteamVR|Steamworks Shared))\\", RegexOptions.IgnoreCase);
        }

        static string Chemin(int id)
        {
            IntPtr h = OpenProcess(0x1000, false, id); if (h == IntPtr.Zero) return "";
            try { var s = new StringBuilder(1024); int n = s.Capacity; return QueryFullProcessImageNameW(h, 0, s, ref n) ? s.ToString() : ""; }
            finally { CloseHandle(h); }
        }

        /// <summary>Nom du jeu ouvert, ou vide.</summary>
        public static string Jeu()
        {
            foreach (var p in Process.GetProcesses())
                using (p)
                    try { if (p.MainWindowHandle != IntPtr.Zero && EstUnJeu(Chemin(p.Id))) return p.MainWindowTitle == "" ? p.ProcessName : p.MainWindowTitle; }
                    catch (Exception) { }
            return "";
        }

        /// <summary>Pourquoi il vaut mieux attendre avant la prochaine installation. Vide si tout va bien.</summary>
        public static string Raison(bool jeuxAussi)
        {
            if (SurBatterie()) return L.T("Le PC est passé sur batterie : j'ai arrêté là. Branche-le, puis relance.", "The PC switched to battery, so I stopped there. Plug it in, then start again.");
            string j = jeuxAussi ? Jeu() : "";
            return j == "" ? "" : L.T("Un jeu s'est ouvert (", "A game was opened (") + j + L.T(") : j'ai arrêté là. Relance quand tu as fini.", "), so I stopped there. Start again when you're done.");
        }
    }

    public class Evenement { public string Date = "", Nom = "", Source = "", Avant = "", Apres = "", Resultat = "", Cle = "", Raison = ""; public bool Ok, Definitif; }

    /// <summary>Tout ce que l'application a installé ou remis.</summary>
    public static class Historique
    {
        static string Fichier { get { return Path.Combine(Dossiers.Racine, "historique.json"); } }

        public static List<Evenement> Lire()
        {
            try { return new JavaScriptSerializer().Deserialize<List<Evenement>>(File.ReadAllText(Fichier, Encoding.UTF8)) ?? new List<Evenement>(); }
            catch (Exception) { return new List<Evenement>(); }
        }

        public static void Noter(Evenement e)
        {
            try
            {
                e.Date = L.Heure(DateTime.Now);
                var l = Lire(); l.Insert(0, e);
                Dossiers.Preparer(); File.WriteAllText(Fichier, new JavaScriptSerializer().Serialize(l.Take(300).ToList()), new UTF8Encoding(false));
            }
            catch (Exception) { }   // l'historique ne doit jamais faire échouer une installation
        }

        public static string Phrase(Evenement e)
        {
            string v = e.Apres == "" ? "" : e.Avant == "" || e.Avant.StartsWith("<") ? "version " + e.Apres : e.Avant + L.T(" vers ", " to ") + e.Apres;
            return string.Join(", ", new[] { e.Date, v, e.Resultat }.Where(x => x != ""));
        }
    }

    /// <summary>Le résumé à envoyer à quelqu'un qui aide, sans rien de personnel.</summary>
    public static class Aide
    {
        /// <summary>Un appareil Bluetooth ou un téléphone porte souvent le prénom de son propriétaire.</summary>
        public static string Nom(Composant c)
        {
            var ids = Ids(c);
            if (ids.Any(i => i.StartsWith("BTH", StringComparison.OrdinalIgnoreCase))) return L.T("Appareil Bluetooth", "Bluetooth device");
            return EstPersonnel(c) ? L.T("Appareil connecté", "Connected device") : c.Nom;
        }

        static List<string> Ids(Composant c) { return c.Membres.Select(m => m.DeviceId).Concat(new[] { c.DeviceId }).ToList(); }

        public static bool EstPersonnel(Composant c) { return Ids(c).Any(i => Regex.IsMatch(i, @"^(BTH|SWD\\(DAF|WPDBUSENUM|PRINTENUM|MMDEVAPI))", RegexOptions.IgnoreCase)); }

        public static string Nettoyer(string s, string utilisateur, string machine, string profil)
        {
            if (!string.IsNullOrEmpty(profil)) s = Regex.Replace(s, Regex.Escape(profil), L.T("[dossier personnel]", "[personal folder]"), RegexOptions.IgnoreCase);
            foreach (string x in new[] { machine, utilisateur })
                if (!string.IsNullOrEmpty(x) && x.Length > 2) s = Regex.Replace(s, @"(?<!\w)" + Regex.Escape(x) + @"(?!\w)", L.T("[nom]", "[name]"), RegexOptions.IgnoreCase);
            return s;
        }

        public static string Resume(Analyse a, string bilan, List<Evenement> histoire)
        {
            var s = new StringBuilder(Moteur.Rapport(a));
            if (histoire.Count > 0) { s.AppendLine(); s.AppendLine(L.T("Dernières installations :", "Latest installations:")); foreach (var e in histoire.Take(15)) s.AppendLine("- " + e.Nom + L.T(" : ", ": ") + Historique.Phrase(e)); }
            if (bilan != "") { s.AppendLine(); s.AppendLine(L.T("Dernier résultat :", "Latest result:")); s.AppendLine(bilan); }
            if (!string.IsNullOrEmpty(Film.Souci)) s.AppendLine(L.T("Vidéo de la route : ", "Road video: ") + Film.Souci);
            if (Peinture.Incidents.Length > 0) { s.AppendLine(); s.AppendLine(L.T("Affichage :", "Display:")); foreach (var i in Peinture.Incidents) s.AppendLine("- " + i); }
            return Nettoyer(s.ToString(), Environment.UserName, Environment.MachineName, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        }
    }
}
