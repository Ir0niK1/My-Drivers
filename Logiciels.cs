using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MesPilotes
{
    /// <summary>Mises à jour des logiciels par winget, l'outil officiel de Windows.</summary>
    public static class Logiciels
    {
        // Logiciels de tous les jours, mis à jour d'office. Les autres (outils de développement, bases de données...) sont à cocher.
        static readonly string[] Courants =
        {
            "Google.Chrome", "Mozilla.Firefox", "Mozilla.Thunderbird", "Microsoft.Edge", "Brave.Brave", "Opera.Opera", "Opera.OperaGX", "Vivaldi.Vivaldi",
            "Discord.Discord", "Valve.Steam", "EpicGames.EpicGamesLauncher", "ElectronicArts.EADesktop", "Ubisoft.Connect", "GOG.Galaxy", "Logitech.GHUB",
            "VideoLAN.VLC", "OBSProject.OBSStudio", "Audacity.Audacity", "GIMP.GIMP", "7zip.7zip", "RARLab.WinRAR", "Notepad++.Notepad++",
            "Zoom.Zoom", "Telegram.TelegramDesktop", "OpenWhisperSystems.Signal", "Adobe.Acrobat.Reader", "TheDocumentFoundation.LibreOffice", "Microsoft.VCRedist"
        };

        public static bool Courant(string id)
        {
            return Courants.Any(c => id.Equals(c, StringComparison.OrdinalIgnoreCase) || id.StartsWith(c + ".", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// winget rangé dans Program Files\WindowsApps. Le raccourci habituel est dans un dossier que n'importe quel
        /// programme peut modifier : on ne le lance pas avec les droits administrateur.
        /// </summary>
        public static string Winget()
        {
            string racine = Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps") + "\\";
            var dossiers = new List<string>();
            try { dossiers.AddRange(Directory.GetDirectories(racine, "Microsoft.DesktopAppInstaller_*__8wekyb3d8bbwe")); } catch (Exception) { }
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
                    foreach (string n in k.GetSubKeyNames().Where(n => Regex.IsMatch(n, @"^Microsoft\.DesktopAppInstaller_[0-9.]+_[a-z0-9]+__8wekyb3d8bbwe$", RegexOptions.IgnoreCase))) dossiers.Add(racine + n);
            }
            catch (Exception) { }
            return dossiers.Select(d => Path.Combine(d, "winget.exe")).Where(File.Exists)
                .OrderByDescending(f => Regex.Match(f, @"Installer_([0-9.]+)_").Groups[1].Value, Comparer<string>.Create(Fabricants.Comparer)).FirstOrDefault() ?? "";
        }

        /// <summary>Lance un programme sans fenêtre et renvoie ce qu'il écrit.</summary>
        public static string Lire(string programme, string arguments, int minutes, out int code)
        {
            var sortie = new StringBuilder();
            using (var p = new Process { StartInfo = new ProcessStartInfo(programme, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = Environment.SystemDirectory } })
            {
                p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (sortie) sortie.Append(e.Data).Append('\n'); };
                p.Start(); p.BeginOutputReadLine();
                if (!p.WaitForExit(minutes * 60000)) { try { p.Kill(); } catch (Exception) { } throw new TimeoutException(L.T("Pas de réponse après ", "No answer after ") + minutes + " minute(s)."); }
                p.WaitForExit();   // laisse arriver les dernières lignes
                code = p.ExitCode;
            }
            lock (sortie) return sortie.ToString();
        }

        /// <summary>
        /// Lit le tableau de « winget upgrade ». Les titres des colonnes changent avec la langue : on part de la droite de chaque ligne.
        /// Le second tableau (logiciels qui se mettent à jour eux-mêmes) est laissé de côté.
        /// </summary>
        public static List<MajPilote> LireTableau(string texte)
        {
            var r = new List<MajPilote>(); bool dedans = false;
            foreach (string brut in texte.Split('\n'))
            {
                string l = brut.Substring(brut.LastIndexOf('\r', Math.Max(0, brut.TrimEnd('\r').Length - 1)) + 1).Trim();
                if (Regex.IsMatch(l, "^-{10,}$")) { if (dedans) break; dedans = true; continue; }
                if (!dedans) continue;
                var m = Regex.Match(l, @"^(?<nom>.+?)\s+(?<id>[A-Za-z0-9][\w+\-]*(\.[\w+\-]+)+)\s+(?<avant>[<>]?\s?\S+)\s+(?<apres>\d\S*)(\s+winget)?$");
                if (!m.Success || !Regex.IsMatch(m.Groups["id"].Value, "[A-Za-z]")) continue;
                string id = m.Groups["id"].Value;
                if (id == "Microsoft.AppInstaller" || r.Any(x => x.UpdateId == id)) continue;
                r.Add(new MajPilote { Mode = ModeInstall.Logiciel, Source = "Logiciel", Titre = m.Groups["nom"].Value.TrimEnd('…', ' '), UpdateId = id, Avant = m.Groups["avant"].Value, Version = m.Groups["apres"].Value, ACocher = !Courant(id) });
            }
            return r;
        }

        public static void Chercher(Analyse a, Action<string> dire)
        {
            string w = Winget(); if (w == "") return;   // absent des anciens Windows : ce n'est pas une panne
            dire(L.T("Recherche des mises à jour des logiciels…", "Looking for app updates…"));
            try
            {
                int code; string t = Lire(w, "upgrade --source winget --accept-source-agreements --disable-interactivity", 4, out code);
                if (code != 0 && code != unchecked((int)0x8A15002B) && code != unchecked((int)0x8A150014)) throw new InvalidOperationException("0x" + code.ToString("X8"));
                a.Mises.AddRange(LireTableau(t));
            }
            catch (Exception e) { a.Avertissements.Add(L.T("Les logiciels n'ont pas pu être vérifiés (", "Apps couldn't be checked (") + e.Message.Trim() + ")"); }
        }

        /// <summary>Renvoie vrai si un redémarrage est nécessaire.</summary>
        public static bool Installer(MajPilote m, Action<string, double> dire)
        {
            if (!Regex.IsMatch(m.UpdateId, @"^[A-Za-z0-9][\w+.\-]+$")) throw new InvalidOperationException(L.T("Logiciel inconnu.", "Unknown app."));
            string w = Winget(); if (w == "") throw new InvalidOperationException(L.T("winget est introuvable.", "winget is missing."));
            dire(L.T("Mise à jour du logiciel", "Updating the app"), 0.3);
            int code; Lire(w, "upgrade --id " + m.UpdateId + " --exact --source winget --silent --disable-interactivity --accept-package-agreements --accept-source-agreements", 30, out code);
            string erreur = Erreur(code);
            if (erreur != "") throw new InvalidOperationException(erreur);
            return Redemarrage(code);
        }

        public static bool Redemarrage(int code) { return (uint)code == 0x8A150109 || (uint)code == 0x8A15010B; }

        public static string Erreur(int code)
        {
            if (code == 0 || Redemarrage(code)) return "";
            switch ((uint)code)
            {
                case 0x8A150101: case 0x8A150103: return L.T("Ferme ce logiciel, puis réessaie.", "Close this app, then try again.");
                case 0x8A150102: return L.T("Une autre installation est en cours. Réessaie dans quelques minutes.", "Another installation is running. Try again in a few minutes.");
                case 0x8A150105: return L.T("Il n'y a plus assez de place sur le disque.", "There isn't enough space on the drive.");
                case 0x8A150107: return L.T("Pas de connexion Internet.", "No internet connection.");
                case 0x8A15010A: return L.T("Redémarre le PC, puis réessaie.", "Restart the PC, then try again.");
                case 0x8A150056: return L.T("Ce logiciel refuse d'être mis à jour par une application administrateur. Mets-le à jour depuis son propre menu.", "This app refuses to be updated by an administrator app. Update it from its own menu.");
                case 0x8A150011: return L.T("Le fichier téléchargé ne correspond pas à celui annoncé : il n'a pas été lancé.", "The downloaded file doesn't match the announced one: it was not run.");
                default: return L.T("winget a renvoyé l'erreur 0x", "winget returned error 0x") + code.ToString("X8") + ".";
            }
        }
    }
}
