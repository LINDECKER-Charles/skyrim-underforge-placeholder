"""The picture track of the film: the computed pictures in order, with what costs no computing.

A held picture is enlarged slowly, the last one goes dark and blurred under the end card, and the corners are a little
darker everywhere. Each picture is finished in floating point, then dithered: dark walls show bands otherwise.
"""
import subprocess
from concurrent.futures import ThreadPoolExecutor
from itertools import batched
from os import cpu_count

import numpy as np
from PIL import Image, ImageFilter

import film
import toolkit

WIDTH, HEIGHT = film.SIZE
SUFFIXES = (".png", ".jpg")


def smooth(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def vignette():
    x, y = np.meshgrid(np.linspace(-1, 1, WIDTH), np.linspace(-1, 1, HEIGHT))
    return (1 - 0.3 * np.clip((x * x + y * y) / 2, 0, 1) ** 1.4).astype(np.float32)[..., None]


SHADE = vignette()


def enlarged(image, scale):
    """Around the middle, to a fraction of a pixel: a slow move would tremble otherwise."""
    if scale == 1:
        return image
    left, top = WIDTH / 2 * (1 - 1 / scale), HEIGHT / 2 * (1 - 1 / scale)
    return image.transform(film.SIZE, Image.Transform.AFFINE, (1 / scale, 0, left, 0, 1 / scale, top), Image.Resampling.BICUBIC)


def number(frame):
    """The computed picture that a picture of the film shows."""
    shot, second = film.shot_at(frame)
    return shot.first + round(second * film.FPS)


def finished(frame, file):
    with Image.open(file) as source:
        image = source.convert("RGB")
    if image.size != film.SIZE:
        image = image.resize(film.SIZE, Image.Resampling.BICUBIC)
    shot, _ = film.shot_at(frame)
    since, light = frame - shot.first - shot.drawn + 1, 1.0
    if frame >= shot.first + shot.count:  # the end card
        card = (frame - shot.first - shot.count + 1) / film.FPS
        image = enlarged(image, 1 + 0.03 * smooth(card / 5)).filter(ImageFilter.GaussianBlur(12 * smooth(card / 0.8)))
        light = 1 - 0.68 * smooth(card / 0.8)
    elif since > 0:
        image = enlarged(image, 1 + (film.PUSH - 1) * smooth(since / (shot.count - shot.drawn)))
    grain = np.random.default_rng(frame).random((2, HEIGHT, WIDTH, 1), np.float32)
    whole = np.asarray(image, np.float32) * SHADE * light + grain[0] - grain[1]
    return np.clip(whole + 0.5, 0, 255).astype(np.uint8).tobytes()


def files(folder, gaps=False):
    """The file of each picture of the film. With gaps, a missing one is replaced by the one before it."""
    there = {int(f.stem): f for f in folder.iterdir() if f.suffix in SUFFIXES and f.stem.isdigit()}
    wanted = [number(n) for n in range(round(film.LENGTH * film.FPS))]
    missing = sorted({n for n in wanted if n not in there})
    if missing and not gaps:
        raise SystemExit(f"il manque {len(missing)} images dans {folder}, la première est {missing[0]:04d}")
    return [there[n] if n in there else there[max(k for k in there if k <= n)] for n in wanted]


def write(folder, target, gaps=False):
    partial = target.with_name(f"partial-{target.name}")
    encoder = subprocess.Popen(
        [toolkit.ffmpeg(), *toolkit.QUIET, "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{WIDTH}x{HEIGHT}", "-r", str(film.FPS), "-i", "pipe:0",
         "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p", "-c:v", "libx264", "-preset", "medium", "-crf", "8", "-g", "15",
         "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-movflags", "+faststart", str(partial)], stdin=subprocess.PIPE)
    workers = max(2, min(12, (cpu_count() or 4) - 4))
    with ThreadPoolExecutor(workers) as pool:
        for some in batched(enumerate(files(folder, gaps)), workers * 2):
            for picture in pool.map(lambda job: finished(*job), some):
                encoder.stdin.write(picture)
    encoder.stdin.close()
    if encoder.wait():
        raise SystemExit("ffmpeg a refusé les images")
    partial.replace(target)


def dark(target):
    """A dark track of the same length, for the check of the page: no picture is needed."""
    toolkit.run("-f", "lavfi", "-i", f"color=0x101214:s={WIDTH}x{HEIGHT}:r={film.FPS}:d={film.LENGTH}", "-pix_fmt", "yuv420p", "-c:v", "libx264", "-g", "15", target)
