"""Turns the views of underforge.py (work/visuals/frames/) into the pictures of docs/images/.

    python tools/visuals/compose.py [--frames DIR] [--out DIR]

The hints and the names are those of the built plugin and of the game, the menu is read from its script. Every picture says that it is a render.
"""
import argparse
import json
import math
import re
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps

ROOT = Path(__file__).resolve().parents[2]
WORK = ROOT / "work" / "visuals"
FACE = Path("C:/Windows/Fonts/bahnschrift.ttf")

WHITE, GREY, GLASS, INK = (238, 238, 232), (186, 190, 192), (170, 214, 240), (8, 10, 12)
TITLE = ("Underforge", "Totem Placeholders")
CREAM = (226, 214, 184)
NOTICE = "Rendered in Blender from the files of the game, not an in-game screenshot"

TOTEMS = ("Hunt", "Brotherhood", "Fear")


def font(size, style="Light Condensed"):
    face = ImageFont.truetype(str(FACE), size)
    face.set_variation_by_name(style)
    return face


class Picture:
    """A view cropped to `size`, on which shades and text are laid."""

    def __init__(self, frame, size, centring=(0.5, 0.5)):
        with Image.open(frame) as view:
            self.image = ImageOps.fit(view.convert("RGB"), size, Image.Resampling.LANCZOS, centering=centring)
        self.size, self.grounded = size, False

    def shade(self, stops, horizontal):
        """Darkens along one axis: (position 0..1, strength 0..255) stops."""
        length = self.size[0] if horizontal else self.size[1]
        line = []
        for i in range(length):
            at = i / (length - 1)
            (p0, v0), (p1, v1) = next((a, b) for a, b in zip(stops, stops[1:]) if at <= b[0])
            line.append(round(v0 + (v1 - v0) * (at - p0) / ((p1 - p0) or 1)))
        mask = Image.new("L", (length, 1) if horizontal else (1, length))
        mask.putdata(line)
        self.image.paste(Image.new("RGB", self.size, INK), mask=mask.resize(self.size))

    def text(self, at, words, size, colour=WHITE, style="Light Condensed", anchor="ls", spacing=0.0):
        """One line over a soft halo, letters `spacing` ems apart. Returns its width."""
        face, x, y = font(size, style), *at
        widths = [face.getlength(c) + size * spacing for c in words]
        total = sum(widths) - size * spacing
        left = x - total / 2 if anchor[0] == "m" else x - total if anchor[0] == "r" else x
        halo = Image.new("L", self.size)
        pen = ImageDraw.Draw(halo)
        places = [left + sum(widths[:i]) for i in range(len(words))]
        for place, letter in zip(places, words):
            pen.text((place, y), letter, 200, face, anchor="l" + anchor[1])
        self.image.paste(Image.new("RGB", self.size, INK), mask=halo.filter(ImageFilter.GaussianBlur(max(2, size / 9))))
        pen = ImageDraw.Draw(self.image)
        for place, letter in zip(places, words):
            pen.text((place, y), letter, colour, face, anchor="l" + anchor[1])
        return total

    def claws(self, middle, height, found):
        """Three strokes of a claw, one for each totem: plain once it is brought back, a mere outline until then."""
        scale, wide = 4, 0.25  # of a stroke to the next, for a height of 1
        box = round(height * scale * 1.2)
        for i in range(3):
            drawn = Image.new("L", (box, box))
            pen, line = ImageDraw.Draw(drawn), max(3, round(height * scale * 0.022))
            left, up = box / 2 + (i - 1) * wide * height * scale, box / 2 + (abs(i - 1) - 0.5) * 0.12 * height * scale
            edge, back = [], []
            for step in range(33):  # a curved blade, pointed at both ends
                t = step / 32
                x = left + (0.16 - 0.32 * t + 0.1 * math.sin(math.pi * t)) * height * scale
                y = up + (t - 0.5) * 0.92 * height * scale
                half = 0.062 * height * scale * math.sin(math.pi * t) ** 0.8
                edge.append((x - half, y))
                back.append((x + half, y))
            blade = edge + back[::-1]
            if i < found:
                pen.polygon(blade, fill=255)
            else:
                pen.line([*blade, blade[0]], fill=255, width=line, joint="curve")
            small = drawn.resize((round(box / scale),) * 2, Image.Resampling.LANCZOS)
            mark = Image.new("L", self.size)
            mark.paste(small, (round(middle[0] - small.width / 2), round(middle[1] - small.height / 2)))
            self.image.paste(Image.new("RGB", self.size, INK), mask=mark.filter(ImageFilter.GaussianBlur(max(2, height / 16))))
            self.image.paste(Image.new("RGB", self.size, CREAM if i < found else GLASS), mask=mark)

    def leader(self, points):
        """A line that ends in a dot, drawn large then reduced: PIL does not smooth its lines."""
        drawn = Image.new("L", [v * 3 for v in self.size])
        pen, large = ImageDraw.Draw(drawn), [(x * 3, y * 3) for x, y in points]
        pen.line(large, fill=255, width=6, joint="curve")
        x, y = large[-1]
        pen.ellipse([x - 19, y - 19, x + 19, y + 19], fill=255)
        mask = drawn.resize(self.size, Image.Resampling.LANCZOS)
        self.image.paste(Image.new("RGB", self.size, INK), mask=mask.filter(ImageFilter.GaussianBlur(3)))
        self.image.paste(Image.new("RGB", self.size, GLASS), mask=mask)

    def rule(self, x, y, width):
        """A thin line that fades at its right end."""
        fade = Image.linear_gradient("L").rotate(90).resize((round(width), 3))
        self.image.paste(Image.new("RGB", fade.size, GLASS), (round(x), round(y)), ImageOps.invert(fade) if fade.getpixel((0, 0)) < 128 else fade)

    def ground(self):
        """Darkens the lower edge, once, for the notice that every picture carries."""
        if not self.grounded:
            self.shade([(0, 0), (0.92, 0), (1, 170)], horizontal=False)
            self.grounded = True

    def caption(self, title, line, found):
        width, height = self.size
        self.ground()
        self.shade([(0, 0), (0.7, 0), (1, 225)], horizontal=False)
        self.claws((112, height - 108), 124, found)
        self.text((196, height - 118), title, 60, style="SemiBold Condensed", spacing=0.02)
        self.text((196, height - 66), line, 34, GREY)
        return self

    def save(self, out, name):
        width, height = self.size
        self.ground()
        self.text((width - 20, height - 14), NOTICE, max(13, round(height / 62)), GREY, anchor="rs")
        self.image.save(out / f"{name}.jpg", quality=90, optimize=True, progressive=True)
        print(f"{name}.jpg {width}x{height}")


