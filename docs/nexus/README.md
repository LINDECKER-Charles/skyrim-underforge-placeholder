# Page Nexus Mods

Ce que contient chaque champ du formulaire « Add a mod » de Skyrim Special Edition. La page reste en **brouillon** : la
publier est une décision du mainteneur. Son numéro : `204948`.

| Champ | Valeur |
|---|---|
| Mod name | `Underforge Totem Placeholders` |
| Category | *Guilds/Factions* |
| Language | English |
| Version | `1.1.0` |
| Adult content | non |
| Brief overview | `summary.txt` (350 caractères au plus) |
| Description | `description.bbcode`, collée dans l'éditeur en mode BBCode |
| Requirements | SkyUI (12604), avec la note « Optional: only for the settings page. » |
| Tags | *Gameplay*, *Quality of Life* |
| Header | `../images/nexus-header.jpg` |
| Images | `screenshots.md` |

## Fichier

`UnderforgeTotemPlaceholders-<version>.zip`, pris sur la release GitHub `v<version>` et contrôlé avec
`SHA256SUMS.txt`. Catégorie *Main*, description `file-description.txt`, téléchargement par gestionnaire de mods activé.

## Permissions

- Fichiers de Bethesda : les moulages en verre dérivent des meshes du jeu. Aucun fichier d'un autre auteur.
- Le code, le plugin et les scripts sont sous GPL-3.0-or-later : modification, traduction et partage permis aux conditions
  de la licence, avec crédit.
- Pas de vente.

## Dons

| Réglage | Où | Valeur |
|---|---|---|
| *Display donation button on mod page* | onglet *General* du mod | coché |
| *Display donation message* | onglet *General* du mod | coché |
| Lien Ko-fi | dernière ligne de `description.bbcode` | `ko-fi.com/charleslindecker` |
| *Accept Direct Donations* et adresse PayPal | [réglages du compte](https://www.nexusmods.com/settings/donations) | à renseigner par le mainteneur ; sans adresse, pas de bouton |
| Donation Points | [Mod rewards](https://www.nexusmods.com/modrewards#/mods/1), *Opt-in* | après publication : un brouillon n'y figure pas |

Les [règles de Nexus](https://help.nexusmods.com/article/77-donation-options-guidelines) interdisent de solliciter des dons,
de promettre une contrepartie et de lier la suite du développement aux dons : une seule mention, en fin de description.

## Avant de publier

1. Les images de la description s'affichent dans l'aperçu : elles viennent de `docs/images/` sur `main`.
2. Le fichier est celui de la release, et son SHA-256 est le bon.
3. Le lien « GitHub » mène à la bonne version.
4. Les commentaires et l'onglet *Bugs* sont ouverts.
