![Underforge Totem Placeholders](docs/images/banner.jpg)

# Underforge Totem Placeholders

[English](README.md) | **Français**

[![CI](https://github.com/LINDECKER-Charles/skyrim-underforge-placeholder/actions/workflows/ci.yml/badge.svg)](https://github.com/LINDECKER-Charles/skyrim-underforge-placeholder/actions/workflows/ci.yml)
[![CodeQL](https://github.com/LINDECKER-Charles/skyrim-underforge-placeholder/actions/workflows/codeql.yml/badge.svg)](https://github.com/LINDECKER-Charles/skyrim-underforge-placeholder/actions/workflows/codeql.yml)
[![Licence : GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue.svg)](LICENSE)

Un petit mod pour Skyrim Special Edition. Dans l'Underforge, la salle cachée sous la Forge céleste de Blancherive, trois
socles de pierre restent vides une bonne partie du jeu. Chacun montre maintenant le totem qui lui revient, sous la forme
d'un moulage en verre transparent.

- **Voir ce qui manque.** Trois moulages en verre attendent à la place des totems. Chacun disparaît quand son totem
  arrive.
- **Savoir à qui parler.** Examinez un socle vide : il nomme le totem et donne un petit indice, sans raconter l'histoire.
- **Jamais dans vos jambes.** Le verre n'a pas de collision, et le socle est rendu au jeu dès que vous pouvez poser un
  totem.

SKSE n'est pas nécessaire, pas de nouvelle quête dans le journal. Le plugin est léger (ESL) et ne modifie aucun record du
jeu. Les textes du mod sont en anglais.

![Les trois socles, chacun avec son moulage en verre](docs/images/totems-missing.jpg)

| Examiner un socle | Le premier totem est revenu |
|---|---|
| ![Le message d'un socle : totem, quête, indice et progression](docs/images/hint.jpg) | ![Un totem en place, les deux autres en verre](docs/images/totems-progress.jpg) |

| La salle | Quand un totem peut être posé |
|---|---|
| ![L'Underforge et ses trois socles](docs/images/underforge.jpg) | ![Le même socle deux fois : l'indice du mod, puis l'emplacement du jeu](docs/images/receptacle.jpg) |

*Rendus faits dans Blender à partir des fichiers du jeu, pas des captures en jeu
([crédits](docs/images/CREDITS.md)).*

## Ce que dit un socle

Les totems viennent un par un, toujours dans le même ordre : Totem of the Hunt, Totem of Brotherhood, Totem of Fear. Les
noms sont ceux de la version anglaise du jeu.

| Quand | Ce que dit l'indice |
|---|---|
| L'histoire des Compagnons n'est pas finie | De la finir d'abord. Rien de plus, donc rien n'est dévoilé. |
| L'histoire est finie | À qui demander du travail, quel totem vient d'abord, combien sont revenus |
| Vous cherchez justement ce totem | Quoi faire une fois que vous l'avez |
| Vous n'avez pas le sang de la bête, ou plus | Qui prend part à la chasse d'habitude |
| Vous avez montré le totem à Aela | Rien : le socle est celui du jeu, et vous posez le totem |

## Installation

Téléchargez l'archive depuis les [releases](https://github.com/LINDECKER-Charles/skyrim-underforge-placeholder/releases/latest) et installez-la avec votre gestionnaire de mods. Il ne
faut que Skyrim Special Edition, 1.5.97 ou plus récent. La place dans l'ordre de chargement n'a pas d'importance.
[SkyUI](https://www.nexusmods.com/skyrimspecialedition/mods/12604) ajoute la page de réglages, et reste facultatif.

MO2 et Vortex ouvrent un petit installeur avec la bannière du mod et une seule option *Thanks*, cochée et verrouillée :
rien à choisir, il suffit de valider.

Le mod s'ajoute à une partie en cours : les socles montrent tout de suite quels totems sont déjà revenus.

## Réglages

Avec [SkyUI](https://www.nexusmods.com/skyrimspecialedition/mods/12604), ouvrez la configuration des mods, puis
*Underforge Totems*. Sans lui, tapez la commande dans la console. Le choix est gardé dans la sauvegarde.

| Réglage | Par défaut | Console |
|---|---|---|
| **Show the hints** (montrer les indices). Désactivé, un socle dit seulement qu'il est vide. | Activé | `set UFTP_ShowHints to 0` (ou `1`) |

![La page de réglages : indices activés](docs/images/menu.jpg)

## Compatibilité

- **Refontes de l'Underforge :** le plugin ne touche pas à la cellule, donc leur lumière, leur musique et leurs meubles
  restent. Si l'une d'elles déplace les totems, le verre suit.
- **Mods qui ouvrent l'Underforge ou les totems à tous :** le verre suit les totems eux-mêmes, quoi que demande la quête.
- **Remplacements de meshes et de textures :** un totem rapporté est celui du jeu, il utilise donc votre version. Le
  moulage en verre garde la forme du jeu de base.
- **Unofficial Skyrim Special Edition Patch :** fonctionne avec ou sans.

## Désinstallation

Sortez de l'Underforge, sauvegardez, puis retirez le mod. Il n'y a rien à défaire : les totems et leurs emplacements sont
ceux du jeu, et le mod n'y change jamais rien.

## Le construire soi-même

Le plugin et les meshes sont faits par un outil C# à partir de votre propre copie du jeu : voir
[CONTRIBUTING](.github/CONTRIBUTING.md) (en anglais). Le dépôt ne contient aucun fichier du jeu.

La même idée pour la Guilde des voleurs :
[Thieves Guild Trophy Placeholders](https://github.com/LINDECKER-Charles/skyrim-thief-guilde-placeholder).

## Licence

[GPL-3.0-or-later](LICENSE) pour le plugin, les scripts et l'outil. Les moulages en verre de la release dérivent des
meshes de Skyrim, qui appartiennent à Bethesda Softworks.
