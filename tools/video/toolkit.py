"""Where the programs of the film are, and what they are asked."""
import os
import re
import shutil
import subprocess
from pathlib import Path

HOME = Path(os.environ.get("AVT_HOME") or Path(os.environ["LOCALAPPDATA"]) / "AIVideoToolkit")
QUIET = ["-nostdin", "-hide_banner", "-loglevel", "error", "-y"]


def ffmpeg():
    found = shutil.which("ffmpeg") or next(map(str, HOME.glob("tools/ffmpeg-*/*/bin/ffmpeg.exe")), None)
    if not found:
        raise SystemExit("ffmpeg introuvable : le mettre dans le PATH, ou indiquer AVT_HOME")
    return found


def run(*arguments, data=None, **options):
    """Runs ffmpeg. The data, if any, is what it reads from pipe:0."""
    source = {"stdin": subprocess.DEVNULL} if data is None else {"input": data}
    return subprocess.run([ffmpeg(), *QUIET, *map(str, arguments)], check=True, **source, **options)


def loudness(file):
    """Integrated loudness (LUFS) and true peak (dBTP) of a sound."""
    told = subprocess.run([ffmpeg(), "-nostdin", "-hide_banner", "-i", str(file), "-af", "ebur128=peak=true", "-f", "null", "-"],
                          check=True, stdin=subprocess.DEVNULL, capture_output=True, text=True).stderr
    summary = told[told.rindex("Summary:"):]
    return tuple(float(re.search(rf"{word}:\s+(-?[\d.]+|-inf)", summary)[1]) for word in ("I", "Peak"))
