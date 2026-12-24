"""The film as data: what each shot shows, when, and from where.

Pure Python: scene.py (Blender), sound.py and assemble.py all read it. Positions are in game units; the times of a shot
count from its first picture, in seconds. The cuts fall on the hits of the music that the Underforge plays.
"""
from dataclasses import dataclass, field
from math import dist

FPS, SIZE, LENGTH = 30, (1920, 1080), 33.5
RISE = 0.9  # seconds that a totem takes to appear, from one end to the other

# The film borrows one passage of the track, from this second on. Its hits, measured in the file, in seconds of the file.
TAKE = 4.6
HITS = {"light": 4.805, "name": 5.6, "stands": 9.48, "hunt": 11.09, "brotherhood": 12.68, "fear": 14.115, "hint": 15.82, "press": 17.41,
        "place": 23.68, "second": 26.725, "third": 28.41, "full": 29.99, "card": 33.265, "last": 36.3}
AT = {name: round(second - TAKE, 3) for name, second in HITS.items()}  # the same ones, in seconds of the film

TOTEMS = ("Hunt", "Brotherhood", "Fear")
ALONG = {"Hunt": (0.86, 0.5, 0.0)}  # it lies flat: it appears along its handle, the two others from their foot up
HUNT, BROTHERHOOD, FEAR = (-44, 1510, -214), (274, 1446, -212), (284, 980, -211)  # what the lens looks at on each one

# Two lamps for each stand, those of the pictures of docs/images/.
WARM, COOL = (1.0, 0.78, 0.5), (0.62, 0.8, 1.0)


def stand(key, back, cool=2.4):
    return (key, 5.0, WARM), (back, cool, COOL)


HUNT_LAMPS = stand((-26, 1447, -130), (-104, 1498, -170))
BROTHERHOOD_LAMPS = stand((220, 1408, -130), (231, 1502, -170))
FEAR_LAMPS = stand((232, 1023, -130), (332, 1021, -170))
ROOM = {"lamps": (*HUNT_LAMPS, *BROTHERHOOD_LAMPS, *FEAR_LAMPS), "beams": True, "ambient": 0.6, "exposure": 1.25}

PUSH = 1.05  # the held picture is enlarged that much by the page
BOX = (410, 224)  # the message, in pixels of the interface of the game, 1280 x 720
BOX_MIDDLE = (640, 520)  # where the film puts it, in pixels of the film: the glass stays in sight on its right


@dataclass(frozen=True)
class Shot:
    name: str
    start: float  # second of the film
    end: float
    path: tuple  # camera: (second, eye, target, lens, pace towards this point)
    glass: tuple = ()  # totems in glass from the first picture; what is neither in glass nor real is missing
    real: tuple = ()  # totems already back
    cast: dict = field(default_factory=dict)  # second at which a glass appears
    earned: dict = field(default_factory=dict)  # second at which a glass becomes the totem
    lamps: tuple = ()  # (position, watts, colour); they do not move within a shot
    beams: bool = False  # the beams of light of the room: near a stand they would be flat sheets
    held: float | None = None  # second from which the picture stays the same
    focus: tuple | None = None  # what stays sharp; everything does without it
    stop: float = 5.6
    ambient: float = 0.45
    exposure: float = 1.3
    within: tuple = (0.03, 0.03, 0.97, 0.97)  # part of the picture that holds the totems at the end: left, top, right, bottom

    @property
    def first(self):
        return round(self.start * FPS)

    @property
    def count(self):
        return round(self.end * FPS) - self.first

    @property
    def drawn(self):
        """Pictures to compute: a held one is computed once."""
        return self.count if self.held is None else min(self.count, round(self.held * FPS) + 1)

    @property
    def shown(self):
        """The totems that the shot is about."""
        return tuple(dict.fromkeys((*self.cast, *self.earned, *self.real, *self.glass)))


PACES = {
    "even": lambda x: x,
    "smooth": lambda x: x * x * x * (x * (6 * x - 15) + 10),
    "stop": lambda x: 1 - (1 - x) ** 3,
}


def camera(shot, second):
    """Eye, target and lens at a second of the shot."""
    path = shot.path
    if second <= path[0][0]:
        before, after, x = path[0], path[1], 0.0
        if after[4] == "even":  # keeps its speed through the cut, for the motion blur
            x = (second - before[0]) / (after[0] - before[0])
    elif second >= path[-1][0]:
        before, after, x = path[-2], path[-1], 1.0
        if after[4] == "even":
            x = (second - before[0]) / (after[0] - before[0])
    else:
        before, after = next((a, b) for a, b in zip(path, path[1:]) if a[0] <= second <= b[0])
        x = PACES[after[4]]((second - before[0]) / (after[0] - before[0]))
    mix = lambda a, b: a + (b - a) * x  # noqa: E731
    return tuple(map(mix, before[1], after[1])), tuple(map(mix, before[2], after[2])), mix(before[3], after[3])


def level(start, second, length=RISE):
    """0 before, 1 after: how far a totem has appeared."""
    return min(1.0, max(0.0, (second - start) / length))


def totems(shot, second):
    """{totem: (glass, real)}: how much of each has appeared, from its first end. The real one replaces the glass."""
    return {
        name: (level(shot.cast[name], second) if name in shot.cast else float(name in (*shot.glass, *shot.earned)),
               level(shot.earned[name], second) if name in shot.earned else float(name in shot.real))
        for name in TOTEMS
    }


