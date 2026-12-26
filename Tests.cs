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
        L.Anglais = false;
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
        PourTous();
        PremierEssai();
        DeuxLangues();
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
        // My Drivers se remplace pendant qu'il tourne
        string ici = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "essai " + Guid.NewGuid().ToString("N")), cible = System.IO.Path.Combine(ici, "MyDrivers.exe"), neuf = System.IO.Path.Combine(ici, "neuf.exe");
        System.IO.Directory.CreateDirectory(ici); System.IO.File.Copy("MyDrivers.exe", cible); System.IO.File.Copy("MyDrivers.exe", neuf);
        using (var plus = System.IO.File.Open(neuf, System.IO.FileMode.Append)) plus.WriteByte(0);   // une « nouvelle » version, reconnaissable à sa taille
        Func<string, string> sha = x => { using (var h = System.Security.Cryptography.SHA256.Create()) return string.Concat(h.ComputeHash(System.IO.File.ReadAllBytes(x)).Select(b => b.ToString("x2"))); };
        long avant = new System.IO.FileInfo(cible).Length; string bonne = sha(neuf);
        Veille.Controler(neuf, bonne, System.IO.File.ReadAllText("version.txt").Trim());
        V(Refuse(() => Veille.Controler(neuf, sha(cible), "2.6.0")) && Refuse(() => Veille.Controler(neuf, bonne, "9.9.9")) && Refuse(() => Veille.Controler(neuf, "<html>", "2.6.0")), "nouvelle version abîmée ou mal numérotée refusée");
        using (var vieux = System.Diagnostics.Process.Start(cible, "--demo"))
        {
            System.Threading.Thread.Sleep(3000);
            V(Refuse(() => Veille.Remplacer(neuf, cible, new string('0', 64), "--demo")) && new System.IO.FileInfo(cible).Length == avant && !System.IO.File.Exists(cible + ".ancien"), "remplacement raté : l'ancienne version revient");
            Veille.Remplacer(neuf, cible, bonne, "--demo --nouvelle");
            V(!vieux.HasExited && new System.IO.FileInfo(cible).Length == avant + 1, "remplacement pendant que l'application tourne");
            System.Threading.Thread.Sleep(3000); vieux.Kill(); vieux.WaitForExit();
            for (int i = 0; i < 20 && System.IO.File.Exists(cible + ".ancien"); i++) System.Threading.Thread.Sleep(500);
            var ouverts = System.Diagnostics.Process.GetProcessesByName("MyDrivers").Where(p => { try { return p.MainModule.FileName.Equals(cible, StringComparison.OrdinalIgnoreCase); } catch (Exception) { return false; } }).ToList();
            V(ouverts.Count == 1 && !System.IO.File.Exists(cible + ".ancien"), "la nouvelle version s'ouvre et efface l'ancienne");
            foreach (var p in ouverts) { p.Kill(); p.WaitForExit(); }
        }
        System.Threading.Thread.Sleep(500); try { System.IO.Directory.Delete(ici, true); } catch (Exception) { }
        try { V(Simple.Lancer(Environment.SystemDirectory + @"\cmd.exe", "/c exit 5", 1) == 5, "programme lancé avec les droits normaux"); }
        catch (InvalidOperationException e) { Console.WriteLine("saute : droits normaux, " + e.Message); }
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
        V(Veille.Annonce(0, "", "") == "" && Veille.Annonce(2, "", "").StartsWith("2 mises") && Veille.Annonce(0, "", "Disque") == "Disque", "annonce mensuelle");
        var x = new System.Xml.XmlDocument(); x.LoadXml(Veille.Xml(@"C:\a & b\x.exe", "S-1-5-18", new DateTime(2026, 1, 31)).Replace("encoding=\"UTF-16\"", ""));
        V(x.GetElementsByTagName("Day")[0].InnerText == "28" && x.GetElementsByTagName("Command")[0].InnerText == @"C:\a & b\x.exe", "tâche mensuelle");

        string dz = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mydrivers-" + Guid.NewGuid().ToString("N")); System.IO.Directory.CreateDirectory(dz);
        Zip(dz + "/bon.zip", "WIN11/64/a.inf"); Zip(dz + "/mal.zip", "../../pirate.inf"); Zip(dz + "/vide.zip", "setup.exe");
        Fabricants.Deballer(dz + "/bon.zip", dz + "/x");
        V(System.IO.File.Exists(dz + "/x/WIN11/64/a.inf") && Refuse(() => Fabricants.Deballer(dz + "/mal.zip", dz + "/y")) && Refuse(() => Fabricants.Deballer(dz + "/vide.zip", dz + "/z")), "archives : rien ne sort du dossier");
        System.IO.Directory.Delete(dz, true);
    }

    static void PourTous()
    {
        V(Sante.Disque("D", 0, 7, 0, false).Niveau == Niveau.Bon && Sante.Disque("D", 1, 7, 0, false).Niveau == Niveau.Grave && Sante.Disque("D", 0, 95, 0, false).Niveau == Niveau.Attention && Sante.Disque("D", 0, -1, 3, false).Niveau == Niveau.Attention && Sante.Disque("D", 5, -1, 0, false).Niveau == Niveau.Inconnu && Sante.Disque("D", 0, -1, 0, true).Niveau == Niveau.Grave, "santé : disques");
        const long Go = 1L << 30;
        V(Sante.Place("C:", 3 * Go, 500 * Go, true).Niveau == Niveau.Grave && Sante.Place("C:", 40 * Go, 500 * Go, true).Niveau == Niveau.Attention && Sante.Place("C:", 200 * Go, 500 * Go, true).Niveau == Niveau.Bon && Sante.Place("D:", 40 * Go, 500 * Go, false).Niveau == Niveau.Bon, "santé : place libre");
        V(Sante.Explication("0x00000116").Contains("graphique") && Sante.Explication("0x1000007a").Contains("disque") && Sante.Explication("rien") == "", "santé : codes d'écran bleu");
        V(Sante.Plantages(new List<string>(), null, 0).Niveau == Niveau.Bon && Sante.Plantages(new List<string> { "0x9f" }, null, 0).Niveau == Niveau.Attention && Sante.Plantages(new List<string>(), null, 3).Niveau == Niveau.Attention, "santé : plantages");
        V(Sante.Ram(4000000, 2000000).Niveau == Niveau.Attention && Sante.Ram(16600000, 8000000).Niveau == Niveau.Bon && Sante.Pile(50000, 20000).Niveau == Niveau.Attention, "santé : mémoire et batterie");
        V(Sante.Phrase(new List<Constat> { Sante.Ram(16600000, 8000000) }) == "" && Sante.Phrase(new List<Constat> { Sante.Ram(4000000, 8000) }).Contains("1 point"), "santé : phrase de l'accueil");

        var avant = new Cliche { Son = true, Wifi = true, Appareils = new List<AppareilVu> {
            new AppareilVu { Id = @"PCI\W", Nom = "Intel Wi-Fi 6", Classe = "NET", Ids = new List<string> { "W" } }, new AppareilVu { Id = @"HDAUDIO\S", Nom = "Realtek", Classe = "MEDIA", Ids = new List<string> { "S" } },
            new AppareilVu { Id = @"USB\C", Nom = "Casque", Classe = "MEDIA", Ids = new List<string> { "C" } }, new AppareilVu { Id = @"USB\B", Nom = "Intel Bluetooth", Classe = "BLUETOOTH", Ids = new List<string> { "B" } } } };
        Func<Cliche> pareil = () => new Cliche { Son = true, Wifi = true, Appareils = avant.Appareils.Select(x => new AppareilVu { Id = x.Id, Nom = x.Nom, Classe = x.Classe, Ids = x.Ids }).ToList() };
        var apres = pareil(); bool rien = Epreuve.Comparer(avant, apres).Count == 0; apres.Appareils.RemoveAll(x => x.Nom == "Casque");
        V(rien && Epreuve.Comparer(avant, apres).Count == 0, "test : casque USB débranché, pas une panne");
        apres = pareil(); apres.Appareils[0].Code = 10; apres.Wifi = false; var so = Epreuve.Comparer(avant, apres);
        V(so.Count == 1 && so[0].Texte.StartsWith("Le Wi-Fi"), "test : Wi-Fi en panne, dit une seule fois");
        var j = new List<Sauvegarde> { new Sauvegarde { Id = "neuf", Appareils = new List<AncienPilote> { new AncienPilote { HardwareId = "w" } } }, new Sauvegarde { Id = "vieux", Appareils = new List<AncienPilote> { new AncienPilote { HardwareId = "W" } } }, new Sauvegarde { Id = "son", Appareils = new List<AncienPilote> { new AncienPilote { HardwareId = "S" } } } };
        avant.Sauvegardes.Add("vieux");
        V(Epreuve.Remedes(avant, so, j).Select(x => x.Id).SequenceEqual(new[] { "neuf" }), "test : seul le bon pilote est proposé au retour");
        apres = pareil(); apres.Appareils.RemoveAll(x => x.Classe == "BLUETOOTH"); apres.Son = false; so = Epreuve.Comparer(avant, apres);
        V(so.Count == 2 && Epreuve.Bilan(avant) == "Vérifié : le son, le réseau et le Bluetooth répondent toujours.", "test : Bluetooth et son perdus");

        V(Calme.EstUnJeu(@"C:\Program Files (x86)\Steam\steamapps\common\Hades\Hades.exe") && Calme.EstUnJeu(@"D:\Riot Games\VALORANT\live\v.exe") && !Calme.EstUnJeu(@"C:\Program Files (x86)\Steam\steamapps\common\wallpaper_engine\w.exe") && !Calme.EstUnJeu(@"C:\Program Files (x86)\Epic Games\Launcher\Portal\e.exe") && !Calme.EstUnJeu(@"C:\Windows\explorer.exe"), "jeux reconnus");

        V(Fabricants.Jour("Tue Dec 01, 2026") == new DateTime(2026, 12, 1) && Fabricants.Jour("2026-12-03T00:00:00Z") == new DateTime(2026, 12, 3) && Fabricants.Jour("2025/12/31") == new DateTime(2025, 12, 31) && Fabricants.Jour("261214") == new DateTime(2026, 12, 14) && Fabricants.Jour("bientôt") == null, "dates de sortie");
        var ch = CarteMere.LireChipsetAmd("<strong>Release Date</strong>\n<p>2026-12-03</p><a href=\"https://drivers.amd.com/drivers/amd_chipset_software_8.11.26.148.exe\"><strong>Release Date</strong> 2020-01-01");
        V(ch.Sortie == new DateTime(2026, 12, 3), "date du chipset AMD");
        var a = Pc(P("MEDIA", "Son", "R", "1.0", @"PCI\A")); a.Pilotes[0].Etat = Etat.Rien;
        a.Mises.Add(new MajPilote { Titre = "t", Mode = ModeInstall.Programme, Ids = new List<string> { @"PCI\A" }, Sortie = new DateTime(2026, 12, 20) });
        Moteur.Patienter(a, new DateTime(2026, 12, 25)); bool attend = a.Mises[0].APart; Moteur.Patienter(a, new DateTime(2026, 12, 27)); bool prend = !a.Mises[0].APart;
        foreach (var x in a.Composants) x.Etat = Etat.Probleme;
        Moteur.Patienter(a, new DateTime(2026, 12, 21));
        V(attend && prend && !a.Mises[0].Recent, "un pilote tout juste sorti attend une semaine, sauf si l'appareil est en panne");

        const string t = "\r   - \r                 \rNom                        ID                     Version      Disponible  Source\n-------------------------------------------------------------------------\n"
            + "Mozilla Firefox (x64 fr)   Mozilla.Firefox.fr     144.0        146.0       winget\nPython 3.12.1 (64-bit)     Python.Python.3.12     3.12.1       3.12.9\nVieux truc   Truc.Truc   < 1.2   1.3\nTronqué   Tres.Long…   1   2\n4 mises à niveau disponibles.\n\n"
            + "Ceux-ci demandent un choix :\nNom   ID   Version   Disponible\n-------------------------------\nDiscord   Discord.Discord   1.0.1   1.0.2\n";
        var l = Logiciels.LireTableau(t);
        V(l.Count == 3 && l[0].UpdateId == "Mozilla.Firefox.fr" && l[0].Version == "146.0" && !l[0].APart && l[1].Titre == "Python 3.12.1 (64-bit)" && l[1].Avant == "3.12.1" && l[1].APart && l[2].Avant == "< 1.2", "tableau de winget");
        V(Logiciels.Erreur(0) == "" && Logiciels.Redemarrage(unchecked((int)0x8A150109)) && Logiciels.Erreur(unchecked((int)0x8A150101)).StartsWith("Ferme") && Refuse(() => Logiciels.Installer(new MajPilote { UpdateId = "a & b" }, (x, y) => { })), "réponses de winget");

        V(Aide.Nettoyer(@"C:\Users\alice\x, PC-ALICE, Alice, aliceville", "alice", "PC-ALICE", @"C:\Users\alice") == @"[dossier personnel]\x, [nom], [nom], aliceville", "aide : nom masqué");
        V(Aide.Nom(new Composant { Nom = "Casque d'Alice", DeviceId = @"BTHENUM\X" }) == "Appareil Bluetooth" && Aide.Nom(new Composant { Nom = "RTX", DeviceId = @"PCI\X" }) == "RTX", "aide : appareils personnels masqués");
        var d = Demo.Creer(); string resume = Aide.Resume(d, "", Demo.Histoire());
        V(resume.Contains("écran bleu") && resume.Contains("Logiciels à mettre à jour : 2") && !resume.Contains("Firefox"), "aide : résumé sans la liste des logiciels");
    }

    /// <summary>En anglais, plus aucun mot français ne doit passer.</summary>
    static void DeuxLangues()
    {
        L.Anglais = true;
        try
        {
            var a = Demo.Creer(); string s = Aide.Resume(a, "", Demo.Histoire()) + string.Join("\n", a.Outils.Select(o => o.Titre + " " + o.Explication + " " + o.Bouton));
            foreach (var c in new[] { "0x116", "0x9f", "0x1a", "0x7a", "0x124", "0x1" }) s += "\n" + Sante.Explication(c);
            foreach (var c in new[] { Sante.Disque("D", 1, 7, 0, false), Sante.Disque("D", 0, 95, 0, false), Sante.Disque("D", 5, -1, 0, false), Sante.Place("C:", 1, 1L << 40, true), Sante.Ram(4000000, 1000), Sante.Pile(9, 1), Sante.Chaleur("D", 99, 70), Sante.Plantages(new List<string>(), null, 4) }) s += "\n" + c.Titre + " " + c.Texte;
            var fr = System.Text.RegularExpressions.Regex.Matches(s, @"\S*[éèêàçùôî«»]\S*|\b(le|la|les|des|du|un|une|vers|est|pas|mise|pilote|carte|Go|Mo|aucun|erreur)\b").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value).Distinct().ToList();
            V(fr.Count == 0, "anglais : rien n'est resté en français " + string.Join(" ", fr));
            V(L.Nom("Carte graphique") == "Graphics card" && Veille.Annonce(2, "", "") == "2 updates are ready." && L.Jour(new DateTime(2026, 12, 5)) == "5 Dec 2026", "anglais : catégories, annonce et dates");
        }
        finally { L.Anglais = false; }
        // Chaque catégorie montrée a sa traduction.
        L.Anglais = true; var sans = Demo.Creer().Composants.Select(c => c.Categorie).Distinct().Where(c => c != "BIOS" && L.Nom(c) == c).ToList(); L.Anglais = false;
        V(sans.Count == 0, "catégories traduites " + string.Join(" ", sans));
    }

    /// <summary>Ce que le premier essai sur un vrai PC a montré.</summary>
    static void PremierEssai()
    {
        Func<string, string, string, MajPilote> cab = (id, version, url) => new MajPilote { UpdateId = id, Titre = "INTEL " + id, Version = version, Url = url, Mode = ModeInstall.Cab, Source = "Catalogue Microsoft", Ids = new List<string> { id }, Taille = 10 };
        Func<Analyse> pc = () =>
        {
            var p = new[] { P("SYSTEM", "RC 010", "INTEL", "10.1.46.5", "A70D"), P("SYSTEM", "RC 060", "INTEL", "10.1.46.5", "A74D"), P("SYSTEM", "LPC", "INTEL", "10.1.46.5", "7A06") };
            foreach (var x in p) { x.Categorie = "Chipset et carte mère"; x.DeviceId = "PCI" + x.Ids[0]; }
            var a = Pc(p); a.Composants = Moteur.Regrouper(p.ToList()); return a;
        };
        var m = pc(); m.Mises.AddRange(new[] { cab("A70D", "10.1.49.12", "https://x/1.cab"), cab("A74D", "10.1.49.12", "https://x/1.CAB") });
        Moteur.Fusionner(m); Moteur.Relier(m, new List<Sauvegarde>());
        V(m.Mises.Count == 1 && m.Mises[0].Paquets.Count == 0 && m.Mises[0].Appareils.Count == 2, "même fichier sous deux numéros : une seule installation");
        m = pc(); m.Mises.AddRange(new[] { cab("A70D", "10.1.49.12", "https://x/1.cab"), cab("7A06", "10.1.49.12", "https://x/2.cab"), cab("A74D", "10.1.50.1", "") });
        Moteur.Fusionner(m); Moteur.Relier(m, new List<Sauvegarde>());
        V(m.Mises.Count == 2 && m.Mises[0].Paquets.Count == 2 && m.Mises[0].Appareils.Count == 2 && m.Mises[0].Taille == 20 && m.Mises[1].Version == "10.1.50.1", "deux fichiers de la même version : une seule ligne");
        m = pc(); Func<string, string, int, MajPilote> wu = (id, classe, mois) => new MajPilote { UpdateId = id, Titre = id, HardwareId = "7A06", Classe = classe, Date = new DateTime(2026, mois, 1) };
        m.Mises.AddRange(new[] { wu("vieux", "System", 1), wu("neuf", "System", 5), wu("extension", "Extension", 1) });
        Moteur.Fusionner(m);
        V(string.Join(",", m.Mises.Select(x => x.Titre)) == "neuf,extension", "Windows Update : le plus récent seulement");

        V(Fabricants.ArgumentsIntel("https://downloadmirror.intel.com/1/BT-24.90.0-64UWD-Win10-Win11.exe", "") == "/quiet /norestart" && Fabricants.ArgumentsIntel("https://downloadmirror.intel.com/1/WiFi-24.90.0-Driver64-Win10-Win11.exe", "") == "-q -s", "options des installateurs Intel");
        V(Moteur.Message(new InvalidOperationException("Raté.")) == "Raté." && Moteur.Message(new System.ComponentModel.Win32Exception(5)).Contains("0x"), "pas de code inutile dans les échecs");
        foreach (uint c in new uint[] { 0x8A15002B, 0x8A150006, 0x8A15008E, 0x8A15007D }) V(!Logiciels.Erreur(unchecked((int)c)).Contains("0x"), "message clair pour 0x" + c.ToString("X8"));
        m = new Analyse(); var refuse = new MajPilote { UpdateId = "Nefarius.HidHide", Version = "2.0" }; m.Mises.Add(refuse);
        Moteur.Rappeler(m, new List<Evenement> { new Evenement { Cle = refuse.Cle, Definitif = true, Raison = "non" } }); bool bloque = refuse.APart && refuse.Bloque == "non";
        refuse.Version = "2.1"; Moteur.Rappeler(m, new List<Evenement> { new Evenement { Cle = "Nefarius.HidHide|2.0", Definitif = true, Raison = "non" } });
        V(bloque && !refuse.APart, "une version refusée attend la suivante");
        V(Aide.Nom(new Composant { Nom = "XBOX Synthetic", DeviceId = @"SWD\SyntheticGamepadEnum\0" }) == "XBOX Synthetic" && Aide.Nom(new Composant { Nom = "Téléphone de Léa", DeviceId = @"SWD\DAFUPnPProvider\1" }) == "Appareil connecté" && Moteur.EstManetteFantome(@"SWD\SyntheticGamepadEnum\0"), "noms affichés sans rien de personnel");

        // Téléchargements à l'avance
        Func<string, ModeInstall, MajPilote> f = (t, mode) => new MajPilote { Titre = t, Mode = mode };
        var liste = new List<MajPilote> { f("a", ModeInstall.Cab), f("b", ModeInstall.Cab), f("c", ModeInstall.Zip), f("d", ModeInstall.Programme), f("e", ModeInstall.Programme), f("w", ModeInstall.WindowsUpdate), f("l", ModeInstall.Logiciel) };
        int ensemble = 0, max = 0, essaisB = 0; object verrou = new object(); Moteur.Arreter = false;
        using (var r = new Reserve(liste, (x, avance) =>
        {
            lock (verrou) { ensemble++; max = Math.Max(max, ensemble); if (x.Titre == "b") essaisB++; }
            System.Threading.Thread.Sleep(80); lock (verrou) ensemble--;
            if (x.Titre == "b" && essaisB == 1) throw new System.IO.IOException("coupure");
            return "fichier " + x.Titre;
        }, x => x.Titre != "e"))
        {
            var recus = liste.Where(x => x.Mode != ModeInstall.Logiciel).Select(x => r.Obtenir(x, (n, t) => { })).ToList();
            V(recus.SequenceEqual(new[] { "a", "b", "c", "d", "e", "w" }.Select(x => "fichier " + x)) && essaisB == 2 && max >= 2 && max <= 5 && liste[0].Pret, "téléchargements à l'avance, repris après une coupure (" + max + " ensemble)");
        }
        Moteur.Arreter = true; int faits = 0;
        using (var r = new Reserve(liste, (x, avance) => { faits++; return ""; }, x => true)) { System.Threading.Thread.Sleep(100); }
        V(faits == 0, "arrêt demandé : plus de téléchargement"); Moteur.Arreter = false;

        if (System.IO.Path.DirectorySeparatorChar == '\\') Ecran();

        // Le film de la route : lu par Windows, ou remplacé par des images unies ailleurs
        if (System.IO.Path.DirectorySeparatorChar == '/') Film.Autre = (n, p) => { for (int i = 0; i < p.Length; i++) p[i] = n; };
        using (var film = new Film())
        {
            Func<double, int[]> a = ici => film.Vue(ici, false, 0, true).ToArray();
            double arret = Film.Arrets[0]; int[] nuit = a(arret), suite = a(arret + 3), tour = a(arret + Film.Longueur);
            V(Film.Souci == "", "route : la vidéo se lit " + Film.Souci);
            V(nuit.SequenceEqual(tour) && !nuit.SequenceEqual(suite) && !film.Vue(arret, true, 1, true).SequenceEqual(nuit), "route : boucle et lever du jour");
            if (Film.Autre == null)   // chaque arrêt de la vidéo doit tomber exactement sur son image fixe
                foreach (int lieu in Film.Arrets)
                {
                    var fixe = (int[])typeof(Film).GetMethod("Fixe", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(film, new object[] { lieu * Film.ParMetre }); double ecart = 0; var image = a(lieu);
                    for (int i = 0; i < fixe.Length; i += 7) ecart += Math.Abs((fixe[i] >> 8 & 255) - (image[i] >> 8 & 255));
                    ecart = ecart * 7 / fixe.Length; Console.WriteLine("::notice title=Arret::" + lieu + " m, écart " + ecart.ToString("0.00")); V(ecart < 2, "route : la bonne image à " + lieu + " m");
                }
            var d = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 90; i++) film.Vue(arret + i / 2.0, false, 0, true);
            Console.WriteLine("::notice title=Route::lecture d'une image : " + d.ElapsedMilliseconds / 90.0 + " ms");
        }
        V(Film.Arret(0) == 40 && Film.Arret(41) == 400 && Film.Arret(700) == 760, "endroits où s'arrêter");
        float ou; bool froid;
        V(Decor.Averse(300) == 0 && Decor.Averse(400 + Film.Longueur) == 1 && Decor.Passage(300, out ou, out froid) > 0 && froid && Decor.Passage(29, out ou, out froid) > 0 && !froid, "pluie et lumières suivent le trajet");

        // La pluie raconte l'état du PC
        Func<Niveau, Constat[]> bilanSante = x => new[] { new Constat { Niveau = Niveau.Bon }, new Constat { Niveau = x } };
        float beau = Meteo.Force(0, 0, bilanSante(Niveau.Inconnu)), bruine = Meteo.Force(1, 0, bilanSante(Niveau.Bon)), averse = Meteo.Force(15, 2, bilanSante(Niveau.Grave));
        V(beau == 0 && bruine > 0.5f && bruine < 0.65f && averse > 1.05f && Meteo.Force(0, 0, bilanSante(Niveau.Attention)) > 0, "la pluie dépend de ce qu'il y a à réparer");
        Func<float, int> gouttesApres = force => { var p = new Pluie(1040, 440, 1); for (int i = 0; i < 1200; i++) p.Avancer(0.05f, 0.45f, force); return p.Nombre; };
        int g0 = gouttesApres(beau), g1 = gouttesApres(bruine), g2 = gouttesApres(averse);
        V(g0 == 0 && g1 > 100 && g2 > g1 * 4 / 3, "gouttes : " + g0 + ", " + g1 + ", " + g2);

        // Tous les écrans se dessinent
        var vues = new[] { new[] { 1040, 680 }, new[] { 1920, 1080 }, new[] { 3840, 2160 } };
        foreach (var v in vues)
        {
            if (v[0] > 3000 && System.IO.Path.DirectorySeparatorChar == '/') continue;   // trop grand pour la bibliothèque de dessin de Linux
            float ech = Math.Min(1.8f, Math.Min(v[0] / 1040f, v[1] / 680f));
            using (var d = new Decor(ech, v[0], v[1])) using (var t = new Toile(v[0], v[1]))
            {
                var mo = new Moment { Vitesse = 1 };
                Action<int, bool> images = (n, tout) => { for (int i = 0; i < n; i++) { mo.Route++; d.Avancer(0.03f, 1, 0, mo.Route, 1.1f); d.Dessiner(t, mo, tout); } };
                images(5, true);
                var c = System.Diagnostics.Stopwatch.StartNew(); images(30, false);
                Console.WriteLine("::notice title=Decor::" + v[0] + " x " + v[1] + " : " + (c.ElapsedMilliseconds / 30.0).ToString("0.0") + " ms par image, " + Environment.ProcessorCount + " cœurs");
                V(!d.Scene(0).IsEmpty && d.Scene(1).Height < d.Scene(0).Height && t.Image.GetPixel(v[0] / 2, v[1] - 5).ToArgb() == Decor.Bord.ToArgb(), "décor " + v[0] + " x " + v[1]);
            }
        }
    }

    /// <summary>Un dessin raté ne doit pas laisser un bouton barré d'une croix rouge, et la route ne doit jamais s'arrêter sur l'accueil.</summary>
    static void Ecran()
    {
        string barre = "?", note = ""; int essais = 0; double parcouru = 0;
        var fil = new System.Threading.Thread(() =>
        {
            var tout = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Fenetre.ToujoursAnimer = true;
            using (var f = new Fenetre(true))
            {
                f.Show();
                Action<int> attendre = ms => { var c = System.Diagnostics.Stopwatch.StartNew(); while (c.ElapsedMilliseconds < ms) { System.Windows.Forms.Application.DoEvents(); System.Threading.Thread.Sleep(5); } };
                Func<string, double> lire = nom => Convert.ToDouble(typeof(Fenetre).GetField(nom, tout).GetValue(f));
                attendre(4000);   // l'analyse de la démo se termine
                double avant = lire("route"); attendre(4000); parcouru = lire("route") - avant;
                var b = f.Controls.OfType<Bouton>().First(x => x.Text == "Nightcall"); var dessous = b.Derriere;
                b.Derriere = (g, c) => { if (essais++ == 0) throw new InvalidOperationException("essai"); dessous(g, c); };
                b.Refresh(); attendre(1000);
                barre = (bool)typeof(System.Windows.Forms.Control).GetMethod("GetState", tout).Invoke(b, new object[] { 0x400000 }) ? "barre" : "";
                note = string.Join("", Peinture.Incidents);
            }
        });
        fil.SetApartmentState(System.Threading.ApartmentState.STA); fil.Start(); fil.Join(); Fenetre.ToujoursAnimer = false;
        Console.WriteLine("::notice title=Ecran::" + (int)parcouru + " metres en 4 s, " + essais + " dessins, bouton [" + barre + "], note [" + note + "]");
        V(barre == "" && essais > 1 && note.Contains("essai"), "un bouton mal dessiné se redessine tout seul");
        V(parcouru > 40, "la route défile sans fin sur l'accueil");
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

        V(Historique.Lire().Count == 3 && Historique.Lire()[0].Resultat == "ancien pilote remis" && Historique.Lire()[1].Avant == "10.1.46.3", "historique : " + string.Join(" / ", Historique.Lire().Select(Historique.Phrase)));

        var c = Epreuve.Photographier();
        V(c.Appareils.Count > 0 || c.Cable, "état du PC : " + c.Appareils.Count + " appareils, câble " + c.Cable + ", Wi-Fi " + c.Wifi + ", son " + c.Son);
        V(Epreuve.Tester(c).Count == 0, "rien de perdu quand rien ne change");
        Epreuve.Garder(c); V(Epreuve.EnAttente() == null, "le test attend le redémarrage");
        c.Date = "2020-01-01T00:00:00.0000000Z"; Epreuve.Garder(c); V(Epreuve.EnAttente() != null && Epreuve.EnAttente() == null, "le test se fait une seule fois après le redémarrage");

        var bilanSante = Sante.Examiner();
        foreach (var x in bilanSante) Console.WriteLine("santé : [" + x.Niveau + "] " + x.Titre + " | " + x.Texte);
        V(bilanSante.Any(x => x.Titre.Contains("place") || x.Titre.Contains("plein")) && bilanSante.Any(x => x.Titre.Contains("émoire")) && bilanSante.Any(x => x.Titre.Contains("bleu") || x.Titre.Contains("brutaux")), "bilan de santé réel");

        Console.WriteLine("winget : " + Logiciels.Winget());
        if (Logiciels.Winget() != "")
        {
            int code; Console.WriteLine(Logiciels.Lire(Logiciels.Winget(), "upgrade --source winget --accept-source-agreements --disable-interactivity", 4, out code)); Console.WriteLine("code 0x" + code.ToString("X8"));
            var w = new Analyse(); Logiciels.Chercher(w, Console.WriteLine);
            foreach (var x in w.Mises) Console.WriteLine("logiciel : " + x.Titre + " | " + x.UpdateId + " | " + x.Avant + " | " + x.Version + (x.ACocher ? "" : " | d'office"));
            V(w.Avertissements.Count == 0 && w.Mises.Count > 0, "winget répond : " + string.Join(" ", w.Avertissements));
            var petit = w.Mises.FirstOrDefault(x => x.UpdateId == "Microsoft.VCRedist.2013.x64" || x.UpdateId == "7zip.7zip" || x.UpdateId == "Notepad++.Notepad++");
            if (petit != null)
            {
                bilan.Clear(); Moteur.Installer(new List<MajPilote> { petit }, bilan, (t, p) => { });
                w = new Analyse(); Logiciels.Chercher(w, t => { });
                V(bilan[0].Ok && !w.Mises.Any(x => x.UpdateId == petit.UpdateId), "logiciel mis à jour pour de vrai : " + petit.Titre + " " + petit.Avant + " vers " + petit.Version + " " + bilan[0].Erreur);
            }
        }

        Veille.Activer(); V(Veille.Active(), "vérification mensuelle activée");
        Veille.Couper(); V(!Veille.Active(), "vérification mensuelle coupée");
        Console.WriteLine(ko == 0 ? "TOUT PASSE" : ko + " ECHEC(S)");
        return ko;
    }

    static string Paquet(string nom, string version, string fichier, string id)
    { return "{\"Name\":\"" + nom + "\",\"Files\":[{\"Url\":\"https://downloadmirror.intel.com/1/" + fichier + "\",\"Hash\":\"\",\"Size\":5,\"OperatingSystems\":[\"windows-11-25h2-64\"]}],\"Components\":[{\"Category\":\"Wireless\",\"Version\":\"" + version + "\",\"DetectionValues\":[\"" + id.Substring(4) + "\"]}]}"; }
}
