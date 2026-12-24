"""Reads what the film borrows from the interface files of the game: their shapes and their letters."""
import struct
import zlib
from pathlib import Path


class Bits:
    """Values of any width, most significant bit first, as Flash packs them."""

    def __init__(self, data, at=0):
        self.data, self.at = data, at * 8

    def read(self, count, signed=False):
        value = 0
        for _ in range(count):
            value = value << 1 | (self.data[self.at >> 3] >> (7 - (self.at & 7)) & 1)
            self.at += 1
        return value - (1 << count) if signed and count and value >> (count - 1) else value

    def align(self):
        self.at = (self.at + 7) // 8 * 8

    def short(self):
        return self.read(8) | self.read(8) << 8

    def rectangle(self):
        """Left, right, top, bottom, in pixels."""
        self.align()
        width = self.read(5)
        sides = [self.read(width, True) / 20 for _ in range(4)]
        self.align()
        return sides


def tags(path):
    """[(code, content)] of a file, compressed or not."""
    raw = Path(path).read_bytes()
    data = zlib.decompress(raw[8:]) if raw[:1] == b"C" else raw[8:]
    at, found = (5 + 4 * (data[0] >> 3) + 7) // 8 + 4, []
    while at < len(data):
        head = struct.unpack_from("<H", data, at)[0]
        at, code, length = at + 2, head >> 6, head & 63
        if length == 63:
            at, length = at + 4, struct.unpack_from("<I", data, at)[0]
        found.append((code, data[at:at + length]))
        at += length
    return found


def fills(bits, alpha):
    """Colours of the plain fills, None for the others, which the film does not use."""
    count = bits.read(8)
    colours = []
    for _ in range(count if count < 255 else bits.short()):
        if bits.read(8):
            raise ValueError("plain fill expected")
        colours.append([bits.read(8) for _ in range(4 if alpha else 3)])
    return colours


def outline(bits, unit):
    """The edges of a shape: [(fill on one side, fill on the other, points)], two points for a line, three for a curve."""
    bits.align()
    sizes, sides = (bits.read(4), bits.read(4)), [0, 0]
    x = y = 0
    edges = []
    while True:
        if bits.read(1):
            straight, width = bits.read(1), bits.read(4) + 2
            points = [(x, y)]
            if not straight:
                steps = [(bits.read(width, True), bits.read(width, True)) for _ in range(2)]
            elif bits.read(1):
                steps = [(bits.read(width, True), bits.read(width, True))]
            else:
                steps = [(0, bits.read(width, True))] if bits.read(1) else [(bits.read(width, True), 0)]
            for dx, dy in steps:
                x, y = x + dx, y + dy
                points.append((x, y))
            edges.append((*sides, [(px / unit, py / unit) for px, py in points]))
            continue
        flags = bits.read(5)
        if not flags:
            return edges
        if flags & 1:
            width = bits.read(5)
            x, y = bits.read(width, True), bits.read(width, True)
        for side in (0, 1):
            if flags & 2 << side:
                sides[side] = bits.read(sizes[0])
        if flags & 8:
            bits.read(sizes[1])
        if flags & 16:
            raise ValueError("one set of styles expected")


def shape(path, wanted):
    """Colours and edges of a shape, by its number."""
    for code, data in tags(path):
        if code in (2, 22, 32) and struct.unpack_from("<H", data)[0] == wanted:
            bits = Bits(data, 2)
            bits.rectangle()
            colours = fills(bits, code == 32)
            if bits.read(8):
                raise ValueError("no line expected")
            return colours, outline(bits, 20)
    raise KeyError(f"{path}: no shape {wanted}")


def contours(edges, fill):
    """The closed lines around what a fill covers, that fill always on the same side."""
    ways = [points for a, b, points in edges if b == fill != a] + [points[::-1] for a, b, points in edges if a == fill != b]
    found = []
    while ways:
        line = [ways.pop(0)]
        while line[-1][-1] != line[0][0]:
            following = next((i for i, way in enumerate(ways) if way[0] == line[-1][-1]), None)
            if following is None:
                raise ValueError("open contour")
            line.append(ways.pop(following))
        found.append(line)
    return found


def font(path, name, bold=False):
    """The letters of an embedded font: {character: (advance, contours)}, on an em of 2048, y up; its ascent and descent."""
    for code, data in tags(path):
        if code != 75 or data[5:5 + data[4]].rstrip(b"\0").decode("latin1") != name or data[2] & 1 != bold:
            continue
        flags, start = data[2], 5 + data[4]
        count, start = struct.unpack_from("<H", data, start)[0], start + 2
        offset, size = ("<I", 4) if flags & 8 else ("<H", 2)
        places = [struct.unpack_from(offset, data, start + size * i)[0] for i in range(count + 1)]
        codes = struct.unpack_from(f"<{count}H", data, start + places[-1])
        at = start + places[-1] + 2 * count
        ascent, descent = struct.unpack_from("<HH", data, at)
        advances = struct.unpack_from(f"<{count}h", data, at + 6)
        letters = {}
        for letter, place, advance in zip(codes, places, advances):
            edges = [(a, b, [(x, -y) for x, y in points]) for a, b, points in outline(Bits(data, start + place), 10)]
            letters[chr(letter)] = (advance / 10, contours(edges, 1))
        return letters, ascent / 10, descent / 10
    raise KeyError(f"{path}: no font {name}")
