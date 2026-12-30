"""What the film shows of the interface of the game, drawn from its own files: letters, message box, crosshair, key."""
from pathlib import Path

from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen
from PIL import Image

import swf

# The game draws its interface on 1280 x 720. The film shows it 1.8 times larger, a little more than a 1080p screen would.
SCALE = 1.8
FONTS = {"light": ("Futura CondensedLight", False), "medium": ("Futura Condensed", False), "bold": ("Futura Condensed", True)}

BOX, BOX_BOUNDS, BOX_GRID, BOX_OPACITY = 10, (-216.2, 216.1, -77.5, 77.3), (-187.55, 186.2, -46.2, 48.0), 205 / 256
MARKER = 4  # the two marks around the button of a message
CROSSHAIR = {523: (0.1, 9.55), 525: (-9.9, -0.45), 527: (0.1, -10.45), 529: (10.1, -0.45)}  # over a thing to use: shape, place
CROSSHAIR_SCALE, CROSSHAIR_REACH = 0.3132, 50


def write_font(source, name, bold, target):
    letters, ascent, descent = swf.font(source, name, bold)
    names = {character: f"u{ord(character):04X}" for character in letters}
    glyphs, metrics = {".notdef": TTGlyphPen(None).glyph()}, {".notdef": (600, 0)}
    for character, (advance, contours) in letters.items():
        pen = TTGlyphPen(None)
        for contour in contours:
            pen.moveTo(contour[0][0])
            for _, *points in contour:
                pen.lineTo(points[0]) if len(points) == 1 else pen.qCurveTo(*points)
            pen.closePath()
        glyphs[names[character]] = pen.glyph()
        metrics[names[character]] = (round(advance), 0)
    font = FontBuilder(2048, isTTF=True)
    font.setupGlyphOrder(list(glyphs))
    font.setupCharacterMap({ord(character): glyph for character, glyph in names.items()})
    font.setupGlyf(glyphs)
    font.setupHorizontalMetrics({glyph: (advance, font.font["glyf"][glyph].xMin if glyphs[glyph].numberOfContours else 0)
                                 for glyph, (advance, _) in metrics.items()})
    font.setupHorizontalHeader(ascent=round(ascent), descent=-round(descent))
    font.setupNameTable({"familyName": f"Game {target.stem}", "styleName": "Regular"})
    font.setupOS2(sTypoAscender=round(ascent), sTypoDescender=-round(descent), usWinAscent=round(ascent), usWinDescent=round(descent))
    font.setupPost()
    font.save(target)


def path(edges, fill, warp=lambda x, y: (x, y)):
    """What a fill covers, as the "d" of an SVG path."""
    lines = []
    for contour in swf.contours(edges, fill):
        steps = [f"M{'{:.2f} {:.2f}'.format(*warp(*contour[0][0]))}"]
        for _, *points in contour:
            steps.append(("L" if len(points) == 1 else "Q") + " ".join("{:.2f} {:.2f}".format(*warp(*p)) for p in points))
        lines.append("".join(steps) + "Z")
    return "".join(lines)


def paint(shape, warp=lambda x, y: (x, y), opacity=1.0):
    colours, edges = shape
    return "".join(
        f'<path fill="rgb({r},{g},{b})" fill-opacity="{(alpha[0] / 255 if alpha else 1) * opacity:.3f}" fill-rule="evenodd" d="{path(edges, i, warp)}"/>'
        for i, (r, g, b, *alpha) in enumerate(colours, 1))


def svg(width, height, content, left=0.0, top=0.0):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{width * SCALE:.1f}" height="{height * SCALE:.1f}" '
            f'viewBox="{left:.2f} {top:.2f} {width:.2f} {height:.2f}">{content}</svg>')


def message_box(source, width, height):
    """The frame of the messages at a size in pixels of the game: its corners keep theirs, its sides stretch."""
    x0, x1, y0, y1 = BOX_BOUNDS
    gx0, gx1, gy0, gy1 = BOX_GRID

    def stretch(v, low, high, start, end, size):
        if v <= start:
            return v - low
        if v >= end:
            return size - (high - v)
        first, last = start - low, size - (high - end)
        return first + (v - start) / (end - start) * (last - first)

    def warp(x, y):
        return stretch(x, x0, x1, gx0, gx1, width), stretch(y, y0, y1, gy0, gy1, height)

    return svg(width, height, paint(swf.shape(source, BOX), warp, BOX_OPACITY))


def crosshair(source):
    drawn = "".join(paint(swf.shape(source, number), lambda x, y, dx=dx, dy=dy: ((x + dx) * CROSSHAIR_SCALE, (y + dy) * CROSSHAIR_SCALE))
                    for number, (dx, dy) in CROSSHAIR.items())
    reach = CROSSHAIR_REACH * CROSSHAIR_SCALE
    return svg(2 * reach, 2 * reach, drawn, -reach, -reach)


def write(game, assets, box):
    """Everything the page needs, in its assets folder. The box is given in pixels of the game."""
    folder = game / "interface"
    (assets / "fonts").mkdir(parents=True, exist_ok=True)
    for weight, (name, bold) in FONTS.items():
        write_font(folder / "fonts_en.swf", name, bold, assets / "fonts" / f"{weight}.ttf")
    (assets / "box.svg").write_text(message_box(folder / "messagebox.swf", *box), encoding="utf-8")
    (assets / "marker.svg").write_text(svg(28.6, 14.8, paint(swf.shape(folder / "messagebox.swf", MARKER)), -14.25, -7.4), encoding="utf-8")
    (assets / "crosshair.svg").write_text(crosshair(folder / "hudmenu.swf"), encoding="utf-8")
    with Image.open(folder / "exported" / "e.png.dds") as key:
        key.convert("RGBA").save(assets / "key.png")


if __name__ == "__main__":
    root = Path(__file__).resolve().parents[2] / "work" / "video"
    write(root / "game", root / "film" / "assets", (400, 250))
