"""The sound of the film, from the files of the game: music.wav, which can be replaced, and effects.wav.

The music is one passage, without a cut, of the one that the Underforge plays: its hits give the cuts of film.py. The effects
follow the times of film.py. Both files are levelled together: the loudness and the peaks are those of their sum.
"""
from pathlib import Path

import numpy as np

import film
import toolkit

RATE, LOUDNESS, CEILING = 48000, -14.0, -1.8  # samples per second, LUFS, dB
FX = "sound/fx"

SCORE = "music/dungeon/cave/mus_dungeon_cave_02.xwm"
SCORE_GAIN, SCORE_IN, SCORE_OUT = 3.0, 0.15, 1.7  # decibels, seconds to come in, seconds to go
# What the cave sounds like: (file, decibels). The files loop.
CAVE = ((f"{FX}/ambt/dungeon/cave/ambt_dungeon_cave_generic_2dlp.wav", -16.0), (f"{FX}/amb/dungeon/cave/drips/amb_dungeon_cave_drips_a_2dlp.wav", -9.0))
GLASS = [f"{FX}/ui/focus/ui_menu_focus_0{n}.wav" for n in (2, 4, 5, 6)]
PLACED = [f"{FX}/itm/generic/down/itm_generic_down_0{n}.wav" for n in (1, 2)]
SHIMMER, NAMED = f"{FX}/ui/skills/perkselect/a/ui_perkselect_a_01.wav", f"{FX}/ui/ui_quest_new.wav"
OPEN, CLOSE = (tuple(f"{FX}/ui/{name}.wav" for name in names) for names in (("ui_menu_ok", "ui_select_on"), ("ui_menu_cancel", "ui_select_off")))


def gain(decibels):
    return 10 ** (decibels / 20)


class Sounds:
    """The files of the game, as (samples, 2) arrays."""

    def __init__(self, game):
        self.game, self.read = game, {}

    def __call__(self, name):
        if name not in self.read:
            raw = toolkit.run("-i", self.game / name, "-ac", 2, "-ar", RATE, "-f", "f32le", "-", capture_output=True).stdout
            self.read[name] = np.frombuffer(raw, np.float32).reshape(-1, 2)
        return self.read[name]


def lay(track, sound, second, decibels=0.0):
    """Adds a sound to a track."""
    start = round(second * RATE)
    sound = sound[:len(track) - start]
    track[start:start + len(sound)] += sound * gain(decibels)


def make_way(track, second, decibels=-5.0):
    """Lowers the music for half a second, for a totem that comes back to be heard. Never on a hit of the music."""
    at = np.arange(round(0.8 * RATE)) / RATE
    dip = np.interp(at, (0, 0.05, 0.25, 0.8), (0, 1, 1, 0))
    start = round((second - 0.05) * RATE)
    track[start:start + len(dip)] *= gain(decibels * dip)[:, None]


def score(sounds, track):
    """The passage of the track that the film borrows, in one piece."""
    piece = sounds(SCORE)[round(film.TAKE * RATE):][:len(track)].copy()
    for length, view in ((SCORE_IN, piece), (SCORE_OUT, piece[::-1])):
        ramp = np.sin(np.linspace(0, np.pi / 2, round(length * RATE)))[:, None] ** 2
        view[:len(ramp)] *= ramp
    lay(track, piece, 0.0, SCORE_GAIN)


def cave(sounds, track):
    for name, decibels in CAVE:
        loop = sounds(name)
        lay(track, loop[np.arange(len(track)) % len(loop)], 0.0, decibels)


def effects(sounds, track, music):
    """What the pictures do, one frame after they do it."""
    late = 1 / film.FPS
    lay(track, sounds(NAMED), film.TITLES[0][1] - 0.3, -13)
    cast = placed = 0
    for shot in film.SHOTS:
        for second in shot.cast.values():
            lay(track, sounds(GLASS[cast % len(GLASS)]), shot.start + second + late, 5)
            cast += 1
        for second in shot.earned.values():
            at = shot.start + second + late
            make_way(music, at)
            lay(track, sounds(PLACED[placed % len(PLACED)]), at, 6)
            lay(track, sounds(SHIMMER), at, -6)
            placed += 1
    for names, second in ((OPEN, film.PROMPT[1] + late), (CLOSE, film.BOX_TIMES[1] - 0.05)):
        for name, decibels in zip(names, (-3, 10)):
            lay(track, sounds(name), second, decibels)


def holding(mix):
    """The gain that keeps a sound under the ceiling: it falls 5 ms ahead of a peak and comes back in 120 ms."""
    step = RATE // 1000
    peaks = np.abs(mix[:len(mix) // step * step]).reshape(-1, step, 2).max((1, 2))
    needed = np.minimum(1, gain(CEILING) / np.maximum(peaks, 1e-9))
    ahead = np.min([np.roll(needed, -k) for k in range(6)], 0)
    kept, level = np.empty_like(ahead), 1.0
    for i, wanted in enumerate(ahead):
        level = wanted if wanted < level else level + (wanted - level) * (1 - np.exp(-1 / 120))
        kept[i] = level
    smooth = np.convolve(np.pad(kept, 2, "edge"), np.ones(5) / 5, "valid")
    return np.interp(np.arange(len(mix)) / step, np.arange(len(smooth)) + 0.5, np.minimum(smooth, ahead))[:, None]


def write(game, assets):
    """Returns the loudness and the true peak of the film."""
    sounds, length = Sounds(game), round(film.LENGTH * RATE)
    music, others = np.zeros((length, 2)), np.zeros((length, 2))
    score(sounds, music)
    cave(sounds, others)
    effects(sounds, others, music)
    whole, level = assets / "whole.wav", 0.0

    def save(file, samples):
        toolkit.run("-f", "f32le", "-ar", RATE, "-ac", 2, "-i", "pipe:0", "-c:a", "pcm_s24le", file, data=samples.astype(np.float32).tobytes())

    for _ in range(4):  # the ceiling takes some loudness away: a few turns give it back
        louder = gain(level)
        hold = holding((music + others) * louder)
        save(whole, (music + others) * louder * hold)
        loud, peak = toolkit.loudness(whole)
        if abs(loud - LOUDNESS) < 0.15:
            break
        level += LOUDNESS - loud
    save(assets / "music.wav", music * louder * hold)
    save(assets / "effects.wav", others * louder * hold)
    whole.unlink()
    return loud, peak


if __name__ == "__main__":
    root = Path(__file__).resolve().parents[2] / "work" / "video"
    print("%.1f LUFS, crête %.1f dBTP" % write(root / "game", root / "film" / "assets"))
