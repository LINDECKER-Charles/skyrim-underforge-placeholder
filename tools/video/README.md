# Film

A 33-second film that presents the mod: 1920 x 1080, 30 pictures a second, H.264. The room, the totems, the letters, the
sounds and the music come from the installed game; the glass comes from the built mod. Nothing of the game enters the
repository: everything is written to the git-ignored `work/video/`.

```
tools\video\render.ps1 -Check     # goes through every picture and computes none
tools\video\render.ps1 -Draft     # film-draft.mp4: the same film, small and rough, to judge its rhythm
tools\video\render.ps1            # film.mp4, after the same check
```

A stopped run goes on where it was: start the same command again. It waits while the game runs and for ten minutes after,
and while two other Blender are at work. To compute one shot again, delete its pictures in `work/video/frames/`;
`python tools/video/film.py` tells their numbers.

## The film

| Seconds | Picture | Title |
|---|---|---|
| 0 - 4.9 | The Underforge under its beams of light, its three stands empty | the name of the mod |
| 4.9 - 11.2 | The three stands, one after the other: a glass cast appears on each | See what is missing |
| 11.2 - 19.1 | The Totem of the Hunt is examined, the mod answers | Know who to ask |
| 19.1 - 22.1 | The totem itself takes the place of its glass | Each totem takes its place |
| 22.1 - 25.4 | The two others follow | |
| 25.4 - 28.7 | The room and its three totems | The full set |
| 28.7 - 33.5 | End card | the name, what it needs, how it was made |

The hint is the one that the mod gives while the story of the Companions is not over, so the film spoils nothing of it.

## How it is made

| File | What it does |
|---|---|
| `film.py` | The film as data: shots, cameras, when each totem appears, when each title comes. Change the film here |
| `scene.py` | Blender: builds the room of `../visuals/underforge.py`, moves it, computes the pictures |
| `extract.cs` | Copies the letters, the message box, the music and the sounds from the archives of the game |
| `swf.py`, `interface.py` | Read the interface files of the game, and turn them into fonts and drawings |
| `sound.py` | Mixes `music.wav` and `effects.wav`, together at -14 LUFS |
| `plate.py` | The picture track: held pictures, vignette, end card |
| `page.html`, `assemble.py` | The titles, as a HyperFrames page, and all that it needs |
| `render.ps1` | Runs everything in order |

The music is one passage of the track that the Underforge plays, in one piece. The cuts fall on its hits, which `HITS` in
`film.py` lists as measured in the file: moving a cut means moving it to another hit.

The check fails if the camera comes near a wall or sees its back, if a totem leaves its part of the picture, is hidden, does
not rest on its stand or is still appearing at a cut, and if the crosshair misses the glass that the player examines.
`python tools/video/assemble.py --dark`, then `avt hyperframes check work/video/film`, check the page without any picture.

To put another music, replace `work/video/film/assets/music.wav` by a file of the same length, then run
`avt hyperframes render work/video/film -o work/video/film.mp4 --quality delivery --video-frame-format png`.

## Needs

The build of the mod, .NET 10, Python 3.13 with Pillow, NumPy and fontTools, Blender 5.1 with an OptiX graphics card,
[PyNifly](https://github.com/BadDogSkyrim/PyNifly), FFmpeg and HyperFrames. The script finds the last four where the
local toolkits put them; `BLENDER` and `PYNIFLY` name other places. The first run reads the game: give its folder with
`-Game`.

This is a render, and the film says so: it shows the shapes and the pictures of the game under the lamps of its room, not
what the game itself draws. The dissolve from glass to totem belongs to the film: in the game, one replaces the other at once.
