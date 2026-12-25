using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MesPilotes
{
    /// <summary>Mises à jour des logiciels par winget, l'outil officiel de Windows.</summary>
    public static class Logiciels
    {
        // Logiciels de tous les jours, mis à jour d'office. Les autres (outils de développement, bases de données...) sont à cocher.
        // Epic Games Launcher n'y est pas : il se met à jour tout seul et refuse souvent la mise à jour de winget.
        static readonly string[] Courants =
        {
            "Google.Chrome", "Mozilla.Firefox", "Mozilla.Thunderbird", "Microsoft.Edge", "Brave.Brave", "Opera.Opera", "Opera.OperaGX", "Vivaldi.Vivaldi",
            "Discord.Discord", "Valve.Steam", "ElectronicArts.EADesktop", "Ubisoft.Connect", "GOG.Galaxy", "Logitech.GHUB",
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
            string args = "upgrade --id " + m.UpdateId + " --exact --source winget --silent --disable-interactivity --accept-package-agreements --accept-source-agreements";
            int code; Lire(w, args, 30, out code);
            // Installé pour une seule personne : winget refuse d'y toucher en administrateur. On recommence avec les droits normaux.
            if ((uint)code == 0x8A15007D || (uint)code == 0x8A150056) try { code = Simple.Lancer(w, args, 30); } catch (InvalidOperationException) { }
            string erreur = Erreur(code);
            if (erreur == "") return Redemarrage(code);
            if (Inutile(code)) throw new Refus(erreur);
            throw new InvalidOperationException(erreur);
        }

        /// <summary>Réessayer la même version donnerait le même résultat.</summary>
        public static bool Inutile(int code) { return new uint[] { 0x8A15002B, 0x8A15008E, 0x8A150010, 0x8A150113, 0x8A150114, 0x8A15010D, 0x8A15010E }.Contains((uint)code); }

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
                case 0x8A150006: case 0x8A150115: return L.T("Son installateur a échoué. Ferme ce logiciel et ce qui s'en sert, puis réessaie.", "Its installer failed. Close this app and anything using it, then try again.");
                case 0x8A15002B: return L.T("winget n'a pas de mise à jour qui convient à ce PC. Ouvre ce logiciel : il se met sans doute à jour tout seul.", "winget has no update that fits this PC. Open the app: it probably updates itself.");
                case 0x8A15008E: case 0x8A150114: case 0x8A15010D: return L.T("La nouvelle version ne peut pas remplacer l'ancienne. Désinstalle-la, puis installe la nouvelle depuis le site officiel.", "The new version can't replace the old one. Uninstall it, then install the new one from the official site.");
                case 0x8A15010E: return L.T("Une version plus récente est déjà installée.", "A newer version is already installed.");
                case 0x8A150010: case 0x8A150113: return L.T("La nouvelle version ne fonctionne pas sur ce PC.", "The new version doesn't work on this PC.");
                case 0x8A150104: case 0x8A150110: return L.T("Il manque un composant dont ce logiciel a besoin.", "A component this app needs is missing.");
                case 0x8A150008: case 0x8A15002E: case 0x8A150086: return L.T("Le téléchargement a échoué. Réessaie plus tard.", "The download failed. Try again later.");
                case 0x8A15010C: return L.T("L'installation a été annulée.", "The installation was cancelled.");
                case 0x8A150111: return L.T("Un autre logiciel s'en sert. Ferme-le, puis réessaie.", "Another app is using it. Close it, then try again.");
                case 0x8A15007D:
                case 0x8A150056: return L.T("Ce logiciel refuse d'être mis à jour par une application administrateur. Mets-le à jour depuis son propre menu.", "This app refuses to be updated by an administrator app. Update it from its own menu.");
                case 0x8A150011: return L.T("Le fichier téléchargé ne correspond pas à celui annoncé : il n'a pas été lancé.", "The downloaded file doesn't match the announced one: it was not run.");
                default: return L.T("La mise à jour a échoué. Essaie depuis le logiciel lui-même (code winget ", "The update failed. Try from the app itself (winget code ") + "0x" + code.ToString("X8") + ").";
            }
        }
    }

    /// <summary>Lance un programme avec les droits normaux de la personne connectée, alors que My Drivers tourne en administrateur.</summary>
    static class Simple
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Demarrage { public int Taille; public string R1, Bureau, Titre; public int X, Y, L, H, Xc, Yc, Rempli, Options; public short Voir, R2; public IntPtr R3, E, S, Er; }
        [StructLayout(LayoutKind.Sequential)]
        struct Infos { public IntPtr Processus, Fil; public int Id, IdFil; }
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr f, out int id);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int droits, bool heritage, int id);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern int WaitForSingleObject(IntPtr h, int ms);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int code);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr p, int droits, out IntPtr jeton);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool DuplicateTokenEx(IntPtr jeton, int droits, IntPtr securite, int niveau, int type, out IntPtr copie);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CreateProcessWithTokenW(IntPtr jeton, int profil, string programme, StringBuilder ligne, int options, IntPtr environnement, string dossier, ref Demarrage d, out Infos i);

        public static int Lancer(string programme, string arguments, int minutes)
        {
            // L'Explorateur tourne avec les droits normaux : on emprunte les siens.
            int id; GetWindowThreadProcessId(GetShellWindow(), out id);
            IntPtr p = id == 0 ? IntPtr.Zero : OpenProcess(0x400, false, id), jeton = IntPtr.Zero, copie = IntPtr.Zero;
            try
            {
                if (p == IntPtr.Zero || !OpenProcessToken(p, 2, out jeton) || !DuplicateTokenEx(jeton, 0x18B, IntPtr.Zero, 2, 1, out copie)) throw new InvalidOperationException("Explorateur introuvable");
                var d = new Demarrage(); d.Taille = Marshal.SizeOf(d); Infos i;
                if (!CreateProcessWithTokenW(copie, 1, programme, new StringBuilder("\"" + programme + "\" " + arguments), 0x08000000, IntPtr.Zero, Environment.SystemDirectory, ref d, out i)) throw new InvalidOperationException("Lancement refusé");
                try
                {
                    if (WaitForSingleObject(i.Processus, minutes * 60000) != 0) throw new TimeoutException(L.T("Pas de réponse après ", "No answer after ") + minutes + " minute(s).");
                    int code; GetExitCodeProcess(i.Processus, out code); return code;
                }
                finally { CloseHandle(i.Processus); CloseHandle(i.Fil); }
            }
            finally { foreach (var h in new[] { p, jeton, copie }) if (h != IntPtr.Zero) CloseHandle(h); }
        }
    }
}
