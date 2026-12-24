# Image credits

The images of this folder are **renders, not in-game screenshots**. [`tools/visuals/`](../../tools/visuals/README.md)
reads an installed copy of **The Elder Scrolls V: Skyrim Special Edition** on the maintainer's machine, assembles the
Underforge in Blender at the positions of `Skyrim.esm`, adds the glass casts of the built mod, and lays the titles over
the view. Each image says so in a corner.

The meshes and the textures of the game belong to Bethesda Game Studios. No file of the game is in this repository, not
even in converted form: the tools copy what they need into the git-ignored `work/` folder, and only the rendered images
are versioned. The archive of the mod contains none of these images.

| File | Size | Content |
|---|---|---|
| `banner.jpg` | 1280x400 | the Totem of Fear in glass, title of the mod |
| `nexus-cover.jpg` | 1920x1080 | the Totem of Fear in glass, title of the mod |
| `nexus-header.jpg` | 1300x372 | the Totem of Fear in glass, without a title: Nexus writes the name of the mod over it |
| `totems-missing.jpg` | 1920x1080 | the three glass casts |
| `hint.jpg` | 1920x1080 | the message of the Totem of Brotherhood, with the text of the plugin |
| `totems-progress.jpg` | 1920x1080 | the first totem brought back, the two others in glass |
| `totems-found.jpg` | 1920x1080 | the three totems brought back |
| `underforge.jpg` | 1920x1080 | the whole room and its three stands |
| `receptacle.jpg` | 1920x1080 | what the crosshair meets before and after the totem can be placed, with the names of the plugin and of the game |
| `menu.jpg` | 1920x1080 | the settings page, with the text of its script and the default setting |

**What differs from the game.** The renderer is Blender's Cycles, not the engine of the game: light bounces, materials
are approximated, and a few fill lights are added. The mist on the floor is left out, the beams of light are thinner in
the view of the room and left out of the close views. The message box of `hint.jpg`, the crosshair of `receptacle.jpg` and
the settings page of `menu.jpg` are drawn, not captured.

The mark in a corner, three strokes of a claw, is drawn by `compose.py`: one for each totem, plain once it is back.
