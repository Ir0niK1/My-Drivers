using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace MesPilotes
{
    /// <summary>Nouvelle version de My Drivers, et vérification des pilotes une fois par mois.</summary>
    public static class Veille
    {
        // ---------------------------------------------------------------- Nouvelle version de l'application

        // Lisible seulement si le dépôt est public. Sinon l'application continue sans rien dire.
        const string DerniereVersion = "https://raw.githubusercontent.com/Ir0niK1/My-Drivers/main/version.txt";
        public const string Telechargement = "https://github.com/Ir0niK1/My-Drivers/raw/main/MyDrivers.exe";

        public static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

        public static string LireVersion(string texte, string actuelle)
        {
            string v = (texte ?? "").Trim();
            return Regex.IsMatch(v, @"^\d{1,4}(\.\d{1,4}){1,2}$") && Fabricants.Comparer(v, actuelle) > 0 ? v : "";
        }

        /// <summary>Numéro de la nouvelle version, ou vide.</summary>
        public static string NouvelleVersion()
        {
            try { return LireVersion(Reseau.Texte(DerniereVersion, Reseau.GitHub, null), Version); }
            catch (Exception) { return ""; }
        }

        // ---------------------------------------------------------------- Une fois par mois

        const string Tache = "My Drivers, chaque mois";
        static string Copie { get { return Path.Combine(Dossiers.Racine, "MyDrivers.exe"); } }
        static string Schtasks { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe"); } }

        public static bool Active()
        {
            try { return File.Exists(Copie) && Fabricants.Lancer(Schtasks, "/Query /TN \"" + Tache + "\"", false, 1) == 0; }
            catch (Exception) { return false; }
        }

        public static string Xml(string programme, string sid, DateTime debut)
        {
            string mois = string.Concat(new[] { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" }.Select(m => "<" + m + "/>"));
            return "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">"
                + "<RegistrationInfo><Description>" + SecurityElement.Escape(L.T("Cherche des mises à jour une fois par mois. N'installe rien.", "Looks for updates once a month. Installs nothing.")) + "</Description></RegistrationInfo>"
                + "<Triggers><CalendarTrigger><StartBoundary>" + debut.ToString("yyyy-MM-dd") + "T18:00:00</StartBoundary><Enabled>true</Enabled><ScheduleByMonth><DaysOfMonth><Day>" + Math.Min(28, debut.Day)
                + "</Day></DaysOfMonth><Months>" + mois + "</Months></ScheduleByMonth></CalendarTrigger></Triggers>"
                + "<Principals><Principal id=\"Author\"><UserId>" + sid + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
                + "<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>"
                + "<StartWhenAvailable>true</StartWhenAvailable><RunOnlyIfNetworkAvailable>true</RunOnlyIfNetworkAvailable><ExecutionTimeLimit>PT4H</ExecutionTimeLimit></Settings>"
                + "<Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(programme) + "</Command><Arguments>--verifier</Arguments></Exec></Actions></Task>";
        }

        static void Copier()
        {
            string moi = Application.ExecutablePath;
            if (moi.Equals(Copie, StringComparison.OrdinalIgnoreCase)) return;
            Dossiers.Preparer();
            if (File.Exists(Copie)) File.Delete(Copie);
            File.Copy(moi, Copie);
        }

        public static void Activer()
        {
            // La tâche a les droits administrateur : elle lance une copie rangée à l'abri, pas le fichier du dossier Téléchargements.
            Copier();
            string xml = Path.Combine(Dossiers.Racine, "tache.xml");
            File.WriteAllText(xml, Xml(Copie, WindowsIdentity.GetCurrent().User.Value, DateTime.Now), Encoding.Unicode);
            try { if (Fabricants.Lancer(Schtasks, "/Create /F /TN \"" + Tache + "\" /XML \"" + xml + "\"", false, 1) != 0) throw new InvalidOperationException(L.T("Windows a refusé la vérification mensuelle.", "Windows refused the monthly check.")); }
            finally { File.Delete(xml); }
        }

        public static void Couper()
        {
            if (Fabricants.Lancer(Schtasks, "/Delete /F /TN \"" + Tache + "\"", false, 1) != 0) throw new InvalidOperationException(L.T("Windows n'a pas pu retirer la vérification mensuelle.", "Windows couldn't remove the monthly check."));
            try { File.Delete(Copie); } catch (Exception) { }
        }

        /// <summary>Quand une version plus récente est lancée, la vérification mensuelle en profite.</summary>
        public static void RafraichirCopie()
        {
            try
            {
                if (File.Exists(Copie) && Fabricants.Comparer(Version, FileVersionInfo.GetVersionInfo(Copie).FileVersion) > 0 && Active()) Copier();
            }
            catch (Exception) { }
        }

        public static string Annonce(int mises, string version, string sante)
        {
            string s = mises == 0 ? "" : mises == 1 ? L.T("1 mise à jour est prête.", "1 update is ready.") : mises + L.T(" mises à jour sont prêtes.", " updates are ready.");
            if (version != "") s += (s == "" ? "" : "\n") + "My Drivers " + version + L.T(" est sortie.", " is out.");
            if (sante != "") s += (s == "" ? "" : "\n") + sante;
            return s;
        }

        /// <summary>Lancé par la tâche : cherche sans fenêtre, puis prévient s'il y a du nouveau. Renvoie vrai si l'utilisateur veut ouvrir l'application.</summary>
        public static bool Verifier()
        {
            var a = Moteur.Detecter(x => { });
            Moteur.ChercherMises(a, x => { });
            string texte = Annonce(a.Mises.Count(m => !m.APart), NouvelleVersion(), a.Sante.Any(c => c.Niveau == Niveau.Grave) ? Sante.Phrase(a.Sante) : "");
            if (texte == "") return false;
            for (int i = 0; i < 180 && (Calme.PleinEcran() || Calme.Jeu() != ""); i++) Thread.Sleep(60000);   // pas de notification en plein jeu
            bool ouvrir = false;
            using (var icone = new NotifyIcon { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath), Text = "My Drivers", Visible = true })
            using (var fin = new System.Windows.Forms.Timer { Interval = 60 * 60 * 1000 })
            {
                EventHandler oui = (s, e) => { ouvrir = true; Application.ExitThread(); };
                icone.BalloonTipClicked += oui; icone.Click += oui;
                fin.Tick += (s, e) => Application.ExitThread(); fin.Start();
                icone.ShowBalloonTip(15000, "My Drivers", texte + L.T("\nClique pour voir.", "\nClick to see."), ToolTipIcon.None);
                Application.Run();
                icone.Visible = false;
            }
            return ouvrir;
        }
    }
}