def titled(frame, size, scale, top, lines, mark=0):
    """The name of the mod on the left, over a shade."""
    picture = Picture(frame, size)
    picture.shade([(0, 215), (0.3, 150), (0.56, 0), (1, 0)], horizontal=True)
    left, y = round(76 * scale), top
    if mark:
        picture.claws((left + mark * 0.36, y - mark * 0.88), mark, 1)
    picture.text((left, y), "SKYRIM SPECIAL EDITION", round(27 * scale), GREY, spacing=0.22)
    for word in TITLE:
        y += round(104 * scale)
        width = picture.text((left, y), word, round(100 * scale), style="SemiBold Condensed", spacing=0.01)
    y += round(34 * scale)
    picture.rule(left, y, width)
    for line in lines:
        y += round(54 * scale)
        picture.text((left, y), line, round(38 * scale), WHITE if line == lines[0] else GREY)
    return picture


def wrap(text, face, width):
    lines = []
    for paragraph in text.split("\n"):
        line = ""
        for word in paragraph.split():
            if face.getlength(f"{line} {word}") > width:
                lines.append(line)
                line = word
            else:
                line = f"{line} {word}".strip()
        lines.append(line)
    return lines


def side_by_side(frames, found):
    """One view of each stand, with the name of its totem and whether it is there."""
    picture = Picture(frames[0], (1920, 1080))
    for i, (frame, name) in enumerate(zip(frames, TOTEMS)):
        with Image.open(frame) as view:
            picture.image.paste(ImageOps.fit(view.convert("RGB"), (640, 1080), Image.Resampling.LANCZOS), (640 * i, 0))
    picture.shade([(0, 200), (0.2, 0), (1, 0)], horizontal=False)
    pen = ImageDraw.Draw(picture.image)
    for x in (640, 1280):
        pen.rectangle([x - 3, 0, x + 2, 1080], fill=INK)
    for i, name in enumerate(TOTEMS):
        picture.text((640 * i + 320, 86), f"Totem of {'the ' if name == 'Hunt' else ''}{name}", 46, style="SemiBold Condensed", anchor="ms", spacing=0.01)
        picture.text((640 * i + 320, 128), "Brought back" if i < found else "Still missing", 30, CREAM if i < found else GLASS, anchor="ms")
    return picture


