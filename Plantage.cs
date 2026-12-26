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
    /// <summary>Le dernier écran bleu et le pilote qui l'a sans doute provoqué.</summary>
    public class Plantage
    {
        public uint Code; public DateTime Date;
        public string Fichier = "";              // nvlddmkm.sys
        public bool Direct;                      // désigné par Windows, et pas seulement présent au moment du plantage
        public string Nom = "", Editeur = "";    // d'après le fichier lui-même
        public Composant Appareil;               // l'appareil que ce pilote fait marcher
    }

    /// <summary>
    /// Lit le petit fichier que Windows écrit après un écran bleu (C:\Windows\Minidump). Lecture seule, rien n'est envoyé.
    /// Un contenu inattendu ne donne aucun coupable plutôt qu'un mauvais.
    /// </summary>
    public static class Enquete
    {
        class Module { public string Nom; public ulong Debut, Fin; }

        const int Triage = 0x2000;   // début de la partie propre aux petits fichiers

        /// <summary>Le paramètre de l'écran bleu qui contient l'adresse fautive, -1 s'il n'y en a pas.</summary>
        static int Adresse(uint code)
        {
            switch (code)
            {
                case 0x0A: case 0xD1: return 3;
                case 0x50: return 2;
                case 0x1E: case 0x3B: case 0x7E: case 0x8E: case 0x116: case 0x117: return 1;
                default: return -1;
            }
        }

        /// <summary>microsoft : vrai pour un fichier de Windows. Il apparaît dans presque tous les plantages sans en être la cause.</summary>
        public static Plantage Lire(byte[] o, Func<string, bool> microsoft)
        {
            if (o.Length < Triage + 0x80 || Encoding.ASCII.GetString(o, 0, 8) != "PAGEDU64" || BitConverter.ToInt32(o, 0xF98) != 4) return null;
            var p = new Plantage { Code = BitConverter.ToUInt32(o, 0x38) };
            var l = Modules(o);
            if (l.Count == 0) return p;
            Func<ulong, Module> chez = x => { var m = l.FirstOrDefault(y => x >= y.Debut && x < y.Fin); return m == null || microsoft(m.Nom) ? null : m; };

            var sures = new List<ulong>(); int rang = Adresse(p.Code & 0x0FFFFFFF);
            if (rang >= 0) sures.Add(BitConverter.ToUInt64(o, 0x40 + 8 * rang));
            sures.Add(BitConverter.ToUInt64(o, 0xF10));   // l'instruction qui a échoué
            foreach (ulong x in sures) { var m = chez(x); if (m != null) { p.Fichier = m.Nom; p.Direct = true; return p; } }

            // Sinon, le premier pilote extérieur à Windows qui était en train de travailler.
            long pile = BitConverter.ToUInt32(o, Triage + 0x28), taille = BitConverter.ToUInt32(o, Triage + 0x2C);
            for (long i = pile; i > 0 && i + 8 <= Math.Min(o.Length, pile + taille); i += 8)
            {
                var m = chez(BitConverter.ToUInt64(o, (int)i)); if (m != null) { p.Fichier = m.Nom; break; }
            }
            return p;
        }

        /// <summary>Les pilotes en mémoire. Vide si la liste n'a pas la forme attendue.</summary>
        static List<Module> Modules(byte[] o)
        {
            var r = new List<Module>();
            long debut = BitConverter.ToUInt32(o, Triage + 0x30), n = BitConverter.ToUInt32(o, Triage + 0x34);
            if (n == 0 || n > 2000 || debut < Triage || debut + n * 0x90 > o.Length) return r;
            for (int i = 0; i < n; i++)
            {
                int e = (int)debut + i * 0x90; long nom = BitConverter.ToUInt32(o, e);
                if (nom < Triage || nom + 4 > o.Length) continue;
                long lettres = BitConverter.ToUInt32(o, (int)nom); if (lettres == 0 || lettres > 260 || nom + 4 + 2 * lettres > o.Length) continue;
                string s = Path.GetFileName(Encoding.Unicode.GetString(o, (int)nom + 4, (int)lettres * 2).TrimEnd('\0').Replace('\\', '/'));
                ulong b = BitConverter.ToUInt64(o, e + 0x38); uint t = BitConverter.ToUInt32(o, e + 0x48);
                if (!Regex.IsMatch(s, @"^[\w.\-+ ()]+\.(sys|exe|dll)$", RegexOptions.IgnoreCase) || b < 0xFFFF000000000000UL || t == 0) continue;
                r.Add(new Module { Nom = s, Debut = b, Fin = b + t });
            }
            return r.Any(m => m.Nom.Equals("ntoskrnl.exe", StringComparison.OrdinalIgnoreCase) || m.Nom.StartsWith("ntkrnl", StringComparison.OrdinalIgnoreCase)) ? r : new List<Module>();
        }

        // ---------------------------------------------------------------- Sur ce PC

        /// <summary>Le fichier de chaque service de pilote, par son nom court.</summary>
        static Dictionary<string, string> Chemins()
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); string w = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            using (var services = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
                foreach (string s in services.GetSubKeyNames())
                    try
                    {
                        using (var k = services.OpenSubKey(s))
                        {
                            string c = Convert.ToString(k.GetValue("ImagePath")).Trim('"');
                            if (!c.EndsWith(".sys", StringComparison.OrdinalIgnoreCase)) continue;
                            c = Regex.Replace(c, @"^(\\SystemRoot|%SystemRoot%)", w.Replace("$", "$$"), RegexOptions.IgnoreCase); c = Regex.Replace(c, @"^\\\?\?\\", "");
                            r[Path.GetFileName(c)] = Path.IsPathRooted(c) ? c : Path.Combine(w, c);
                        }
                    }
                    catch (Exception) { }
            return r;
        }

        static FileVersionInfo Fiche(string fichier, Dictionary<string, string> chemins)
        {
            string c; if (!chemins.TryGetValue(fichier, out c)) c = Path.Combine(Environment.SystemDirectory, "drivers", fichier);
            if (!File.Exists(c)) c = Path.Combine(Environment.SystemDirectory, fichier);
            try { return File.Exists(c) ? FileVersionInfo.GetVersionInfo(c) : null; } catch (Exception) { return null; }
        }

        static string Service(string deviceId)
        {
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + deviceId)) return Convert.ToString(k.GetValue("Service")); } catch (Exception) { return ""; }
        }

        public static Plantage Chercher(Analyse a)
        {
            var d = new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Minidump"));
            var f = !d.Exists ? null : d.GetFiles("*.dmp").OrderByDescending(x => x.LastWriteTime).FirstOrDefault();
            if (f == null || (DateTime.Now - f.LastWriteTime).TotalDays > 30 || f.Length > 64 << 20) return null;
            var chemins = Chemins();
            // Un fichier disparu depuis n'est pas pris pour un fichier de Windows : son nom peut être la bonne piste.
            var p = Lire(File.ReadAllBytes(f.FullName), n => { var v = Fiche(n, chemins); return (v != null && (v.CompanyName ?? "").IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0) || Regex.IsMatch(n, @"^(nt|hal|dump_)", RegexOptions.IgnoreCase); });
            if (p == null) return null;
            p.Date = f.LastWriteTime;
            if (p.Fichier == "") return p;
            var fiche = Fiche(p.Fichier, chemins);
            if (fiche != null) { p.Nom = (fiche.ProductName ?? "").Trim(); p.Editeur = (fiche.CompanyName ?? "").Trim(); }
            p.Appareil = a.Pilotes.FirstOrDefault(c =>
            {
                string s = Service(c.DeviceId); if (s == "") return false;
                return chemins.Any(x => x.Key.Equals(p.Fichier, StringComparison.OrdinalIgnoreCase)) && (s + ".sys").Equals(p.Fichier, StringComparison.OrdinalIgnoreCase) || FichierDe(s).Equals(p.Fichier, StringComparison.OrdinalIgnoreCase);
            });
            return p;
        }

        static string FichierDe(string service)
        {
            try { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + service)) return Path.GetFileName(Convert.ToString(k.GetValue("ImagePath")).Trim('"')); } catch (Exception) { return ""; }
        }

        // ---------------------------------------------------------------- Ce qu'on en dit

        /// <summary>Quoi faire : revenir en arrière seulement si le plantage a suivi la mise à jour.</summary>
        public static Constat Dire(Plantage p, Analyse a, List<Sauvegarde> gardes)
        {
            if (p == null || p.Fichier == "") return null;
            string nom = p.Appareil != null ? p.Appareil.Nom : p.Nom != "" ? p.Nom : p.Fichier;
            var c = new Constat
            {
                Titre = p.Direct ? L.T("Écran bleu : le pilote en cause", "Blue screen: the driver to blame") : L.T("Écran bleu : un pilote suspect", "Blue screen: a suspect driver"), Niveau = Niveau.Attention,
                Texte = nom + " (" + p.Fichier + (p.Editeur != "" && p.Appareil == null ? ", " + p.Editeur : "") + "), " + L.Jour(p.Date) + ". "
            };
            var ancien = p.Appareil == null ? null : gardes.FirstOrDefault(s => !s.Remis && s.Appareils.Any(x => p.Appareil.Ids.Contains(x.HardwareId, StringComparer.OrdinalIgnoreCase)));
            DateTime? change = ancien == null ? null : L.LireHeure(ancien.Date);
            if (ancien != null && change.HasValue && change.Value > p.Date) c.Texte += L.T("Ce pilote a été mis à jour depuis. Si ça ne recommence pas, c'est réglé.", "This driver has been updated since. If it doesn't happen again, it's fixed.");
            else if (ancien != null) { c.Texte += L.T("Le plantage a eu lieu après sa mise à jour : remettre la version ", "The crash came after its update: going back to version ") + ancien.Avant + L.T(" peut suffire.", " may be enough."); c.Ancien = ancien; }
            else if (p.Appareil != null && a.Mises.Any(m => m.Bloque == "" && m.Appareils.Contains(p.Appareil))) c.Texte += L.T("Une version plus récente est prête sur l'écran principal : commence par elle.", "A newer version is ready on the main screen: start with that.");
            else if (p.Appareil != null && p.Appareil.Classe.Equals("DISPLAY", StringComparison.OrdinalIgnoreCase) && a.Graphique != null) { c.Texte += L.T("Si ça recommence, une installation propre peut régler le problème.", "If it happens again, a clean installation may fix it."); c.Geste = Geste.Propre; }
            else if (p.Appareil == null) c.Texte += L.T("Il vient d'un logiciel, pas d'un composant. Mets ce logiciel à jour ou désinstalle-le si ça recommence.", "It comes from an app, not a component. Update that app, or uninstall it if it happens again.");
            else { c.Texte += L.T("Rien de plus récent n'a été trouvé. Si ça recommence, regarde chez le fabricant.", "Nothing newer was found. If it happens again, check with the manufacturer."); c.Outil = p.Appareil.Chez ?? a.SiteFabricant; }
            return c;
        }
    }
}
