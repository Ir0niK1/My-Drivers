using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Mes Pilotes")]
[assembly: AssemblyProduct("Mes Pilotes")]
[assembly: AssemblyDescription("Détecte les composants du PC et met à jour leurs pilotes")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace MesPilotes
{
    static class Programme
    {
        [STAThread]
        static void Main(string[] args)
        {
            int r = Array.IndexOf(args, "--rapport");
            if (r >= 0 && r + 1 < args.Length)
            {
                // Sans fenêtre : analyse seule, rien n'est installé.
                var a = Moteur.Detecter(x => { });
                Moteur.ChercherMises(a, x => { });
                File.WriteAllText(args[r + 1], Moteur.Rapport(a), new UTF8Encoding(true));
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Fenetre(args.Contains("--demo")));
        }
    }

    class Fenetre : Form
    {
        static readonly Color Fond = Color.FromArgb(244, 246, 249), Encre = Color.FromArgb(27, 36, 48), Gris = Color.FromArgb(91, 102, 117),
            Bleu = Color.FromArgb(31, 95, 191), Trait = Color.FromArgb(218, 223, 230), Rouge = Color.FromArgb(180, 35, 24), Vert = Color.FromArgb(22, 112, 60), Ocre = Color.FromArgb(138, 83, 0);

        readonly float ech;
        readonly bool demo;
        readonly Label titre = new Label(), sousTitre = new Label(), message = new Label(), titreOutils = new Label();
        readonly Button installer = new Button(), choisir = new Button(), analyser = new Button(), rapport = new Button();
        readonly ProgressBar barre = new ProgressBar();
        readonly DataGridView table = new DataGridView();
        readonly TableLayoutPanel outils = new TableLayoutPanel();
        Analyse analyse;
        bool occupe;

        int P(int px) { return (int)Math.Round(px * ech); }

        public Fenetre(bool demo)
        {
            this.demo = demo;
            using (var g = CreateGraphics()) ech = g.DpiX / 96f;
            AutoScaleMode = AutoScaleMode.None;
            Text = "Mes Pilotes";
            Font = new Font("Segoe UI", 10f);
            BackColor = Fond; ForeColor = Encre;
            var ecran = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(P(1040), ecran.Width - P(40)), Math.Min(P(760), ecran.Height - P(60)));
            MinimumSize = new Size(Math.Min(P(820), ecran.Width), Math.Min(P(560), ecran.Height));
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }

            var racine = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(P(24), P(18), P(24), P(18)) };
            racine.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            racine.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            racine.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            racine.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            racine.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            racine.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // En-tête
            var tete = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 5, RowCount = 1, Margin = new Padding(0) };
            tete.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 4; i++) tete.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var textes = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, Margin = new Padding(0) };
            titre.Text = "Mes Pilotes"; titre.Font = new Font("Segoe UI Semibold", 18f); titre.AutoSize = true; titre.Margin = new Padding(0);
            sousTitre.AutoSize = true; sousTitre.ForeColor = Gris; sousTitre.Margin = new Padding(P(2), 0, 0, 0);
            textes.Controls.Add(titre, 0, 0); textes.Controls.Add(sousTitre, 0, 1);
            tete.Controls.Add(textes, 0, 0);
            Bouton(rapport, "Rapport", false); Bouton(analyser, "Analyser de nouveau", false); Bouton(choisir, "Choisir…", false); Bouton(installer, "Tout mettre à jour", true);
            tete.Controls.Add(rapport, 1, 0); tete.Controls.Add(analyser, 2, 0); tete.Controls.Add(choisir, 3, 0); tete.Controls.Add(installer, 4, 0);
            racine.Controls.Add(tete, 0, 0);

            // État
            var etat = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, Margin = new Padding(0, P(14), 0, P(10)) };
            etat.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            message.AutoSize = true; message.Font = new Font("Segoe UI", 11f); message.Margin = new Padding(0, 0, 0, P(6));
            message.UseMnemonic = false;
            barre.Dock = DockStyle.Fill; barre.Height = P(6); barre.Margin = new Padding(0);
            etat.Controls.Add(message, 0, 0); etat.Controls.Add(barre, 0, 1);
            racine.Controls.Add(etat, 0, 1);

            Tableau();
            racine.Controls.Add(table, 0, 2);

            titreOutils.Text = "Pour ce qui est « Non vérifié » : l'outil du fabricant";
            titreOutils.AutoSize = true; titreOutils.Font = new Font("Segoe UI Semibold", 10.5f); titreOutils.Margin = new Padding(0, P(16), 0, P(6)); titreOutils.Visible = false;
            racine.Controls.Add(titreOutils, 0, 3);
            outils.Dock = DockStyle.Fill; outils.AutoSize = true; outils.ColumnCount = 3; outils.Margin = new Padding(0);
            outils.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); outils.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); outils.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            racine.Controls.Add(outils, 0, 4);
            Controls.Add(racine);
            etat.SizeChanged += (s, e) => message.MaximumSize = new Size(etat.Width, 0);

            installer.Click += (s, e) => MettreAJour(analyse.Mises.Where(m => !m.Firmware).ToList());
            choisir.Click += (s, e) => MettreAJour(Choisir());
            analyser.Click += (s, e) => Lancer();
            rapport.Click += (s, e) => Enregistrer();
            Shown += (s, e) => Lancer();
            FormClosing += (s, e) =>
            {
                if (occupe && installationEnCours && e.CloseReason == CloseReason.UserClosing)
                {
                    MessageBox.Show(this, "Une installation est en cours. Attends la fin avant de fermer.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    e.Cancel = true;
                }
            };
        }
        bool installationEnCours;

        void Bouton(Button b, string texte, bool principal)
        {
            b.Text = texte; b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink; b.Padding = new Padding(P(10), P(5), P(10), P(5));
            b.Margin = new Padding(P(8), P(4), 0, 0); b.FlatStyle = FlatStyle.Flat; b.Anchor = AnchorStyles.Right; b.UseVisualStyleBackColor = false;
            b.FlatAppearance.BorderColor = principal ? Bleu : Trait;
            b.BackColor = principal ? Bleu : Color.White; b.ForeColor = principal ? Color.White : Encre;
            if (principal) b.Font = new Font("Segoe UI Semibold", 10f);
            b.EnabledChanged += (s, e) => { if (principal) { b.BackColor = b.Enabled ? Bleu : Trait; b.FlatAppearance.BorderColor = b.BackColor; } };
        }

        void Tableau()
        {
            table.Dock = DockStyle.Fill; table.Margin = new Padding(0); table.BackgroundColor = Color.White; table.BorderStyle = BorderStyle.None; table.Font = Font; table.ColumnHeadersDefaultCellStyle.Font = Font; table.DefaultCellStyle.Font = Font;
            table.ReadOnly = true; table.AllowUserToAddRows = false; table.AllowUserToDeleteRows = false; table.AllowUserToResizeRows = false;
            table.RowHeadersVisible = false; table.MultiSelect = false; table.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            table.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal; table.GridColor = Trait; table.EnableHeadersVisualStyles = false;
            table.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None; table.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            table.ColumnHeadersHeight = P(34); table.RowTemplate.Height = P(32);
            table.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(234, 238, 243); table.ColumnHeadersDefaultCellStyle.ForeColor = Gris;
            table.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(234, 238, 243); table.ColumnHeadersDefaultCellStyle.SelectionForeColor = Gris;
            table.DefaultCellStyle.SelectionBackColor = Color.FromArgb(226, 236, 250); table.DefaultCellStyle.SelectionForeColor = Encre;
            table.DefaultCellStyle.Padding = new Padding(P(6), 0, P(4), 0); table.ColumnHeadersDefaultCellStyle.Padding = new Padding(P(6), 0, P(4), 0);
            Colonne("Type", 20); Colonne("Composant", 31); Colonne("Version", 15); Colonne("Date", 12); Colonne("Disponible", 13); Colonne("Source", 18); Colonne("État", 19);
        }

        void Colonne(string nom, float poids)
        {
            table.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = nom, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = poids, SortMode = DataGridViewColumnSortMode.NotSortable });
        }

        // ---------------------------------------------------------------- Travail en arrière-plan

        void EnFond(Action travail, Action fini)
        {
            var t = new Thread(() =>
            {
                Exception erreur = null;
                try { travail(); } catch (Exception e) { erreur = e; }
                Sur(() =>
                {
                    if (erreur == null) { fini(); return; }
                    Occupe(false, "Quelque chose a bloqué : " + Moteur.Message(erreur));
                });
            });
            t.SetApartmentState(ApartmentState.MTA); // les objets Windows Update doivent survivre à ce fil
            t.IsBackground = true;
            t.Start();
        }

        void Sur(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch (InvalidOperationException) { } }
        void Dire(string s) { Sur(() => message.Text = s); }

        void Occupe(bool oui, string texte)
        {
            occupe = oui; message.Text = texte;
            if (!oui) installationEnCours = false;
            message.ForeColor = Encre;
            analyser.Enabled = !oui; rapport.Enabled = !oui && analyse != null;
            installer.Enabled = !oui && analyse != null && analyse.Mises.Any(m => !m.Firmware);
            choisir.Enabled = !oui && analyse != null && analyse.Mises.Count > 0;
            barre.Visible = oui; barre.Style = ProgressBarStyle.Marquee; UseWaitCursor = oui;
        }

        void Lancer() { Lancer(null); }

        void Lancer(string bilan)
        {
            Occupe(true, "Lecture des composants…");
            EnFond(() =>
            {
                Analyse a = demo ? Demo.Creer() : Moteur.Detecter(Dire);
                Sur(() => { analyse = a; Afficher(); });
                if (!demo) { Moteur.ChercherMises(a, Dire); }
                Sur(() => { analyse = a; Afficher(); });
            }, () => Occupe(false, (bilan == null ? "" : bilan + "\n") + Resume()));
        }

        string Resume()
        {
            int f = analyse.Mises.Count(m => m.Firmware), n = analyse.Mises.Count - f, p = analyse.Composants.Count(c => c.Etat == Etat.Probleme);
            string s = n == 0 ? "Aucun pilote à installer." : n == 1 ? "1 pilote à installer." : n + " pilotes à installer.";
            if (n > 0) s += " Ferme tes jeux avant : l'écran, le son ou le réseau peuvent couper un instant. Installer vaut accord avec les licences des pilotes.";
            if (f > 0) s += "\n" + f + (f > 1 ? " firmwares disponibles" : " firmware disponible") + ", à cocher toi-même dans « Choisir… ».";
            if (analyse.ErreurWindowsUpdate != "") s += "\n" + analyse.ErreurWindowsUpdate;
            foreach (var t in analyse.Avertissements) s += "\n" + t + ".";
            if (p > 0) s += p == 1 ? " 1 périphérique ne fonctionne pas correctement." : " " + p + " périphériques ne fonctionnent pas correctement.";
            return s;
        }

        void Afficher()
        {
            sousTitre.Text = analyse.Ordinateur + "  ·  " + analyse.Windows;
            table.Rows.Clear();
            foreach (var c in analyse.Composants)
            {
                var maj = analyse.Mises.FirstOrDefault(m => Moteur.Cibles(analyse, m).Contains(c));
                int i = table.Rows.Add(c.Categorie, c.Nom, c.Version, Moteur.TexteDate(c), maj == null ? "" : maj.Version != "" ? maj.Version : "Oui", maj == null ? "" : maj.Source, Moteur.TexteEtat(c));
                var st = table.Rows[i].Cells[6].Style;
                st.ForeColor = c.Etat == Etat.Probleme ? Rouge : c.Etat == Etat.MiseAJour ? Bleu : c.Etat == Etat.AJour ? Vert : c.Etat == Etat.AVerifier ? Ocre : Gris;
                st.SelectionForeColor = st.ForeColor;
                foreach (DataGridViewCell cel in table.Rows[i].Cells) cel.ToolTipText = Convert.ToString(cel.Value);
            }
            table.ClearSelection();

            outils.SuspendLayout();
            while (outils.Controls.Count > 0) outils.Controls[0].Dispose();
            outils.RowStyles.Clear(); outils.RowCount = analyse.Outils.Count;
            int l = 0;
            foreach (var o in analyse.Outils)
            {
                var outil = o;
                outils.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                outils.Controls.Add(new Label { Text = o.Titre, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, P(20), 0), UseMnemonic = false }, 0, l);
                outils.Controls.Add(new Label { Text = o.Explication, AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Gris, UseMnemonic = false }, 1, l);
                var b = new Button(); Bouton(b, o.Bouton, false); b.Padding = new Padding(P(6), P(1), P(6), P(1)); b.Margin = new Padding(0, P(3), 0, P(3)); b.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                b.Click += (s, e) => { try { Moteur.Ouvrir(outil); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); } };
                outils.Controls.Add(b, 2, l++);
            }
            outils.ResumeLayout();
            titreOutils.Visible = analyse.Outils.Count > 0;
        }

        // ---------------------------------------------------------------- Installation

        void MettreAJour(List<MajPilote> choix)
        {
            if (choix == null || choix.Count == 0) return;
            installationEnCours = true;
            Occupe(true, "Création d'un point de restauration…");
            bool point = false;
            EnFond(() => point = demo || Moteur.PointDeRestauration(), () =>
            {
                if (!point && MessageBox.Show(this,
                    "Windows n'a pas pu créer de point de restauration (la protection du système est sans doute désactivée).\n\nSans lui, revenir en arrière sera plus compliqué. Installer quand même ?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                { Occupe(false, "Rien n'a été installé."); return; }
                Installer(choix);
            });
        }

        void Installer(List<MajPilote> choix)
        {
            var bilan = new List<ResultatMaj>();
            bool redemarrer = false;
            barre.Style = ProgressBarStyle.Continuous; barre.Value = 0;
            EnFond(() =>
            {
                Action<string, int> dire = (t, pc) => Sur(() => { message.Text = t; barre.Value = Math.Max(0, Math.Min(100, pc)); });
                if (demo) { foreach (var m in choix) bilan.Add(new ResultatMaj { Titre = m.Titre, Ok = true }); }
                else redemarrer = Moteur.Installer(choix, bilan, dire);
            }, () =>
            {
                int ok = bilan.Count(b => b.Ok);
                string s = ok + " sur " + bilan.Count + (bilan.Count > 1 ? " pilotes installés." : " pilote installé.");
                foreach (var b in bilan.Where(b => !b.Ok)) s += "\nÉchec : " + b.Titre + ". " + b.Erreur;
                Occupe(false, s);
                if (redemarrer)
                {
                    if (MessageBox.Show(this, s + "\n\nWindows doit redémarrer pour terminer. Enregistre ton travail avant.\n\nRedémarrer maintenant ?", Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("shutdown.exe", "/r /t 5") { UseShellExecute = false, CreateNoWindow = true });
                    else { installer.Enabled = false; message.Text = s + "\nRedémarre le PC pour terminer."; }
                }
                else Lancer(s);
            });
        }

        List<MajPilote> Choisir()
        {
            using (var f = new Form { Text = "Pilotes à installer", Font = Font, BackColor = Fond, ForeColor = Encre, ClientSize = new Size(P(680), P(430)), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, AutoScaleMode = AutoScaleMode.None })
            {
                var r = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(P(18)) };
                r.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                r.RowStyles.Add(new RowStyle(SizeType.AutoSize)); r.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); r.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                bool firmware = analyse.Mises.Any(m => m.Firmware);
                string t = "Décoche ce que tu ne veux pas. Ferme tes jeux avant de continuer. L'écran, le son ou le réseau peuvent couper un instant.";
                if (firmware) t += "\nLes micrologiciels (BIOS, firmware) ne sont pas cochés : à réserver à quelqu'un qui sait ce qu'il fait.";
                t += "\nEn installant, tu acceptes les licences de ces pilotes.";
                r.Controls.Add(new Label { Text = t, AutoSize = true, MaximumSize = new Size(P(640), 0), Margin = new Padding(0, 0, 0, P(10)), UseMnemonic = false }, 0, 0);
                var liste = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false, Margin = new Padding(0), HorizontalScrollbar = true, BorderStyle = BorderStyle.FixedSingle };
                foreach (var m in analyse.Mises) liste.Items.Add(m.Titre + " · " + m.Source + (m.Taille > 0 ? " (" + Moteur.Octets(m.Taille) + ")" : ""), !m.Firmware);
                r.Controls.Add(liste, 0, 1);
                var bas = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, P(10), 0, 0) };
                var oui = new Button { DialogResult = DialogResult.OK }; var non = new Button { DialogResult = DialogResult.Cancel };
                Bouton(oui, "Installer", true); Bouton(non, "Annuler", false);
                bas.Controls.Add(oui); bas.Controls.Add(non);
                r.Controls.Add(bas, 0, 2);
                f.Controls.Add(r); f.AcceptButton = oui; f.CancelButton = non;
                if (f.ShowDialog(this) != DialogResult.OK) return null;
                return liste.CheckedIndices.Cast<int>().Select(i => analyse.Mises[i]).ToList();
            }
        }

        void Enregistrer()
        {
            using (var d = new SaveFileDialog { FileName = "Rapport pilotes.txt", Filter = "Fichier texte|*.txt", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { File.WriteAllText(d.FileName, Moteur.Rapport(analyse), new UTF8Encoding(true)); }
                catch (Exception e) { MessageBox.Show(this, e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }

    /// <summary>Données fictives pour voir l'interface sans toucher au PC (MesPilotes.exe --demo).</summary>
    public static class Demo
    {
        public static Analyse Creer()
        {
            var a = new Analyse { Ordinateur = "PC de démonstration", Windows = "Microsoft Windows 11 Famille (26200)" };
            Action<string, string, string, string, string, Etat, string, string> c = (cat, nom, four, ver, date, etat, detail, id) =>
                a.Composants.Add(new Composant { Categorie = cat, Nom = nom, Fournisseur = four, Version = ver, Date = Moteur.DateWmi(date), Etat = etat, Detail = detail, Ids = new List<string> { id } });
            c("Processeur", "Intel(R) Core(TM) i5-12400F", "", "", "", Etat.Info, "", "");
            c("Carte mère", "Micro-Star International Co., Ltd. B660M (exemple)", "", "", "", Etat.Info, "", "");
            c("BIOS", "American Megatrends International, LLC.", "", "1.50", "20230612", Etat.Info, "", "");
            c("Mémoire", "16 Go (2 barrettes, 3200 MHz)", "", "", "", Etat.Info, "", "");
            c("Disque", "SSD NVMe (931 Go)", "", "", "", Etat.Info, "", "");
            c("Carte graphique", "NVIDIA GeForce RTX 3060", "NVIDIA", "561.09", "20240905", Etat.Rien, "", "GPU");
            c("Réseau", "Intel(R) Wi-Fi 6 AX201", "Intel", "22.80.1.1", "20210920", Etat.Rien, "", "WIFI");
            c("Réseau", "Realtek PCIe GbE Family Controller", "Realtek", "10.50.511.2021", "20210511", Etat.Rien, "", "LAN");
            c("Son", "Realtek High Definition Audio", "Realtek", "6.0.9235.1", "20210915", Etat.Rien, "", "SON");
            c("Chipset et carte mère", "INTEL (23 éléments)", "INTEL", "10.1.18836.8283", "19680718", Etat.Rien, "", "");
            c("Autre", "Contrôleur SM Bus", "", "", "", Etat.Probleme, "Aucun pilote installé", "SMB");
            Action<string, string, string, string, long> f = (titre, source, version, id, taille) =>
                a.Mises.Add(new MajPilote { Titre = titre, Source = source, Version = version, Mode = ModeInstall.Programme, Taille = taille, Ids = new List<string> { id } });
            f("Carte graphique NVIDIA 621.47", "NVIDIA", "621.47", "GPU", 0);
            f("Realtek High Definition Audio 6.0.9900.1", "Catalogue Microsoft", "6.0.9900.1", "SON", 41000000);
            f("Intel Wireless Wi-Fi 23.170.0.1", "Intel", "23.170.0.1", "WIFI", 0);
            a.Mises.Add(new MajPilote { Titre = "INTEL - System - 10.1.42.8", HardwareId = "SMB", Taille = 90000 });
            a.Mises.Add(new MajPilote { Titre = "Exemple - Firmware - 1.60", Classe = "Firmware", Taille = 16000000 });
            a.AJour.Add("LAN");
            a.Outils = Moteur.OutilsPour("Micro-Star International Co., Ltd.", "MS-7D43", "Micro-Star International Co., Ltd.", "B660M (exemple)", "Intel(R) Core(TM) i5-12400F", a.Composants);
            Moteur.Marquer(a);
            return a;
        }
    }
}