def room(frame, size):
    """The whole room, with the name of each totem tied to its stand."""
    picture = Picture(frame, size)
    places = json.loads(frame.with_suffix(".json").read_text(encoding="utf-8"))
    for name, (x, y), anchor in [("Hunt", (330, 420), "ms"), ("Brotherhood", (640, 330), "ms"), ("Fear", (1560, 330), "ms")]:
        x0, y0, x1, y1 = places[name]
        mark = ((x0 + x1) / 2 * size[0], y0 * size[1] - 12)  # just above the glass, which is small from here
        picture.leader([(x, y + 14), mark])
        picture.text((x, y), f"Totem of {'the ' if name == 'Hunt' else ''}{name}", 36, style="SemiBold Condensed", anchor=anchor, spacing=0.01)
    return picture


def clicks(frame, prompts):
    """The same stand twice: what the crosshair meets while the totem is missing, then once it can be put down."""
    picture = Picture(frame, (1920, 1080))
    with Image.open(frame) as view:
        half = ImageOps.fit(view.convert("RGB"), (960, 1080), Image.Resampling.LANCZOS)
    for i, (when, (verb, name), who) in enumerate(prompts):
        x = 960 * i
        picture.image.paste(half, (x, 0))
        pen = ImageDraw.Draw(picture.image)
        pen.ellipse([x + 476, 568, x + 484, 576], fill=WHITE)
    picture.shade([(0, 200), (0.22, 0), (1, 0)], horizontal=False)
    ImageDraw.Draw(picture.image).rectangle([957, 0, 962, 1080], fill=INK)
    for i, (when, (verb, name), who) in enumerate(prompts):
        x = 960 * i + 480
        picture.text((x, 86), when, 46, style="SemiBold Condensed", anchor="ms", spacing=0.01)
        picture.text((x, 128), who, 30, CREAM if i else GLASS, anchor="ms")
        picture.text((x, 690), f"E)  {verb}", 42, anchor="ms")
        picture.text((x, 736), name, 42, style="SemiBold Condensed", anchor="ms")
    return picture


def hint(frame, size, text):
    """The view behind the message of a stand, laid out like a message of the game."""
    picture = Picture(frame, size)
    face = font(36)
    lines = wrap(text, face, 800)
    height, middle = 46 * len(lines) + 190, size[0] * 0.34  # the glass is on the right
    box = (round(middle - 500), round((size[1] - height) / 2), round(middle + 500), round((size[1] + height) / 2))
    dark = Image.blend(picture.image.crop(box).filter(ImageFilter.GaussianBlur(6)), Image.new("RGB", (box[2] - box[0], box[3] - box[1]), INK), 0.82)
    picture.image.paste(dark, box[:2])
    pen = ImageDraw.Draw(picture.image)
    pen.rectangle(box, outline=(150, 152, 150), width=2)
    pen.rectangle([box[0] + 7, box[1] + 7, box[2] - 7, box[3] - 7], outline=(80, 82, 82), width=1)
    y = box[1] + 74
    for i, line in enumerate(lines):
        pen.text((middle, y), line, WHITE, font(44, "SemiBold Condensed") if i == 0 else face, anchor="ms")
        y += 46
    pen.text((middle, box[3] - 42), "OK", WHITE, font(38, "SemiBold Condensed"), anchor="ms")
    return picture


