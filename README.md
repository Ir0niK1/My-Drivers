# My Drivers : mettre à jour les pilotes de ton PC Windows

[English](README.en.md) · [Page de présentation](https://ir0nik1.github.io/My-Drivers/)

**Tous les pilotes de ton PC, à jour en un clic.** Une application Windows en un seul fichier : elle détecte les composants du PC, met à jour leurs pilotes et les logiciels courants, et fait un bilan de santé.

**[Télécharger MyDrivers.exe](https://github.com/Ir0niK1/My-Drivers/releases/latest/download/MyDrivers.exe)** (gratuit, Windows 10 ou 11, 64 bits)

<p align="center"><img src="docs/accueil-fr.jpg" width="860" alt="L'accueil de My Drivers : 5 mises à jour prêtes"></p>

- **Rien ne s'installe sans ton clic**, et un point de restauration est demandé avant.
- **Sources officielles seulement**, signatures contrôlées avant de lancer quoi que ce soit.
- **Retour en arrière** : l'ancien pilote est copié avant chaque mise à jour, s'il reste au moins 8 Go libres.
- **Vérification après** : écran, son, réseau et Bluetooth répondent-ils encore ?
- **Rien n'est envoyé** : pas de compte, pas de publicité, pas de statistiques.

| **Choisir** ce qui est installé | **Santé du PC**, en phrases simples |
|---|---|
| <img src="docs/choisir-fr.jpg" alt="La liste des mises à jour à cocher"> | <img src="docs/sante-fr.jpg" alt="Le bilan de santé"> |
| **Fiche du PC**, prête à copier | **C'est bon**, le jour se lève |
| <img src="docs/fiche-fr.jpg" alt="La fiche du PC"> | <img src="docs/fin-fr.jpg" alt="La fin des mises à jour"> |

Les images viennent du mode démonstration (`--demo`).

## D'où viennent les pilotes

| Source | Pour quoi | Installation |
|---|---|---|
| NVIDIA | Cartes graphiques GeForce | Silencieuse |
| Intel | Tout ce que couvre la liste de l'assistant Intel (Wi-Fi, Bluetooth, graphique...) | Silencieuse |
| AMD | Cartes graphiques Radeon | L'installateur AMD s'ouvre : il faut y cliquer |
| ASUS | Son, réseau et Bluetooth des cartes mères ASUS | Silencieuse |
| AMD | Chipset des PC Ryzen, toutes cartes mères | L'installateur AMD s'ouvre : il faut y cliquer |
| Catalogue Microsoft | Chipset Intel, toutes cartes mères, et pilotes déposés par les autres fabricants (Realtek, MediaTek...) | Silencieuse |
| Windows Update | Le reste | Silencieuse |
| winget (outil officiel de Windows) | Logiciels : navigateurs, Steam, VLC... | Silencieuse |

Un pilote du fabricant passe avant celui de Windows Update. Les sites de MSI et de Gigabyte refusent les applications : My Drivers compare alors avec la version déposée chez Microsoft pour ce modèle, sinon il explique quoi chercher puis ouvre leur page.

Un pilote sorti depuis moins de 7 jours attend, le temps que ses bugs graves soient connus : il reste à cocher dans « Choisir ». Un périphérique en panne n'attend pas.

Seuls les logiciels de tous les jours sont mis à jour d'office (liste en haut de `Logiciels.cs`). Les autres sont à cocher. Une version qui ne peut pas s'installer (refusée par Windows ou par winget) n'est plus cochée d'office : elle attend la version suivante.

Un nouveau pilote graphique dit ce qu'il apporte quand NVIDIA ou AMD publie ses notes (`Nouveautes.cs`). Les autres fabricants n'en publient pas sous une forme lisible par une application.

Chaque composant reçoit une réponse : à jour, fourni par Windows, ou à voir sur la page officielle du fabricant. Un appareil inconnu est nommé grâce à ses numéros (`Inconnu.cs`).

Les téléchargements se font à plusieurs, à l'avance (`Reserve.cs`). Les installations restent une par une, pour que deux pilotes ne se gênent pas.

## Bilan de santé

« Santé du PC » lit l'état des disques, la place libre, les écrans bleus des 30 derniers jours, les températures que Windows connaît, la mémoire et la batterie. Rien n'est réparé ni envoyé. La température du processeur n'est pas lue : Windows ne la donne pas.

Il repère aussi (`Reglages.cs`, `Menage.cs`, `Plantage.cs`) :

- un écran réglé sous sa vitesse, une mémoire sous la vitesse annoncée par sa référence ;
- un BIOS ancien, avec le lien officiel. My Drivers n'installe jamais un BIOS ;
- le pilote en cause après un écran bleu, avec un retour à la version d'avant si l'écran bleu a suivi la mise à jour ;
- les anciens pilotes à nettoyer. La version utilisée et celle d'avant sont gardées, et rien n'est supprimé de force.

« Fiche de mon PC » donne tous les composants à copier, sans numéro de série ni nom.

## Pendant et après l'installation

- Rien ne s'installe sur batterie, ni pendant un jeu (sauf si on insiste).
- Ensuite, l'application vérifie que le son, l'écran, le réseau et le Bluetooth répondent encore, et propose l'ancien pilote sinon. Si un redémarrage est demandé, le test se fait à l'ouverture suivante.
- Un petit test de la carte graphique (`Course.cs`) tourne avant et après son nouveau pilote. Sous 5 % d'écart, il ne conclut rien. S'il est plus lent, l'ancien pilote est proposé.
- « Options », puis « Installation propre » : remet les réglages NVIDIA à zéro, ou ouvre l'outil officiel d'AMD.
- « Options », puis « Historique » : ce qui a été installé, quand, et l'ancienne version.

## Demander de l'aide

« Aide » prépare un résumé à copier ou à enregistrer. Rien n'est envoyé. Le nom d'utilisateur, le nom du PC et ceux des appareils Bluetooth sont masqués, et les logiciels du PC n'y figurent pas, sauf ceux que My Drivers vient de mettre à jour.

## Sécurité

- Téléchargements en HTTPS, seulement depuis les domaines officiels.
- Les installateurs doivent porter la signature numérique du bon fabricant, sinon ils ne sont pas lancés.
- L'empreinte du fichier est contrôlée quand la source en publie une.
- Un point de restauration est demandé avant l'installation.
- Les BIOS et firmwares ne sont jamais installés par « Tout mettre à jour ».

## Revenir en arrière

Avant chaque mise à jour, le pilote en place est copié dans `C:\ProgramData\MyDrivers` (une seule copie par périphérique, s'il reste au moins 8 Go libres). « Options », puis « Revenir en arrière », le remet sans Internet. La version retirée n'est ensuite plus installée d'office. Les logiciels ajoutés par un fabricant, comme NVIDIA App, ne sont pas retirés.

## Vérification mensuelle et nouvelles versions

« Options », puis « Chercher tout seul chaque mois » : une tâche Windows lance une analyse par mois et affiche une notification s'il y a du nouveau. Elle n'installe rien.

L'application compare aussi sa version à `version.txt` de la branche main. Le bouton « Mettre à jour » d'« Options » télécharge alors la nouvelle version, contrôle son empreinte (`empreinte.txt`) et son numéro, remplace l'ancienne et rouvre l'application. En cas de problème, l'ancienne reste en place.

À chaque sortie, changer ensemble `version.txt`, les deux numéros en haut de `Fenetre.cs` et `app.manifest`, puis lancer `build.sh`, qui refait `MyDrivers.exe` et `empreinte.txt`.

## Utilisation

- `MyDrivers.exe` : l'application (droits administrateur nécessaires).
- F11, ou un double-clic en haut de la fenêtre : plein écran.
- `MyDrivers.exe --demo` : données fictives, rien n'est installé.
- `MyDrivers.exe --rapport fichier.txt` : analyse seule, sans fenêtre.

- `MyDrivers.exe --captures dossier` : enregistre une image de chaque écran, avec les données fictives.

## Langues

L'application suit la langue de Windows : français, ou anglais pour toutes les autres. « Options » permet de changer. Dans le code, les deux textes sont côte à côte : `L.T("français", "anglais")`. `--langue en` ou `--langue fr` force une langue pour un seul lancement.

## Désinstaller

Éteindre « Chercher tout seul chaque mois » dans « Options », puis supprimer `MyDrivers.exe` et `C:\ProgramData\MyDrivers` (ce dossier contient aussi les anciens pilotes gardés). Les réglages sont dans la clé de registre `HKCU\Software\My Drivers`.

## Page de présentation

`docs/index.html`, publiée par GitHub Pages depuis `main`, dossier `/docs`.

## Musique

Pendant la mise à jour, l'application joue en boucle le premier fichier audio du dossier Musique de Windows dont le nom contient « Nightcall » (.m4a, .mp3, .wav, .wma, .flac, .aac). Le bouton « Musique » permet d'en choisir un autre ou de couper le son. Aucun morceau n'est fourni. Sans fichier, l'application reste silencieuse.

## Fabriquer

Sous Windows, double-clic sur `compiler.bat` (aucun outil à installer). Sous Linux, `sh build.sh`.

`Tests.exe` lance les tests. `Tests.exe --reseau` vérifie en plus que les serveurs des fabricants répondent toujours au bon format, sans rien télécharger ni installer. `Tests.exe --installation` pose de vrais pilotes sur un faux périphérique : à ne lancer que sur une machine jetable, comme celles de GitHub.

Polices embarquées, licences dans `polices/` : Barlow (SIL Open Font License) et Yellowtail (Apache 2.0).

Noms des composants inconnus : listes publiques `pci.ids` et `usb.ids`, sources et licences dans `noms/`.

## Licence

Copyright (C) 2026 Ir0niK1. My Drivers est un logiciel libre sous licence GNU GPL, version 3 ou ultérieure (voir `LICENSE`), fourni sans aucune garantie. Les polices et les listes de noms gardent leur propre licence.

## Le décor

La route sous la pluie est une scène 3D faite pour My Drivers, sans aucune image de film. `scene/trajet.py` la calcule avec Blender (720 mètres en boucle : centre-ville, tunnel, pont, quartier calme), `scene/etalonner.py` règle les couleurs et `scene/assembler.py` en fait `route.mp4`, une vidéo H.264 lue par Windows, plus quelques images fixes de nuit et du matin.

Le temps raconte l'état du PC : plus il y a de pilotes à changer, de périphériques en panne ou de points de santé à regarder, plus il pleut. La pluie se calme pendant l'installation, et le jour se lève quand tout va bien (`Meteo`, dans `Decor.cs`).
