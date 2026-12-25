# Signer l'application gratuitement

Conditions relues le 25 décembre 2026 sur https://signpath.org/terms.

La SignPath Foundation signe gratuitement des projets open source. Windows affiche alors « SignPath Foundation » comme éditeur. L'alerte SmartScreen peut rester au début : elle disparaît quand assez de monde a téléchargé l'application.

| Condition | État |
|---|---|
| Dépôt public | À faire, après le test sur un vrai PC |
| Licence approuvée par l'OSI, sans version payante | Fait : GPL, version 3 ou ultérieure |
| Application déjà publiée, avec une page qui la décrit | Page prête dans `docs/`, pas en ligne |
| Projet entretenu et déjà un peu connu | Le point incertain : un projet tout neuf peut être refusé |
| Fabrication automatique et vérifiable | GitHub Actions fabrique déjà l'exe |
| Double authentification sur GitHub et SignPath | À vérifier par le propriétaire |
| Page « Code signing policy », avec les rôles et la phrase demandée | À écrire au moment de la demande |
| Avertir avant de modifier le PC, expliquer la désinstallation | Fait (accueil, README) |

Autres pistes : Azure Artifact Signing coûte environ 10 $ par mois et n'accepte les particuliers qu'aux États-Unis et au Canada. Un certificat classique coûte 150 à 300 $ par an. Un certificat fait soi-même est gratuit, mais Windows bloque quand même.
