using System;
using System.Collections.Generic;
using System.Linq;
using MesPilotes;

static class Tests
{
    static int ko;
    static void V(bool b, string n) { Console.WriteLine((b ? "ok   " : "ECHEC ") + n); if (!b) ko++; }
    static Composant C(string cat, string nom, string four, string date, string id)
    { return new Composant { Categorie = cat, Nom = nom, Fournisseur = four, Date = Moteur.DateWmi(date), Etat = Etat.Rien, Ids = new List<string> { id } }; }
    static List<Outil> O(string pc, string mpc, string cm, string mcm, string cpu, string gpu)
    { return Moteur.OutilsPour(pc, mpc, cm, mcm, cpu, new List<Composant> { C("Carte graphique", gpu, "", "", "") }); }

    /// <summary>Tests.exe --reseau : interroge les vrais serveurs pour un PC d'exemple, sans rien télécharger ni installer.</summary>
    static int EnLigne()
    {
        string relais = Environment.GetEnvironmentVariable("HTTPS_PROXY");
        if (!string.IsNullOrEmpty(relais)) System.Net.WebRequest.DefaultWebProxy = new System.Net.WebProxy(relais);
        var a = Pc(new Composant { Classe = "DISPLAY", Categorie = "Carte graphique", Nom = "NVIDIA GeForce RTX 5070 Ti", Fournisseur = "NVIDIA", Version = "616.92", Etat = Etat.Rien, Ids = new List<string> { @"PCI\VEN_10DE&DEV_2C05&SUBSYS_00000000" } },
            new Composant { Classe = "DISPLAY", Categorie = "Carte graphique", Nom = "AMD Radeon RX 7800 XT", Fournisseur = "Advanced Micro Devices, Inc.", Version = "31.0", Etat = Etat.Rien, Ids = new List<string> { @"PCI\VEN_1002&DEV_747E&SUBSYS_00000000" } },
            P("NET", "Intel Wi-Fi 6 AX200", "Intel", "23.100.0.4", @"PCI\VEN_8086&DEV_2723&SUBSYS_00848086&REV_1A"),
            P("BLUETOOTH", "Intel Bluetooth", "Intel Corporation", "23.40.0.2", @"USB\VID_8087&PID_0029&REV_0001"),
            P("NET", "Realtek PCIe GbE", "Realtek", "10.50.511.2021", @"PCI\VEN_10EC&DEV_8168&SUBSYS_7C911462"));
        a.FabricantCarte = "ASUSTeK COMPUTER INC."; a.ModeleCarte = "PRIME B550M-A";
        a.Pilotes.Add(Asus("MEDIA", "Realtek Semiconductor Corp.", "6.0.9235.1", @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897&SUBSYS_10438797"));
        a.Pilotes.Add(Asus("SYSTEM", "Advanced Micro Devices", "5.12.0.38", @"PCI\VEN_1022&DEV_790B&SUBSYS_87C01043"));
        a.Pilotes.Add(Asus("SYSTEM", "INTEL", "10.1.46.3", @"PCI\VEN_8086&DEV_7A06&SUBSYS_7D991462"));
        a.Composants.Add(new Composant { Categorie = "Processeur", Nom = "AMD Ryzen 7 7800X3D" });
        Fabricants.Chercher(a, Console.WriteLine); Fabricants.Departager(a); Moteur.Marquer(a);
        foreach (var m in a.Mises.Where(m => m.Mode == ModeInstall.Cab))
            Fabricants.LireLien(Reseau.Texte("https://www.catalog.update.microsoft.com/DownloadDialog.aspx", Reseau.Microsoft, Fabricants.DemandeLien(m.UpdateId)), m);
        foreach (var m in a.Mises) Console.WriteLine(m.Source + " | " + m.Titre + " | " + m.Url + " " + m.Arguments + " | " + m.Empreinte);
        foreach (var t in a.Avertissements) Console.WriteLine("! " + t);
        V(a.Avertissements.Count == 0 && a.Mises.Count == 8 && a.Mises.All(m => Reseau.HoteOfficiel(m.Url, m.Domaines)), "les 8 pilotes sont trouvés en ligne");
        return ko;
    }

    static int Main(string[] args)
    {
        if (args.Contains("--reseau")) return EnLigne();
        if (args.Contains("--installation")) return Installation();
        V(Moteur.VersionNvidia("32.0.15.6192") == "561.92", "version NVIDIA");
        V(Moteur.VersionNvidia("bizarre") == "bizarre", "version NVIDIA illisible");
        V(Moteur.DateWmi("20260909000000.******+***") == new DateTime(2026, 9, 9), "date WMI");
        V(Moteur.DateWmi("") == null, "date vide");
        V(!Moteur.EstUnePanne(22) && !Moteur.EstUnePanne(45) && Moteur.EstUnePanne(28), "désactivé ou débranché n'est pas une panne");
        V(!Moteur.AAfficher(@"SWD\MSRRAS\X", "NET", "Microsoft") && Moteur.AAfficher(@"PCI\VEN_10DE", "DISPLAY", "NVIDIA"), "filtre des périphériques virtuels");
        V(new[] { "a|MSI", "Hewlett-Packard|HP" }.Length == 2 && O("HP", "Pavilion", "HP", "8A3C", "AMD Ryzen 5", "AMD Radeon").Select(x => x.Titre).SequenceEqual(new[] { "AMD (graphique et chipset)", "PC HP" }), "portable HP AMD");
        V(O("System manufacturer", "System Product Name", "ASUSTeK COMPUTER INC.", "PRIME B550", "Intel i5", "NVIDIA GeForce GTX 1660").Select(x => x.Titre).SequenceEqual(new[] { "Carte graphique NVIDIA", "ASUS", "Intel (Wi-Fi, Bluetooth, graphique)" }), "PC monté ASUS Intel NVIDIA");
        V(O("Inconnu", "X", "Marque Z", "Y", "Autre", "Autre").Count == 0, "fabricant inconnu");
        V(Moteur.NomOrdinateur("Micro-Star International Co., Ltd.", "MS-7D99", "Micro-Star International Co., Ltd.", "B760M GAMING PLUS WIFI (MS-7D99)") == "MSI B760M GAMING PLUS WIFI (MS-7D99)", "nom MSI");

        var g = Moteur.Regrouper(new List<Composant> { C("Chipset et carte mère", "A", "INTEL", "19680718", "1"), C("Chipset et carte mère", "B", "INTEL", "20250101", "2"), C("Son", "R", "Realtek", "20250101", "3") });
        var ch = g.Single(x => x.Categorie == "Chipset et carte mère");
        V(g.Count == 2 && ch.Nom == "INTEL (2 éléments)" && ch.Date.Value.Year == 2025 && ch.Ids.Count == 2, "regroupement du chipset");

        var a = new Analyse();
        a.Composants.Add(C("Son", "R", "Realtek", "20250101", "HDA\\X"));
        a.Mises.Add(new MajPilote { Titre = "vieux", HardwareId = "hda\\x", Date = new DateTime(2023, 1, 1) });
        a.Mises.Add(new MajPilote { Titre = "neuf", HardwareId = "hda\\x", Date = new DateTime(2026, 1, 1) });
        Moteur.RetirerPlusAnciens(a); Moteur.Marquer(a);
        V(a.Mises.Count == 1 && a.Mises[0].Titre == "neuf" && a.Composants[0].Etat == Etat.MiseAJour, "un pilote plus ancien n'est jamais proposé");
        V(new MajPilote { Titre = "Lenovo - Firmware - 1.2" }.Firmware && !new MajPilote { Titre = "Intel - net - 23" }.Firmware, "firmware repéré");
        V(Moteur.Rapport(Demo.Creer()).Contains("Aucun pilote installé"), "rapport");
        string dm = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mydrivers-" + Guid.NewGuid()), sous = System.IO.Path.Combine(dm, "Kavinsky");
        System.IO.Directory.CreateDirectory(sous);
        System.IO.File.WriteAllText(System.IO.Path.Combine(dm, "nightcall.txt"), ""); System.IO.File.WriteAllText(System.IO.Path.Combine(dm, "autre.mp3"), "");
        V(Musique.Trouver(dm) == "" && Musique.Trouver("") == "", "musique : rien si aucun fichier audio ne convient");
        System.IO.File.WriteAllText(System.IO.Path.Combine(sous, "Kavinsky - NightCall.M4A"), "");
        V(Musique.Trouver(dm).EndsWith("NightCall.M4A"), "musique : trouvée dans le dossier Musique");
        System.IO.Directory.Delete(dm, true);
        Fabricant();
        Nouveautes();
        if (System.IO.Path.DirectorySeparatorChar == '\\') SousWindows();
        Console.WriteLine(ko == 0 ? "TOUT PASSE" : ko + " ECHEC(S)");
        return ko;
    }

    static Analyse Pc(params Composant[] p)
    { var a = new Analyse { Build = 26200, VersionWindows = "25H2", Pilotes = p.ToList() }; a.Composants = Moteur.Regrouper(a.Pilotes); return a; }

    static Composant P(string classe, string nom, string four, string version, params string[] ids)
    { return new Composant { Categorie = classe == "NET" ? "Réseau" : classe == "SYSTEM" ? "Chipset et carte mère" : "Son", Classe = classe, Nom = nom, Fournisseur = four, Version = version, Etat = Etat.Rien, Ids = ids.ToList() }; }

    static void Fabricant()
    {
        V(Fabricants.Comparer("23.170.0.1", "23.100.0.4") > 0 && Fabricants.Comparer("6.0.10007.1", "6.0.9879.1") > 0 && Fabricants.Comparer("1.0", "1.0.0") == 0, "comparaison des versions");
        V(Fabricants.Correspond("VEN_8086&DEV_2723&SUBSYS_*8086", new[] { @"PCI\VEN_8086&DEV_2723&SUBSYS_00848086&REV_1A" }) && !Fabricants.Correspond("VEN_8086&DEV_2723&SUBSYS_*8086", new[] { @"PCI\VEN_8086&DEV_2723&SUBSYS_16541A56&REV_1A" }) && Fabricants.Correspond("VID_8087&PID_0029", new[] { @"USB\VID_8087&PID_0029&REV_0001" }) && !Fabricants.Correspond("VEN_8086&DEV_272", new[] { @"PCI\VEN_8086&DEV_2723" }) && !Fabricants.Correspond("VEN_8086", new[] { @"PCI\VEN_8086&DEV_2723" }), "identifiant matériel");
        V(Fabricants.Precis(new[] { @"PCI\CC_0300", @"USB\Class_E0", @"PCI\VEN_1&DEV_2" }).Count == 1, "identifiants génériques écartés");
        V(Reseau.HoteOfficiel("https://us.download.nvidia.com/x.exe", Reseau.Nvidia) && !Reseau.HoteOfficiel("http://us.download.nvidia.com/x.exe", Reseau.Nvidia)
            && !Reseau.HoteOfficiel("https://nvidia.com.pirate.fr/x.exe", Reseau.Nvidia) && !Reseau.HoteOfficiel("https://fauxnvidia.com/x.exe", Reseau.Nvidia), "seuls les sites officiels sont acceptés");
        V(Signature.Organisation("CN=NVIDIA Corporation, OU=IT, O=NVIDIA Corporation, L=Santa Clara") == "NVIDIA Corporation" && Signature.Organisation("CN=x, O=\"Advanced Micro Devices, Inc.\", C=US") == "Advanced Micro Devices, Inc."
            && Signature.EditeurAccepte("Intel Corporation", "Intel") && !Signature.EditeurAccepte("Intelligence Pirate", "Intel"), "éditeur du certificat");

        const string liste = "<LookupValueSearch><LookupValues><LookupValue ParentID=\"1\"><Name>GeForce RTX 3060 Laptop GPU</Name><Value>938</Value></LookupValue><LookupValue><Name>GeForce RTX 3060</Name><Value>929</Value></LookupValue><LookupValue><Name>GeForce GTX 1060</Name><Value>817</Value></LookupValue></LookupValues></LookupValueSearch>";
        V(Fabricants.CarteNvidia(liste, "NVIDIA GeForce RTX 3060") == "929" && Fabricants.CarteNvidia(liste, "NVIDIA GeForce RTX 3060 Laptop GPU") == "938" && Fabricants.CarteNvidia(liste, "NVIDIA GeForce GTX 1060 6GB") == "817" && Fabricants.CarteNvidia(liste, "NVIDIA GeForce RTX 9999") == null, "carte NVIDIA");
        var nv = Fabricants.LireNvidia("{\"Success\":\"1\",\"IDS\":[{\"downloadInfo\":{\"Version\":\"621.47\",\"DownloadURL\":\"https://us.download.nvidia.com/Windows/621.47/a.exe\"}}]}");
        V(nv != null && nv.Version == "621.47" && Fabricants.LireNvidia("{\"Success\":\"0\"}") == null, "réponse NVIDIA");

        const string wifi = @"PCI\VEN_8086&DEV_2723";
        string intel = "[" + Paquet("Wi-Fi ancien", "23.100.0.4", "WiFi-23.100.0-Driver64.exe", wifi) + "," + Paquet("Wi-Fi", "23.170.0.1", "WiFi-23.170.0-Driver64.exe", wifi) + "," + Paquet("Killer", "99.0.0.1", "Killer.exe", wifi) + "," + Paquet("Vieux Windows", "98.0.0.1", "WiFi-98.exe", wifi).Replace("windows-11-25h2-64", "windows-10-22h2-64") + "]";
        var a = Pc(P("NET", "Intel Wi-Fi", "Intel", "23.100.0.4", wifi + "&SUBSYS_00848086", @"PCI\CC_0280"), P("NET", "Realtek GbE", "Realtek", "10.1", @"PCI\VEN_10EC&DEV_8168&SUBSYS_7D991462", @"PCI\CC_0280"));
        var r = Fabricants.LireIntel(intel, a);
        V(r.Count == 1 && r[0].Version == "23.170.0.1" && r[0].Arguments == "-q -s", "Intel : le paquet le plus récent");
        a.Mises.AddRange(r);
        a.Mises.Add(new MajPilote { Titre = "Intel - net - 23.120", HardwareId = wifi + "&SUBSYS_00848086" });
        a.Mises.Add(new MajPilote { Titre = "Son", HardwareId = "HDA" });
        Fabricants.Departager(a); Moteur.Marquer(a);
        V(a.Mises.Count == 2 && a.Mises[1].Source == "Intel", "le fabricant remplace Windows Update, le réseau passe en dernier");
        V(a.Composants.Single(c => c.Nom == "Intel Wi-Fi").Etat == Etat.MiseAJour && a.Composants.Single(c => c.Nom == "Realtek GbE").Etat != Etat.MiseAJour, "un identifiant générique ne mélange pas deux cartes");
        var b = Pc(P("NET", "Intel Wi-Fi", "Intel", "23.170.0.1", wifi));
        V(Fabricants.LireIntel(intel, b).Count == 0 && b.AJour.Contains(wifi), "Intel déjà à jour");

        var amd = Fabricants.LireAmd("<a href=\"https://drivers.amd.com/drivers/installer/26.20/whql/amd-software-adrenalin-edition-26.12.1-minimalsetup-261214_web.exe\">");
        V(amd != null && amd.Version == "26.12.1" && Fabricants.LireAmd("rien") == null, "lien AMD");

        const string cat = "<tr id=\"11111111-2222-3333-4444-555555555555_R0\" style=\"\"><td></td><td><a>Realtek - MEDIA - 6.0.10007.1</a></td><td>Windows 11 Client, version 24H2 and later, Servicing Drivers</td><td>Drivers (Sound)</td><td>12/1/2026</td><td>6.0.10007.1</td><td><span id=\"x_size\">117 MB</span><span class=\"noDisplay\" id=\"x_originalSize\">122683392</span></td><td></td></tr>";
        var lignes = Fabricants.LireCatalogue(cat);
        var son = P("MEDIA", "Realtek", "Realtek Semiconductor Corp.", "6.0.9879.1", @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897&SUBSYS_14627D99&REV_1004", @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897&SUBSYS_14627D99");
        V(lignes.Count == 1 && lignes[0].Taille == 122683392 && lignes[0].Date == new DateTime(2026, 12, 1), "lecture du catalogue");
        V(Fabricants.IdPrecis(son) == @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897&SUBSYS_14627D99" && Fabricants.Choisir(lignes, son, a) != null && Fabricants.Choisir(lignes, son, new Analyse { Build = 22631, VersionWindows = "23H2" }) == null && Fabricants.Choisir(lignes, son, new Analyse { Build = 19045, VersionWindows = "22H2" }) == null, "catalogue : bon modèle et bon Windows");
        son.Version = "6.0.10007.1"; V(Fabricants.Choisir(lignes, son, a) == null, "catalogue : rien si déjà à jour");
        var lien = new MajPilote(); Fabricants.LireLien("downloadInformation[0].files[0].url = 'http://catalog.s.download.windowsupdate.com/d/a.cab';\ndownloadInformation[0].files[0].digest = 'qZk+NkcGgWq6PiVxeFDCbJzQ2J0=';", lien);
        V(Fabricants.ArgumentsIntel("https://x/gfx_win_101.9261.exe", "--nouninstall") == "-s --nouninstall" && Fabricants.ArgumentsIntel("https://x/w.exe", "-s -overwrite") == "-s -overwrite" && Fabricants.ArgumentsIntel("https://x/w.exe", "& calc") == "-s", "options d'Intel");
        V(lien.Url == "https://catalog.s.download.windowsupdate.com/d/a.cab" && lien.Empreinte == "qZk+NkcGgWq6PiVxeFDCbJzQ2J0=", "lien du catalogue");
        string f = System.IO.Path.GetTempFileName(); System.IO.File.WriteAllText(f, "abc");
        V(Fabricants.EmpreinteOk(f, "a9993e364706816aba3e25717850c26c9cd0d89d") && Fabricants.EmpreinteOk(f, "qZk+NkcGgWq6PiVxeFDCbJzQ2J0=") && !Fabricants.EmpreinteOk(f, "b9993e364706816aba3e25717850c26c9cd0d89d") && !Fabricants.EmpreinteOk(f, "n'importe quoi"), "empreinte des fichiers");
        System.IO.File.Delete(f);
        V(Fabricants.NomFichier("https://x.com/a%20b.exe") == "a_20b.exe" || Fabricants.NomFichier("https://x.com/a%20b.exe") == "a_b.exe", "nom de fichier sans surprise");
    }

    static bool Refuse(Action a) { try { a(); return false; } catch (InvalidOperationException) { return true; } }

    /// <summary>Contrôles qui demandent un vrai Windows, en administrateur.</summary>
    static void SousWindows()
    {
        string signe = Environment.ExpandEnvironmentVariables(@"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe");
        if (System.IO.File.Exists(signe))
        {
            V(!Refuse(() => Signature.Exiger(signe, "Microsoft")), "signature valide acceptée");
            V(Refuse(() => Signature.Exiger(signe, "NVIDIA")), "mauvais éditeur refusé");
            string copie = System.IO.Path.GetTempFileName(); var o = System.IO.File.ReadAllBytes(signe); o[o.Length / 2] ^= 1; System.IO.File.WriteAllBytes(copie, o);
            V(Refuse(() => Signature.Exiger(copie, "Microsoft")), "fichier modifié refusé");
            System.IO.File.Delete(copie);
        }
        else Console.WriteLine("saute : msedge.exe absent, signature non testée");
        V(Refuse(() => Signature.Exiger(System.Reflection.Assembly.GetExecutingAssembly().Location, "Microsoft")), "fichier non signé refusé");
        string d = Fabricants.DossierProtege();
        V(System.IO.Directory.GetAccessControl(d).GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier)).Count == 2, "dossier réservé aux administrateurs");
        System.IO.Directory.Delete(d);
        V(Fabricants.Lancer(Environment.SystemDirectory + @"\cmd.exe", "/c exit 5", false, 1) == 5, "code de retour d'un installateur");
        var a = Moteur.Detecter(x => { });
        V(a.Build > 10000 && a.Composants.Any(c => c.Categorie == "Processeur") && a.Pilotes.Count > 0, "détection réelle : " + a.Composants.Count + " lignes");
    }

    static Composant Asus(string classe, string four, string version, string id)
    { return new Composant { Categorie = classe, Classe = classe, Nom = four, Fournisseur = four, Version = version, Etat = Etat.Rien, Ids = new List<string> { id } }; }

    static void Nouveautes()
    {
        var son = Asus("MEDIA", "Realtek Semiconductor Corp.", "6.0.9235.1", @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897&SUBSYS_10438797");
        var lan = Asus("NET", "Realtek", "10.50.511.2021", @"PCI\VEN_10EC&DEV_8168&SUBSYS_87D71043");
        V(CarteMere.Convient("Audio", "Realtek Audio Driver", "6.0.9888.1", son) && !CarteMere.Convient("Audio", "Realtek USB Audio", "6.3.9600.2342", son) && !CarteMere.Convient("LAN", "Realtek LAN", "6.0.9999.1", son), "ASUS : bon pilote audio");
        V(CarteMere.Convient("LAN", "Realtek RTL8111H LAN driver", "1168.27.50.919", lan) && !CarteMere.Convient("LAN", "RTL 8125 LAN driver", "1125.31.50.603", lan) && !CarteMere.Convient("LAN", "Intel I226 LAN", "10.99.1.1", lan), "ASUS : bonne puce réseau");
        var liste = Fabricants.Json("{\"Product\":[{\"PDId\":\"1\",\"PDName\":\"PRIME B550M-A (WI-FI)\"},{\"PDId\":\"2\",\"PDName\":\"PRIME B550M-A\"}]}");
        V(Fabricants.Chaine(CarteMere.TrouverCarte(liste, "PRIME B550M-A"), "PDId") == "2" && CarteMere.TrouverCarte(liste, "PRIME B550M") == null, "ASUS : nom exact de la carte");
        V(CarteMere.Adresse("/pub/a.zip?model=X Y") == "https://dlcdnets.asus.com/pub/a.zip" && CarteMere.Adresse("https://pirate.fr/a.zip") == null && CarteMere.Adresse("/a.exe") == null, "ASUS : adresse des fichiers");
        var amd = CarteMere.LireChipsetAmd("<a href=\"https://drivers.amd.com/drivers/amd_chipset_software_8.11.26.148.exe\">");
        V(amd != null && amd.Version == "8.11.26.148" && amd.Chipset, "chipset AMD");
        var ci = Asus("SYSTEM", "INTEL", "10.1.46.3", @"PCI\VEN_8086&DEV_7A06&SUBSYS_7D991462");
        V(Fabricants.IdChipsetIntel(ci) == @"PCI\VEN_8086&DEV_7A06" && Fabricants.IdChipsetIntel(Asus("SYSTEM", "Intel", "2413.5.67.0", ci.Ids[0])) == null, "chipset Intel : pas le moteur de gestion");

        var s = new Sauvegarde { Id = Guid.NewGuid().ToString("N"), Nom = "é", Source = "NVIDIA", Titre = "T 2", Remis = true, Appareils = new List<AncienPilote> { new AncienPilote { HardwareId = son.Ids[0], Inf = "oem1.inf" } } };
        var l = Retour.Decoder(Retour.Coder(new List<Sauvegarde> { s, new Sauvegarde { Id = @"..\..\x" } }));
        V(l.Count == 1 && l[0].Nom == "é" && l[0].Appareils[0].Inf == "oem1.inf", "journal des anciens pilotes");
        var m = new MajPilote { Titre = "T 2", Source = "NVIDIA", Appareils = new List<Composant> { son } };
        bool retire = Retour.DejaRetire(m, l); m.Titre = "T 3";
        V(retire && !Retour.DejaRetire(m, l), "une version retirée n'est pas reposée d'office, la suivante oui");

        V(Veille.LireVersion("2.3.0\n", "2.2.0") == "2.3.0" && Veille.LireVersion("2.2.0", "2.2.0") == "" && Veille.LireVersion("<html>9.9", "2.2.0") == "", "nouvelle version de l'application");
        V(!System.IO.File.Exists("version.txt") || System.IO.File.ReadAllText("version.txt").Trim() == Veille.Version, "version.txt suit l'application");
        V(Veille.Annonce(0, "") == "" && Veille.Annonce(2, "").StartsWith("2 nouveaux"), "annonce mensuelle");
        var x = new System.Xml.XmlDocument(); x.LoadXml(Veille.Xml(@"C:\a & b\x.exe", "S-1-5-18", new DateTime(2026, 1, 31)).Replace("encoding=\"UTF-16\"", ""));
        V(x.GetElementsByTagName("Day")[0].InnerText == "28" && x.GetElementsByTagName("Command")[0].InnerText == @"C:\a & b\x.exe", "tâche mensuelle");

        string dz = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mydrivers-" + Guid.NewGuid().ToString("N")); System.IO.Directory.CreateDirectory(dz);
        Zip(dz + "/bon.zip", "WIN11/64/a.inf"); Zip(dz + "/mal.zip", "../../pirate.inf"); Zip(dz + "/vide.zip", "setup.exe");
        Fabricants.Deballer(dz + "/bon.zip", dz + "/x");
        V(System.IO.File.Exists(dz + "/x/WIN11/64/a.inf") && Refuse(() => Fabricants.Deballer(dz + "/mal.zip", dz + "/y")) && Refuse(() => Fabricants.Deballer(dz + "/vide.zip", dz + "/z")), "archives : rien ne sort du dossier");
        System.IO.Directory.Delete(dz, true);
    }

    static void Zip(string f, string entree)
    {
        using (var z = new System.IO.Compression.ZipArchive(System.IO.File.Create(f), System.IO.Compression.ZipArchiveMode.Create))
        using (var w = new System.IO.StreamWriter(z.CreateEntry(entree).Open())) w.Write("x");
    }

    // ---------------------------------------------------------------- Tests.exe --installation : seulement sur une machine jetable (GitHub)

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct InfoAppareil { public int Taille; public Guid Classe; public int Instance; public IntPtr Reserve; }
    [System.Runtime.InteropServices.DllImport("setupapi.dll", SetLastError = true)]
    static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid classe, IntPtr fenetre);
    [System.Runtime.InteropServices.DllImport("setupapi.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern bool SetupDiCreateDeviceInfoW(IntPtr liste, string nom, ref Guid classe, string description, IntPtr fenetre, int options, ref InfoAppareil info);
    [System.Runtime.InteropServices.DllImport("setupapi.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern bool SetupDiSetDeviceRegistryPropertyW(IntPtr liste, ref InfoAppareil info, int propriete, byte[] valeur, int taille);
    [System.Runtime.InteropServices.DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiCallClassInstaller(int fonction, IntPtr liste, ref InfoAppareil info);

    static void CreerAppareil(string hardwareId)
    {
        var classe = new Guid("4d36e97d-e325-11ce-bfc1-08002be10318");
        IntPtr l = SetupDiCreateDeviceInfoList(ref classe, IntPtr.Zero);
        var i = new InfoAppareil { Taille = System.Runtime.InteropServices.Marshal.SizeOf(typeof(InfoAppareil)) };
        byte[] id = System.Text.Encoding.Unicode.GetBytes(hardwareId + "\0\0");
        if (!SetupDiCreateDeviceInfoW(l, "System", ref classe, "Appareil de test My Drivers", IntPtr.Zero, 1, ref i) || !SetupDiSetDeviceRegistryPropertyW(l, ref i, 1, id, id.Length) || !SetupDiCallClassInstaller(0x19, l, ref i))
            throw new System.ComponentModel.Win32Exception();
    }

    static Composant Lire(string id)
    {
        using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\ROOT\SYSTEM"))
            foreach (string n in k.GetSubKeyNames())
                using (var a = k.OpenSubKey(n))
                {
                    if (!((a.GetValue("HardwareID") as string[]) ?? new string[0]).Contains(id)) continue;
                    var v = Moteur.PiloteActuel(@"ROOT\SYSTEM\" + n);
                    return new Composant { Categorie = "Chipset et carte mère", Classe = "SYSTEM", DeviceId = @"ROOT\SYSTEM\" + n, Nom = "Appareil de test", Fournisseur = "INTEL", Version = v[0], Inf = v[1], Etat = Etat.Rien, Ids = new List<string> { id } };
                }
        return null;
    }

    static int Installation()
    {
        // Un faux élément de chipset Intel, avec les vrais pilotes du catalogue Microsoft.
        const string id = @"PCI\VEN_8086&DEV_7A06";
        CreerAppareil(id);
        var a = Moteur.Detecter(t => { });
        var lignes = Fabricants.LireCatalogue(Reseau.Texte("https://www.catalog.update.microsoft.com/Search.aspx?q=" + Uri.EscapeDataString(id), Reseau.Microsoft, null));
        var vieux = lignes.Where(l => l.Version == "10.1.46.3").ToList();
        var ancien = Fabricants.Choisir(vieux, new Composant { Etat = Etat.Probleme }, a);
        Console.WriteLine("ancien : " + (ancien == null ? "introuvable" : ancien.Titre + ", " + ancien.Produits));
        var pose = new MajPilote { Source = "Catalogue Microsoft", Mode = ModeInstall.Cab, UpdateId = ancien.Id, Version = ancien.Version, Titre = "ancien", Domaines = Reseau.Microsoft, Ids = new List<string> { id }, Appareils = new List<Composant> { Lire(id) }, CodesOk = new[] { 0 }, CodesRedemarrage = new[] { 3010, 1641 } };
        var bilan = new List<ResultatMaj>();
        Moteur.Installer(new List<MajPilote> { pose }, bilan, (t, p) => { });
        var avant = Lire(id);
        using (var q = new System.Management.ManagementObjectSearcher("SELECT DeviceID, HardWareID, DriverVersion, InfName FROM Win32_PnPSignedDriver"))
            foreach (System.Management.ManagementBaseObject o in q.Get())
                if (Convert.ToString(o["DeviceID"]).StartsWith(@"ROOT\SYSTEM", StringComparison.OrdinalIgnoreCase)) Console.WriteLine("WMI : " + o["DeviceID"] + " | " + o["HardWareID"] + " | " + o["DriverVersion"] + " | " + o["InfName"]);
        V(bilan[0].Ok && avant != null && avant.Version == "10.1.46.3", "pose d'un vrai pilote : " + bilan[0].Erreur + (avant == null ? "" : avant.Version + " " + avant.Inf));

        var b = new Analyse { Build = a.Build, VersionWindows = a.VersionWindows, Pilotes = new List<Composant> { avant } }; b.Composants = Moteur.Regrouper(b.Pilotes);
        Fabricants.Chercher(b, Console.WriteLine); Moteur.Relier(b, Retour.Lire());
        foreach (var t in b.Avertissements) Console.WriteLine("! " + t);
        V(b.Mises.Count == 1 && !b.Mises[0].APart, "la mise à jour est trouvée");
        bilan.Clear(); Moteur.Installer(b.Mises, bilan, (t, p) => { });
        var apres = Lire(id);
        V(bilan[0].Ok && Fabricants.Comparer(apres.Version, avant.Version) > 0, "mise à jour réelle : " + avant.Version + " vers " + apres.Version + " " + bilan[0].Erreur);

        var j = Retour.Lire();
        V(j.Count == 1 && j[0].Avant == avant.Version, "ancien pilote gardé");
        Retour.Remettre(j[0]);
        V(Lire(id).Version == avant.Version, "retour en arrière : " + Lire(id).Version);
        Moteur.Relier(b, Retour.Lire());
        V(b.Mises[0].Retire, "la version retirée n'est plus proposée d'office");

        Veille.Activer(); V(Veille.Active(), "vérification mensuelle activée");
        Veille.Couper(); V(!Veille.Active(), "vérification mensuelle coupée");
        Console.WriteLine(ko == 0 ? "TOUT PASSE" : ko + " ECHEC(S)");
        return ko;
    }

    static string Paquet(string nom, string version, string fichier, string id)
    { return "{\"Name\":\"" + nom + "\",\"Files\":[{\"Url\":\"https://downloadmirror.intel.com/1/" + fichier + "\",\"Hash\":\"\",\"Size\":5,\"OperatingSystems\":[\"windows-11-25h2-64\"]}],\"Components\":[{\"Category\":\"Wireless\",\"Version\":\"" + version + "\",\"DetectionValues\":[\"" + id.Substring(4) + "\"]}]}"; }
}
