# My Drivers

Application Windows en un seul fichier : elle détecte les composants du PC et met à jour leurs pilotes en un clic.

**[Télécharger MyDrivers.exe](https://github.com/Ir0niK1/My-Drivers/raw/main/MyDrivers.exe)**

## D'où viennent les pilotes

| Source | Pour quoi | Installation |
|---|---|---|
| NVIDIA | Cartes graphiques GeForce | Silencieuse |
| Intel | Tout ce que couvre la liste de l'assistant Intel (Wi-Fi, Bluetooth, graphique...) | Silencieuse |
| AMD | Cartes graphiques Radeon | L'installateur AMD s'ouvre : il faut y cliquer |
| Catalogue Microsoft | Pilotes déposés par les autres fabricants (Realtek, MediaTek...) | Silencieuse |
| Windows Update | Le reste | Silencieuse |

Un pilote du fabricant passe avant celui de Windows Update. Les fabricants de cartes mères (MSI, ASUS, Gigabyte...) n'ont pas de source automatique : l'application ouvre leur outil ou leur site.

## Sécurité

- Téléchargements en HTTPS, seulement depuis les domaines officiels.
- Les installateurs doivent porter la signature numérique du bon fabricant, sinon ils ne sont pas lancés.
- L'empreinte du fichier est contrôlée quand la source en publie une.
- Un point de restauration est demandé avant l'installation.
- Les BIOS et firmwares ne sont jamais installés par « Tout mettre à jour ».

## Utilisation

- `MyDrivers.exe` : l'application (droits administrateur nécessaires).
- `MyDrivers.exe --demo` : données fictives, rien n'est installé.
- `MyDrivers.exe --rapport fichier.txt` : analyse seule, sans fenêtre.

## Fabriquer

Sous Windows, double-clic sur `compiler.bat` (aucun outil à installer). Sous Linux, `sh build.sh`.

`Tests.exe` lance les tests. `Tests.exe --reseau` vérifie en plus que les serveurs des fabricants répondent toujours au bon format, sans rien télécharger ni installer.
