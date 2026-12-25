# My Drivers

Application Windows en un seul fichier : elle détecte les composants du PC et met à jour leurs pilotes en un clic.

**[Télécharger MyDrivers.exe](https://github.com/Ir0niK1/My-Drivers/raw/main/MyDrivers.exe)**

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

Un pilote du fabricant passe avant celui de Windows Update. Les sites de MSI et de Gigabyte refusent les applications : My Drivers ouvre alors leur outil officiel ou leur page, surtout pour le son.

## Sécurité

- Téléchargements en HTTPS, seulement depuis les domaines officiels.
- Les installateurs doivent porter la signature numérique du bon fabricant, sinon ils ne sont pas lancés.
- L'empreinte du fichier est contrôlée quand la source en publie une.
- Un point de restauration est demandé avant l'installation.
- Les BIOS et firmwares ne sont jamais installés par « Tout mettre à jour ».

## Revenir en arrière

Avant chaque mise à jour, le pilote en place est copié dans `C:\ProgramData\MyDrivers` (une seule copie par périphérique, s'il reste au moins 8 Go libres). « Options », puis « Revenir en arrière », le remet sans Internet. La version retirée n'est ensuite plus installée d'office. Les logiciels ajoutés par un fabricant, comme NVIDIA App, ne sont pas retirés.

## Vérification mensuelle et nouvelles versions

« Options », puis « Chercher de nouveaux pilotes chaque mois » : une tâche Windows lance une analyse par mois et affiche une notification s'il y a du nouveau. Elle n'installe rien.

L'application compare aussi sa version à `version.txt` de la branche main. Cela ne marche que si le dépôt est public. À chaque sortie, changer ensemble `version.txt`, les deux numéros en haut de `Fenetre.cs` et `app.manifest`.

## Utilisation

- `MyDrivers.exe` : l'application (droits administrateur nécessaires).
- `MyDrivers.exe --demo` : données fictives, rien n'est installé.
- `MyDrivers.exe --rapport fichier.txt` : analyse seule, sans fenêtre.

- `MyDrivers.exe --captures dossier` : enregistre une image de chaque écran, avec les données fictives.

## Musique

Pendant la mise à jour, l'application joue en boucle le premier fichier audio du dossier Musique de Windows dont le nom contient « Nightcall » (.m4a, .mp3, .wav, .wma, .flac, .aac). Le bouton « Musique » permet d'en choisir un autre ou de couper le son. Aucun morceau n'est fourni. Sans fichier, l'application reste silencieuse.

## Fabriquer

Sous Windows, double-clic sur `compiler.bat` (aucun outil à installer). Sous Linux, `sh build.sh`.

`Tests.exe` lance les tests. `Tests.exe --reseau` vérifie en plus que les serveurs des fabricants répondent toujours au bon format, sans rien télécharger ni installer. `Tests.exe --installation` pose de vrais pilotes sur un faux périphérique : à ne lancer que sur une machine jetable, comme celles de GitHub.

Polices embarquées, licences dans `polices/` : Barlow (SIL Open Font License) et Yellowtail (Apache 2.0).
