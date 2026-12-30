"""Prepares the HyperFrames project of the film in work/video/film: letters, drawings, sound, picture track and page.

    python tools/video/assemble.py [--frames DIR] [--gaps] [--dark]

--gaps accepts missing pictures; --dark takes none at all, to check the page before the pictures are computed.
"""
import argparse
import html
import json
import math
import re
import shutil
import subprocess
from pathlib import Path

from PIL import ImageFont

import film
import interface
import plate
import sound
import toolkit

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
WORK = ROOT / "work" / "video"

# The message, in pixels of the film: letters, lines, space between two paragraphs and between two letters, then its margins.
LETTER, LINE, PARAGRAPH, SPACING = 39.6, 47, 30, 1.4
SIDE, TOP, BOTTOM = 54, 50, 108  # the button is under the bottom margin


def stroke(i):
    """Outline of a stroke of the claw, 0 to 2: a curved blade, pointed at both ends, for a claw one high around (0, 0)."""
    edge, back = [], []
    for step in range(33):
        t = step / 32
        x = (i - 1) * 0.25 + 0.16 - 0.32 * t + 0.1 * math.sin(math.pi * t)
        y = (abs(i - 1) - 0.5) * 0.12 + (t - 0.5) * 0.92
        half = 0.062 * math.sin(math.pi * t) ** 0.8
        edge.append((x - half, y))
        back.append((x + half, y))
    return edge + back[::-1]


def sigil():
    """The mark of the mod, three strokes of a claw, drawn as the page draws all its marks: line by line."""
    high = 140
    paths = "".join(
        f'<path class="drawn" pathLength="1" stroke-dasharray="1" d="M{" L".join(f"{71 + x * high:.1f} {75 + y * high:.1f}" for x, y in stroke(i))} Z" />'
        for i in range(3))
    return f'<svg class="sigil" viewBox="0 0 142 150" fill="#e2d6b8" stroke="#e2d6b8" stroke-width="3.4" stroke-linejoin="round">{paths}</svg>'


def on_frame(second):
    return round(round(second * film.FPS) / film.FPS, 4)


def times():
    """The clips of the page: when they come and when they are gone, on whole pictures."""
    clips = {name: (start, end) for name, start, end in film.TITLES}
    clips |= {"aim": (film.PROMPT[0] - 0.2, film.PROMPT[1] + 0.25), "prompt": (film.PROMPT[0], film.PROMPT[1] + 0.25), "box": film.BOX_TIMES}
    return {name: {"start": on_frame(start), "end": on_frame(end)} for name, (start, end) in clips.items()}


def told():
    """The message that the mod shows before the player knows the story, read from the built plugin by tools/visuals/export.cs."""
    data = json.loads((ROOT / "work" / "visuals" / "underforge.json").read_text(encoding="utf-8"))
    totem = next(t for t in data["totems"] if t["name"] == "Hunt")
    return totem["earlyHint"].replace("\r", "").split("\n\n"), totem["prompt"]


def fits(paragraphs, face):
    """Stops when the message is too tall for its box. The letters are those of the game."""
    font, wide, lines = ImageFont.truetype(str(face), 396), film.BOX[0] * interface.SCALE - 2 * SIDE, 0
    for paragraph in paragraphs:
        across = 0.0
        lines += 1
        for word in paragraph.split():
            length = font.getlength(word) * LETTER / 396 + SPACING * len(word)
            if across and across + length > wide:
                across, lines = 0.0, lines + 1
            across += length + font.getlength(" ") * LETTER / 396 + SPACING
    tall = lines * LINE + (len(paragraphs) - 1) * PARAGRAPH
    room = film.BOX[1] * interface.SCALE - TOP - BOTTOM
    print(f"message : {lines} lignes, {tall} px pour {room:.0f}")
    if tall > room:
        raise SystemExit("le message dépasse de son cadre : agrandir BOX dans film.py")


def page():
    clips = times()
    width, height = (v * interface.SCALE for v in film.BOX)
    paragraphs, (verb, thing) = told()
    fits(paragraphs, WORK / "film" / "assets" / "fonts" / "medium.ttf")
    values = {"length": film.LENGTH, "sigil": sigil(), "told": "".join(f"<p>{html.escape(p)}</p>" for p in paragraphs),
              "verb": html.escape(verb), "thing": html.escape(thing), "times": json.dumps({**clips, "press": on_frame(film.PROMPT[1])}),
              "box.width": width, "box.height": height, "box.left": film.BOX_MIDDLE[0] - width / 2, "box.top": film.BOX_MIDDLE[1] - height / 2,
              "letter": LETTER, "line": LINE, "paragraph": PARAGRAPH, "spacing": SPACING, "side": SIDE, "top": TOP, "bottom": BOTTOM}
    for name, clip in clips.items():
        values |= {f"{name}.start": clip["start"], f"{name}.length": round(clip["end"] - clip["start"], 4)}
    return re.sub(r"\{\{([\w.]+)\}\}", lambda found: str(values[found[1]]), (HERE / "page.html").read_text(encoding="utf-8"))


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--frames", type=Path, default=WORK / "frames")
    parser.add_argument("--gaps", action="store_true")
    parser.add_argument("--dark", action="store_true")
    options = parser.parse_args()
    project = WORK / "film"
    assets = project / "assets"
    if not (project / "hyperframes.json").exists():
        shutil.rmtree(project, ignore_errors=True)
        subprocess.run([str(toolkit.HOME / "python" / "Scripts" / "avt.exe"), "hyperframes", "init", project.name, "--example", "blank", "--non-interactive"],
                       cwd=WORK, check=True, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL)
    assets.mkdir(exist_ok=True)
    interface.write(WORK / "game", assets, film.BOX)
    gsap = sorted(toolkit.HOME.glob("node/node_modules/hyperframes/dist/vendor/npm/gsap@*/dist/gsap.min.js"))
    shutil.copyfile(gsap[-1], assets / "gsap.min.js")
    print("son : %.1f LUFS, crête %.1f dBTP" % sound.write(WORK / "game", assets), flush=True)
    if options.dark:
        plate.dark(assets / "plate.mp4")
    else:
        plate.write(options.frames, assets / "plate.mp4", options.gaps)
    (project / "index.html").write_text(page(), encoding="utf-8")
    print(f"projet prêt : {project}")


if __name__ == "__main__":
    main()