def since(start, hit):
    """Seconds from a cut to a hit."""
    return AT[hit] - AT[start]


CLOSE = ((-16, 1392, -164), (-44, 1514, -215), 44)
ASIDE = ((-22, 1386, -164), (-74, 1504, -216), 40)

SHOTS = (
    Shot("room", 0, AT["stands"], (
        (0, (-490, 1300, -130), (150, 1284, -205), 27, ""),
        (AT["stands"], (-405, 1297, -138), (160, 1296, -207), 27, "even")), **ROOM),
    Shot("hunt", AT["stands"], AT["brotherhood"], (
        (0, (20, 1368, -146), (-43, 1513, -213), 44, ""),
        (since("stands", "brotherhood"), (-14, 1364, -153), (-45, 1514, -213), 45, "even")),
        lamps=HUNT_LAMPS, cast={"Hunt": since("stands", "hunt")}, focus=HUNT),
    Shot("brotherhood", AT["brotherhood"], AT["fear"], (
        (0, (142, 1366, -150), (273, 1456, -213), 46, ""),
        (since("brotherhood", "fear"), (158, 1350, -152), (274, 1456, -213), 46, "even")),
        lamps=BROTHERHOOD_LAMPS, cast={"Brotherhood": 0.1}, focus=BROTHERHOOD),
    Shot("fear", AT["fear"], AT["hint"], (
        (0, (188, 1097, -152), (291, 967, -211), 46, ""),
        (since("fear", "hint"), (170, 1084, -155), (292, 967, -211), 46, "even")),
        lamps=FEAR_LAMPS, cast={"Fear": 0.1}, focus=FEAR),
    Shot("hint", AT["hint"], AT["place"], (
        (0, (-5, 1365, -150), (-44, 1514, -214.7), 44, ""),
        (1.3, *CLOSE, "smooth"), (since("hint", "press") + 0.03, *CLOSE, "smooth"), (2.7, *ASIDE, "smooth")),
        lamps=HUNT_LAMPS, glass=("Hunt",), held=2.7, focus=HUNT, within=(0.56, 0.2, 0.97, 0.8)),
    Shot("hunt-back", AT["place"], AT["second"], (
        (0, (-24, 1384, -166), (-12, 1520, -216), 44, ""),
        (since("place", "second"), (12, 1374, -161), (-7, 1528, -214), 42, "even")),
        lamps=HUNT_LAMPS, earned={"Hunt": 0.35}, focus=HUNT, within=(0.03, 0.2, 0.6, 0.9)),
    Shot("brotherhood-back", AT["second"], AT["third"], (
        (0, (222, 1335, -163), (274, 1456, -215), 44, ""),
        (since("second", "third"), (240, 1333, -166), (275, 1456, -215), 44, "even")),
        lamps=BROTHERHOOD_LAMPS, real=("Hunt",), earned={"Brotherhood": 0.2}, focus=BROTHERHOOD),
    Shot("fear-back", AT["third"], AT["full"], (
        (0, (199, 1030, -178), (293, 966, -212), 40, ""),
        (since("third", "full"), (214, 1040, -176), (293, 966, -212), 40, "even")),
        lamps=FEAR_LAMPS, real=("Hunt", "Brotherhood"), earned={"Fear": 0.2}, focus=FEAR, stop=8.0),
    Shot("full", AT["full"], AT["card"], (
        (0, (-272, 1496, -140), (60, 1375, -215), 29, ""),
        (since("full", "card"), (-330, 1493, -138), (56, 1375, -213), 29, "stop")),
        real=TOTEMS, **ROOM),
)

# Words on the picture, by second of the film. The page lays them out.
TITLES = (
    ("name", AT["name"], AT["stands"] - 0.1), ("missing", AT["stands"] + 0.35, AT["hint"] - 0.15), ("hint", AT["hint"] + 0.15, 14.7),
    ("place", AT["place"] + 0.5, AT["second"] - 0.05), ("full", AT["full"] + 0.3, AT["card"] - 0.1), ("end", AT["card"] + 0.15, LENGTH),
)
PROMPT = (AT["press"] - 1.3, AT["press"])  # "Examine", then the player presses the key
BOX_TIMES = (AT["press"] + 0.06, AT["place"] - 0.1)  # the message of the mod


def shot_at(frame):
    """The shot of a picture of the film, and the second of the shot. The last picture stays under the end card."""
    last = SHOTS[-1]
    if frame >= last.first + last.count:
        return last, (last.count - 1) / FPS
    shot = next(s for s in SHOTS if s.first <= frame < s.first + s.count)
    return shot, min(frame - shot.first, shot.drawn - 1) / FPS


def distance(shot, second):
    return dist(camera(shot, second)[0], shot.focus)


if __name__ == "__main__":
    for s in SHOTS:
        print(f"{s.name:17s} {s.start:6.2f} -> {s.end:6.2f} s  pictures {s.first:4d} + {s.count:3d}, computed {s.drawn:3d}")
    print(f"{sum(s.drawn for s in SHOTS)} pictures to compute, {round(LENGTH * FPS)} in the film")
