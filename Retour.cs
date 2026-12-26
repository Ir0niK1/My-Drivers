using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace MesPilotes
{
    /// <summary>Le pilote d'un périphérique avant sa mise à jour.</summary>
    public class AncienPilote { public string HardwareId = "", Inf = "", Version = ""; }

    /// <summary>De quoi remettre les anciens pilotes après une mise à jour.</summary>
    public class Sauvegarde
    {
        public string Id = "", Nom = "", Source = "", Avant = "", Apres = "", Date = "", Titre = "";
        public bool Remis;
        public List<AncienPilote> Appareils = new List<AncienPilote>();
    }

    public static class Dossiers
    {
        public static string Racine { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "MyDrivers"); } }

        /// <summary>Dossier modifiable par les administrateurs seulement : ce qu'il contient est lancé ou installé avec leurs droits.</summary>
        public static string Preparer()
        {
            var d = new DirectoryInfo(Racine);
            if (d.Exists && (d.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException(L.T("Le dossier ", "The folder ") + Racine + L.T(" a été détourné.", " has been redirected."));
            var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            if (d.Exists && !admins.Equals(d.GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier)))
                && !new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null).Equals(d.GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier))))
                d.MoveTo(Racine + "-ancien-" + Guid.NewGuid().ToString("N"));   // créé par quelqu'un d'autre : on n'y touche pas
            var s = new DirectorySecurity();
            s.SetAccessRuleProtection(true, false); s.SetOwner(admins);
            var h = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            s.AddAccessRule(new FileSystemAccessRule(admins, FileSystemRights.FullControl, h, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl, h, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.ReadAndExecute, h, PropagationFlags.None, AccessControlType.Allow));
            if (!Directory.Exists(Racine)) Directory.CreateDirectory(Racine, s); else Directory.SetAccessControl(Racine, s);
            return Racine;
        }
    }

    public static class Retour
    {
        static string Journal { get { return Path.Combine(Dossiers.Racine, "journal.json"); } }
        static string Dossier(Sauvegarde s) { return Path.Combine(Dossiers.Racine, "avant", s.Id); }

        public static List<Sauvegarde> Lire()
        {
            try { return Decoder(File.ReadAllText(Journal, Encoding.UTF8)); }
            catch (Exception) { return new List<Sauvegarde>(); }
        }

        public static List<Sauvegarde> Decoder(string json)
        {
            return (new JavaScriptSerializer().Deserialize<List<Sauvegarde>>(json) ?? new List<Sauvegarde>()).Where(s => Regex.IsMatch(s.Id ?? "", "^[0-9a-f]{32}$")).ToList();
        }
        public static string Coder(List<Sauvegarde> l) { return new JavaScriptSerializer().Serialize(l); }
        static void Ecrire(List<Sauvegarde> l) { Dossiers.Preparer(); File.WriteAllText(Journal, Coder(l), new UTF8Encoding(false)); }

        static string Pnputil { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "pnputil.exe"); } }

        /// <summary>Copie les pilotes actuels des périphériques visés. Renvoie null s'il n'y a rien à remettre.</summary>
        public static Sauvegarde Preparer(MajPilote m)
        {
            var avec = m.Appareils.Where(p => p.Inf != "" && p.Ids.Count > 0 && p.Etat != Etat.Probleme).ToList();
            if (avec.Count == 0 || (m.Propre && avec.All(p => Fabricants.Comparer(p.Version, m.Version) == 0))) return null;   // même version : la vraie copie d'avant doit rester
            if (new DriveInfo(Path.GetPathRoot(Dossiers.Racine)).AvailableFreeSpace < 8L << 30) return null;
            Dossiers.Preparer();
            var s = new Sauvegarde { Id = Guid.NewGuid().ToString("N"), Nom = avec[0].Nom, Source = m.Source, Avant = avec[0].Version, Apres = m.Version, Titre = m.Titre, Date = L.Heure(DateTime.Now) };
            Directory.CreateDirectory(Dossier(s));
            foreach (var inf in avec.Select(p => p.Inf).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Regex.IsMatch(inf, @"^oem\d+\.inf$", RegexOptions.IgnoreCase)) continue;   // fourni avec Windows : toujours présent
                string d = Path.Combine(Dossier(s), Path.GetFileNameWithoutExtension(inf)); Directory.CreateDirectory(d);
                if (Fabricants.Lancer(Pnputil, "/export-driver " + inf + " \"" + d + "\"", false, 10) != 0) { Effacer(s); return null; }
            }
            s.Appareils = avec.Select(p => new AncienPilote { HardwareId = p.Ids[0], Inf = p.Inf, Version = p.Version }).ToList();
            return s;
        }

        /// <summary>À appeler quand la mise à jour a réussi. Une seule copie par périphérique, pour ne pas remplir le disque.</summary>
        public static void Garder(Sauvegarde s)
        {
            var l = Lire();
            var ids = new HashSet<string>(s.Appareils.Select(x => x.HardwareId), StringComparer.OrdinalIgnoreCase);
            foreach (var v in l.Where(v => v.Appareils.Any(x => ids.Contains(x.HardwareId))).ToList()) { l.Remove(v); Effacer(v); }
            l.Insert(0, s); Ecrire(l);
        }

        public static void Effacer(Sauvegarde s) { try { Directory.Delete(Dossier(s), true); } catch (Exception) { } }

        /// <summary>Vrai si l'utilisateur a déjà retiré cette version : on ne la remet pas d'office.</summary>
        public static bool DejaRetire(MajPilote m, List<Sauvegarde> journal)
        {
            return journal.Any(s => s.Remis && s.Source == m.Source && (m.Version != "" && s.Apres != "" ? s.Apres == m.Version : s.Titre == m.Titre)
                && s.Appareils.Any(x => m.Appareils.Any(p => p.Ids.Contains(x.HardwareId, StringComparer.OrdinalIgnoreCase))));
        }

        [DllImport("newdev.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool UpdateDriverForPlugAndPlayDevicesW(IntPtr fenetre, string hardwareId, string inf, uint options, out bool redemarrer);

        /// <summary>Pose un pilote précis, même plus ancien que l'actuel. Windows vérifie toujours sa signature.</summary>
        public static bool Poser(string hardwareId, string inf)
        {
            bool r;
            if (!UpdateDriverForPlugAndPlayDevicesW(IntPtr.Zero, hardwareId, inf, 1 | 4, out r))   // 1 = forcer, 4 = sans question
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            return r;
        }

        /// <summary>Remet les anciens pilotes. Renvoie vrai si un redémarrage est nécessaire.</summary>
        public static bool Remettre(Sauvegarde s)
        {
            bool redemarrer = false; int remis = 0; string erreur = "";
            foreach (var g in s.Appareils.GroupBy(x => x.HardwareId, StringComparer.OrdinalIgnoreCase))
            {
                var x = g.First();
                try
                {
                    string inf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF", Path.GetFileName(x.Inf));
                    if (Regex.IsMatch(x.Inf, @"^oem\d+\.inf$", RegexOptions.IgnoreCase))
                        inf = Directory.GetFiles(Path.Combine(Dossier(s), Path.GetFileNameWithoutExtension(x.Inf)), "*.inf").Single();
                    redemarrer |= Poser(x.HardwareId, inf); remis++;
                }
                catch (Exception e) { erreur = Moteur.Message(e); }
            }
            if (remis == 0) throw new InvalidOperationException(L.T("L'ancien pilote n'a pas pu être remis : ", "The older driver couldn't be restored: ") + erreur);
            var l = Lire(); foreach (var v in l.Where(v => v.Id == s.Id)) v.Remis = true; Ecrire(l);
            Historique.Noter(new Evenement { Nom = s.Nom, Source = s.Source, Avant = s.Apres, Apres = s.Avant, Ok = erreur == "", Resultat = erreur == "" ? L.T("ancien pilote remis", "older driver restored") : L.T("remis en partie", "partly restored") });
            if (erreur != "") throw new InvalidOperationException(remis + L.T(" périphérique(s) remis, mais pas tous : ", " device(s) restored, but not all: ") + erreur);
            return redemarrer;
        }
    }
}