def menu(frame, size, script):
    """The page of the mod in the menu of SkyUI, drawn from its script, over the view."""
    source = script.read_text(encoding="utf-8")
    title = re.search(r'ModName = "(.+?)"', source)[1]
    options = re.findall(r'AddToggleOptionST\("(\w+)", "(.+?)", (\w+)\(\)\)', source)
    about = dict(re.findall(r'^State (\w+)\n.*?SetInfoText\("(.+?)"\)', source, re.MULTILINE | re.DOTALL))
    default = {state: value == "True" for state, value in re.findall(r"^State (\w+)\n.*?OnDefaultST\(\)\n\s*\w+\((True|False)\)", source, re.MULTILINE | re.DOTALL)}
    chosen = options[-1][0]

    picture = Picture(frame, size)
    left, top, right, bottom, split = 72, 190, 1150, 790, 420
    box = (left, top, right, bottom)
    behind = picture.image.crop(box).filter(ImageFilter.GaussianBlur(9))
    picture.image.paste(Image.blend(behind, Image.new("RGB", behind.size, INK), 0.84), box[:2])
    pen, line = ImageDraw.Draw(picture.image), (112, 114, 112)
    pen.rectangle(box, outline=line, width=2)
    pen.line([(split, top + 96), (split, bottom - 210)], fill=line, width=1)
    for y in (top + 96, bottom - 210):
        pen.line([(left + 34, y), (right - 34, y)], fill=line, width=1)
    picture.text((left + 40, top + 62), "MOD CONFIGURATION", 32, GREY, spacing=0.05)
    picture.text((split + 36, top + 62), title.upper(), 40, style="SemiBold Condensed", spacing=0.05)
    picture.text((left + 40, top + 172), title, 34, style="SemiBold Condensed")
    for i, (state, label, _) in enumerate(options):
        y = top + 176 + 84 * i
        if state == chosen:
            band = Image.new("L", picture.size)
            ImageDraw.Draw(band).rectangle([split + 20, y - 46, right - 34, y + 22], fill=46)
            picture.image.paste(Image.new("RGB", picture.size, GLASS), mask=band)
        pen = ImageDraw.Draw(picture.image)
        picture.text((split + 40, y), label, 38, WHITE if state == chosen else GREY)
        x = right - 96
        pen = ImageDraw.Draw(picture.image)
        pen.rectangle([x, y - 30, x + 34, y + 4], outline=CREAM, width=2)
        if default[state]:
            pen.line([(x + 7, y - 14), (x + 15, y - 5), (x + 28, y - 24)], fill=CREAM, width=4, joint="curve")
    y = bottom - 162
    for told in wrap(about[chosen].replace("\\n", "\n"), font(30), right - left - 90):
        picture.text((left + 44, y), told, 30, WHITE)
        y += 40
    return picture


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--frames", type=Path, default=WORK / "frames")
    ap.add_argument("--out", type=Path, default=ROOT / "docs" / "images")
    args = ap.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    totems = {t["name"]: t for t in json.loads((WORK / "underforge.json").read_text(encoding="utf-8"))["totems"]}
    if tuple(totems) != TOTEMS:
        raise SystemExit("the plugin does not have the totems that the pictures expect")
    full = (1920, 1080)

    def frame(name):
        return args.frames / f"{name}.png"

    def stands(found):
        return side_by_side([frame(name.lower() + ("-found" if i < found else "")) for i, name in enumerate(TOTEMS)], found)

    titled(frame("cover"), full, 0.98, 420, ["See what is missing. Know who to ask.", "No SKSE needed, light plugin"], mark=170).save(args.out, "nexus-cover")
    # Nexus writes the name of the mod over the lower left of its header.
    header = Picture(frame("banner"), (1300, 372))
    header.shade([(0, 150), (0.4, 0), (1, 0)], horizontal=True)
    header.save(args.out, "nexus-header")
    titled(frame("banner"), (1280, 400), 0.66, 98, ["See what is missing. Know who to ask."]).save(args.out, "banner")
    stands(0).caption("Three stands, three totems to find", "Each one shows in glass what belongs there", 0).save(args.out, "totems-missing")
    stands(1).caption("The first totem is back", "Its glass is gone, the two others still wait", 1).save(args.out, "totems-progress")
    stands(3).caption("The full set", "Only the totems of the game are left", 3).save(args.out, "totems-found")
    room(frame("room"), full).caption("The Underforge", "Hidden under the Skyforge, in Whiterun", 0).save(args.out, "underforge")
    message = hint(frame("hint"), full, totems["Brotherhood"]["hint"].replace("\r\n", "\n").replace("%.0f", "1"))
    message.ground()
    message.claws((112, full[1] - 108), 124, 1)
    message.save(args.out, "hint")
    hunt = totems["Hunt"]
    clicks(frame("click"), [
        ("The totem is still out there", hunt["prompt"], "The hint of the mod"),
        ("Aela has seen it", hunt["receptacle"], "The receptacle of the game"),
    ]).caption("Never in the way", "Once the totem can be placed, the stand is the one of the game", 0).save(args.out, "receptacle")
    menu(frame("room"), full, ROOT / "src" / "Papyrus" / "UFTP_Menu.psc").caption("Hints, or just the glass", "Settings page for SkyUI, optional", 0).save(args.out, "menu")


main()
