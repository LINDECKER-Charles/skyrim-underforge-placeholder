![Underforge Totem Placeholders](docs/images/banner.jpg)

# Underforge Totem Placeholders

**English** | [Français](README.fr.md)

[![CI](https://github.com/LINDECKER-Charles/skyrim-underforge-placeholder/actions/workflows/ci.yml/badge.svg)](https://github.com/LINDECKER-Charles/skyrim-underforge-placeholder/actions/workflows/ci.yml)
[![CodeQL](https://github.com/LINDECKER-Charles/skyrim-underforge-placeholder/actions/workflows/codeql.yml/badge.svg)](https://github.com/LINDECKER-Charles/skyrim-underforge-placeholder/actions/workflows/codeql.yml)
[![License: GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue.svg)](LICENSE)

A small mod for Skyrim Special Edition. In the Underforge, under the Skyforge of Whiterun, three stone stands are empty
for most of the game. Each one now shows the totem that belongs there, as a see-through glass cast.

- **See what is missing.** Three glass casts stand where the totems will go. Each one leaves when its totem arrives.
- **Know who to ask.** Examine an empty stand: it names the totem and gives a small hint, without telling the story.
- **Never in the way.** The glass has no collision, and the stand is left to the game as soon as you can place a totem.

No SKSE needed, no new quest in your journal. The plugin is light (ESL) and edits no record of the game.

![The three stands, each with its glass cast](docs/images/totems-missing.jpg)

| Examining a stand | The first totem is back |
|---|---|
| ![The message of a stand: totem, quest, hint and progress](docs/images/hint.jpg) | ![One totem in place, the two others in glass](docs/images/totems-progress.jpg) |

| The room | When a totem can be placed |
|---|---|
| ![The Underforge and its three stands](docs/images/underforge.jpg) | ![The same stand twice: the hint of the mod, then the receptacle of the game](docs/images/receptacle.jpg) |

*Renders made in Blender from the files of the game, not in-game screenshots
([credits](docs/images/CREDITS.md)).*

## What a stand tells

The totems come one by one, always in the same order: Totem of the Hunt, Totem of Brotherhood, Totem of Fear.

| When | What the hint says |
|---|---|
| The story of the Companions is not over | To finish it first. Nothing more, so nothing is spoiled. |
| The story is over | Who to ask for work, which totem comes first, how many are back |
| You are after this very totem | What to do once you have it |
| You do not carry the beast blood, or no longer do | Who usually takes part in the hunt |
| You have shown the totem to Aela | Nothing: the stand is the one of the game, and you place the totem |

## Installation

Download the archive from the [releases](https://github.com/LINDECKER-Charles/skyrim-underforge-placeholder/releases/latest) and install it with your mod manager. Its only
requirement is Skyrim Special Edition, 1.5.97 or later.
[SkyUI](https://www.nexusmods.com/skyrimspecialedition/mods/12604) adds the settings page, and is optional.
The place of the mod in the load order does not matter.

MO2 and Vortex open a small installer with the banner of the mod and a single *Thanks* option, ticked and locked: there is
nothing to choose, just confirm.

You can add it to a save in progress: the stands show at once which totems are already back.

## Settings

With [SkyUI](https://www.nexusmods.com/skyrimspecialedition/mods/12604), open *Mod Configuration*, *Underforge Totems*.
Without it, type the command in the console. The choice is kept in your save.

| Setting | Default | Console |
|---|---|---|
| **Show the hints.** Off, a stand only tells that it is empty. | On | `set UFTP_ShowHints to 0` (or `1`) |

![The settings page: hints on](docs/images/menu.jpg)

## Compatibility

- **Overhauls of the Underforge:** the plugin does not touch the cell, so their light, music and furniture stay. If one
  moves the totems, the glass follows.
- **Mods that open the Underforge or the totems to everyone:** the glass follows the totems themselves, whatever the quest
  asks for.
- **Mesh and texture replacers:** a totem brought back is the one of the game, so it uses your replacer. The glass cast
  keeps the shape of the base game.
- **Unofficial Skyrim Special Edition Patch:** works with it and without it.

## Uninstalling

Leave the Underforge, save, then remove the mod. There is nothing to undo: the totems and their receptacles are those of
the game, and the mod never changes them.

## Building it yourself

The plugin and the meshes are made by a C# tool from your own copy of the game: see
[CONTRIBUTING](.github/CONTRIBUTING.md). The repository holds no game file.

The same idea for the Thieves Guild:
[Thieves Guild Trophy Placeholders](https://github.com/LINDECKER-Charles/skyrim-thief-guilde-placeholder).

## License

[GPL-3.0-or-later](LICENSE) for the plugin, the scripts and the tool. The glass meshes of the release derive from those
of Skyrim, which belong to Bethesda Softworks.
