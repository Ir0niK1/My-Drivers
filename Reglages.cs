using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MesPilotes
{
    /// <summary>Une barrette de mémoire : vitesse actuelle et vitesse annoncée, en MHz comme sur la boîte.</summary>
    public class Barrette { public string Reference = ""; public int Annoncee, Reelle, Format; }

    /// <summary>Réglages oubliés (écran, mémoire vive) et âge du BIOS. Lecture seule : l'application ne change rien.</summary>
    public static class Reglages
    {
        // ---------------------------------------------------------------- Écran

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplaySettingsW(string ecran, int numero, [In, Out] byte[] mode);

        public class Mode { public int Large, Haut, Hz; public bool Entrelace; }

        static Mode Lire(string ecran, int numero)
        {
            var o = new byte[220]; o[68] = 220;   // DEVMODEW : la taille de la structure est à l'octet 68
            if (!EnumDisplaySettingsW(ecran, numero, o)) return null;
            return new Mode { Large = BitConverter.ToInt32(o, 172), Haut = BitConverter.ToInt32(o, 176), Hz = BitConverter.ToInt32(o, 184), Entrelace = (BitConverter.ToInt32(o, 180) & 2) != 0 };
        }

        /// <summary>Un écran resté à 60 Hz alors qu'il fait mieux dans la même définition. Null si le relevé ne dit rien.</summary>
        public static Constat Ecran(string nom, Mode actuel, IEnumerable<Mode> possibles)
        {
            if (actuel == null || actuel.Hz < 24) return null;   // 0 et 1 veulent dire « réglage par défaut »
            int mieux = possibles.Where(m => m.Large == actuel.Large && m.Haut == actuel.Haut && !m.Entrelace).Select(m => m.Hz).DefaultIfEmpty(0).Max();
            string t = nom + L.T(" : ", ": ") + actuel.Large + " × " + actuel.Haut + L.T(" à ", " at ") + actuel.Hz + " Hz";
            if (actuel.Hz <= 75 && mieux >= actuel.Hz * 1.2)
                return new Constat
                {
                    Titre = L.T("Écran sous sa vitesse", "Screen below its speed"), Valeur = actuel.Hz.ToString(), Jauge = (double)actuel.Hz / mieux, Niveau = Niveau.Attention,
                    Texte = t + L.T(", alors qu'il peut monter à ", ", but it can go up to ") + mieux + L.T(" Hz. L'image sera plus fluide. Choisis « Fréquence d'actualisation » dans les réglages.", " Hz. The picture will be smoother. Pick “Refresh rate” in the settings."),
                    Outil = new Outil { Bouton = L.T("Régler l'écran", "Set the screen"), Programme = "explorer.exe", Arguments = "ms-settings:display-advanced" }
                };
            return new Constat { Titre = L.T("Écran bien réglé", "Screen set properly"), Texte = t + "." };
        }

        public static List<Constat> Ecrans()
        {
            var r = new List<Constat>();
            if (SystemInformation.TerminalServerSession) return r;   // bureau à distance : ce n'est pas le vrai écran
            var tous = Screen.AllScreens;
            for (int i = 0; i < tous.Length; i++)
            {
                string e = tous[i].DeviceName; var modes = new List<Mode>(); Mode m;
                for (int n = 0; n < 5000 && (m = Lire(e, n)) != null; n++) modes.Add(m);
                var c = Ecran(tous.Length == 1 ? L.T("Ton écran", "Your screen") : L.T("Écran ", "Screen ") + (i + 1), Lire(e, -1), modes);   // -1 : réglage en cours
                if (c != null) r.Add(c);
            }
            return r;
        }

        /// <summary>« 2560 × 1440, 144 Hz », vide si Windows ne répond pas.</summary>
        public static string Resume(string ecran) { var m = Lire(ecran, -1); return m == null ? "" : m.Large + " × " + m.Haut + (m.Hz > 1 ? ", " + m.Hz + " Hz" : ""); }

        // ---------------------------------------------------------------- Mémoire vive

        /// <summary>
        /// Vitesse écrite dans la référence du fabricant. Windows ne donne souvent que la vitesse de base
        /// tant que le profil XMP ou EXPO est coupé. 0 si la référence ne se lit pas avec certitude.
        /// </summary>
        public static int VitesseAnnoncee(string reference)
        {
            string s = (reference ?? "").Trim().ToUpperInvariant();
            foreach (string motif in new[]
            {
                @"^CM[A-Z]{1,2}\d+GX[45]M\d[A-Z](\d{4})[CZ]\d\d",        // Corsair : CMK32GX5M2B6000C36
                @"^F[45]-(\d{4})[CJ]\d\d",                                // G.Skill : F5-6000J3038F16G
                @"^AX[45]U(\d{4})",                                       // ADATA XPG : AX5U6000C3016G
                @"^(?:TEAMGROUP-)?UD[45]-(\d{4})"                         // TeamGroup : TEAMGROUP-UD5-6000
            })
            {
                var m = Regex.Match(s, motif); if (m.Success) return Plausible(int.Parse(m.Groups[1].Value));
            }
            var k = Regex.Match(s, @"^(?:KF[45]|HX4)(\d\d)[CRSI]\d\d");   // Kingston Fury : KF560C36 ; HyperX : HX432C16
            if (!k.Success) k = Regex.Match(s, @"^(?:BL|CP|CT)\d*K?\d+G(\d\d)C\d\d[US][45]");   // Crucial : CP16G60C36U5
            return k.Success ? Plausible(int.Parse(k.Groups[1].Value) * 100) : 0;
        }

        static int Plausible(int v) { return v >= 2133 && v <= 10000 ? v : 0; }

        public static Constat Memoire(List<Barrette> l)
        {
            if (l.Count == 0 || l.Any(b => b.Reelle < 800 || b.Format == 12)) return null;   // 12 : barrette de portable, rarement réglable
            int reelle = l.Min(b => b.Reelle), annoncee = l.Min(b => Math.Max(b.Annoncee, VitesseAnnoncee(b.Reference)));
            if (annoncee == 0 || Math.Abs(reelle * 2.0 / annoncee - 1) < 0.03) return null;   // certains BIOS donnent la fréquence réelle, moitié de celle de la boîte
            if (reelle >= annoncee * 0.93) return new Constat { Titre = L.T("Mémoire à pleine vitesse", "Memory at full speed"), Texte = reelle + " MHz." };
            return new Constat
            {
                Titre = L.T("Mémoire sous sa vitesse", "Memory below its speed"), Valeur = ((int)Math.Round(100.0 * reelle / annoncee)) + " %", Jauge = (double)reelle / annoncee, Niveau = Niveau.Attention,
                Texte = L.T("Elle tourne à ", "It runs at ") + reelle + L.T(" MHz, elle est vendue pour ", " MHz, it's sold for ") + annoncee + L.T(" MHz. Ça se règle dans le BIOS, avec le profil XMP ou EXPO.", " MHz. This is set in the BIOS, with the XMP or EXPO profile.")
                    + (l.Count > 2 ? L.T(" Avec ", " With ") + l.Count + L.T(" barrettes, la pleine vitesse n'est pas toujours possible.", " sticks, full speed isn't always possible.") : "")
                    + L.T(" Si le PC plante après, remets comme avant.", " If the PC crashes afterwards, set it back.")
            };
        }

        public static List<Barrette> Barrettes()
        {
            return Moteur.Wmi("SELECT * FROM Win32_PhysicalMemory").Select(o => new Barrette { Reference = Moteur.Txt(o, "PartNumber"), Annoncee = Entier(Moteur.Txt(o, "Speed")), Reelle = Entier(Moteur.Txt(o, "ConfiguredClockSpeed")), Format = Entier(Moteur.Txt(o, "FormFactor")) }).ToList();
        }

        static int Entier(string s) { int n; return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0; }

        // ---------------------------------------------------------------- BIOS

        /// <summary>
        /// Les processeurs Intel de bureau de 13e et 14e génération concernés par l'instabilité reconnue par Intel (« Vmin Shift »).
        /// Le remède est le microcode 0x12B ou plus, livré dans les BIOS à partir de fin septembre 2024.
        /// </summary>
        public static bool IntelARisque(string processeur)
        {
            return Regex.IsMatch(processeur ?? "", @"\b(i9-1[34]900(K|KF|KS|F)?|i7-1[34]7(00(K|KF|F)?|90F)|i5-1[34]600KF?)\b", RegexOptions.IgnoreCase);
        }

        /// <summary>Version du microcode en place, 0 si elle ne se lit pas.</summary>
        public static uint Microcode()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                { var o = k.GetValue("Update Revision") as byte[]; return o != null && o.Length == 8 ? BitConverter.ToUInt32(o, 4) : 0; }
            }
            catch (Exception) { return 0; }
        }

        /// <summary>dernier : version la plus récente chez le fabricant, vide si on ne la connaît pas.</summary>
        public static Constat Bios(string version, DateTime? date, string dernier, string processeur, uint microcode, DateTime jour, Outil site)
        {
            string prudence = L.T(" Suis bien la méthode du fabricant et ne coupe jamais le courant pendant l'opération.", " Follow the manufacturer's steps and never cut the power while it runs.");
            string ici = "Version " + version + (date.HasValue ? L.T(" du ", " from ") + L.Jour(date.Value) : "") + ".";
            bool vieuxMicrocode = microcode > 0 ? microcode < 0x12B : date.HasValue && date.Value < new DateTime(2024, 9, 25);
            if (IntelARisque(processeur) && vieuxMicrocode)
                return new Constat { Titre = L.T("BIOS à mettre à jour", "BIOS needs an update"), Niveau = Niveau.Attention, Outil = site, Texte = ici + L.T(" Intel a corrigé un défaut qui peut faire planter ce processeur et l'abîmer avec le temps. Le correctif est dans les BIOS sortis depuis fin 2024.", " Intel fixed a flaw that can crash this processor and damage it over time. The fix is in BIOS versions released since late 2024.") + prudence };
            int pose, sorti; bool nombres = int.TryParse(version, out pose) & int.TryParse(dernier, out sorti);
            if (nombres && sorti > pose) return new Constat { Titre = L.T("Un BIOS plus récent existe", "A newer BIOS exists"), Niveau = Niveau.Inconnu, Outil = site, Texte = ici + L.T(" La ", " Version ") + dernier + L.T(" est sortie. Utile si le PC plante ou pour un nouveau composant, sinon rien ne presse.", " is out. Useful if the PC crashes or for a new component, otherwise there's no rush.") + prudence };
            if (nombres) return new Constat { Titre = L.T("BIOS à jour", "BIOS up to date"), Texte = ici };
            if (!date.HasValue) return null;
            int ans = (int)((jour - date.Value).TotalDays / 365.25);
            if (ans < 2) return new Constat { Titre = L.T("BIOS récent", "Recent BIOS"), Texte = ici };
            return new Constat { Titre = L.T("BIOS de plus de ", "BIOS over ") + ans + L.T(" ans", " years old"), Niveau = Niveau.Inconnu, Outil = site, Texte = ici + L.T(" Regarde s'il y a plus récent sur le site du fabricant. Si le PC marche bien, rien ne presse.", " See if there's a newer one on the manufacturer's site. If the PC works fine, there's no rush.") + prudence };
        }

        static bool Virtuel(Analyse a) { return Regex.IsMatch(a.Ordinateur, @"\b(Virtual|VMware|VirtualBox|QEMU|KVM|Xen|Hyper-V)", RegexOptions.IgnoreCase); }

        /// <summary>Le BIOS et la mémoire dépendent de tout le relevé : ajoutés après le reste du bilan.</summary>
        public static List<Constat> Examiner(Analyse a)
        {
            var r = new List<Constat>();
            if (Virtuel(a)) return r;
            foreach (var examen in new Func<Constat>[] { () => Memoire(Barrettes()), () => Bios(a) }) try { var c = examen(); if (c != null) r.Add(c); } catch (Exception) { }
            return r;
        }

        static Constat Bios(Analyse a)
        {
            var b = a.Composants.FirstOrDefault(c => c.Categorie == "BIOS"); var p = a.Composants.FirstOrDefault(c => c.Categorie == "Processeur");
            return b == null || b.Version == "" ? null : Bios(b.Version, b.Date, a.DernierBios, p == null ? "" : p.Nom, Microcode(), DateTime.Today, a.SiteFabricant);
        }
    }
}
