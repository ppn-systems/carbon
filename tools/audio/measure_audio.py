#!/usr/bin/env python3
"""Measures shipped audio, so that a sound can be judged by numbers where nobody can listen.

Usage:
  python3 tools/audio/measure_audio.py                 every resources/audio/**/*.ogg
  python3 tools/audio/measure_audio.py <file>...       these files (paths as given, or under resources/audio)

Prints one row a file, as a Markdown table:
  seconds   length of the decoded file
  peak      highest sample, dBFS
  loudest   RMS of the loudest 100 ms, dBFS (what master_audio.py aims a one-shot at)
  centre    centre of the spectrum: the mean frequency weighted by power, Hz
  first     the first sample's size, and `last` the last one's; a step at either end clicks
  mean      mean of all samples (a DC offset)
  full      samples at full scale

Requires numpy, scipy and ffmpeg.
"""
import glob
import json
import os
import subprocess
import sys

import numpy as np
from scipy.signal import welch

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "resources", "audio"))
FULL_SCALE = 0.999
WINDOW_SECONDS = 0.1


def decode(path):
    """The samples mixed to mono as floats, and their rate."""
    probe = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=sample_rate", "-of", "json", path],
                           capture_output=True, text=True, check=True).stdout
    rate = int(json.loads(probe)["streams"][0]["sample_rate"])
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "f32le", "-ac", "1", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).astype(np.float64), rate


def decibels(power):
    return 10 * np.log10(power + 1e-12)


def loudest_window(x, rate):
    size = min(len(x), int(WINDOW_SECONDS * rate))
    total = np.concatenate([[0.0], np.cumsum(x ** 2)])
    return decibels(np.max(total[size:] - total[:-size]) / size)


def spectrum_centre(x, rate):
    frequencies, power = welch(x, rate, nperseg=min(4096, len(x)))
    return float(np.sum(frequencies * power) / (np.sum(power) + 1e-20))


def measure(path):
    x, rate = decode(path)
    return {
        "seconds": len(x) / rate,
        "peak": decibels(np.max(np.abs(x)) ** 2),
        "loudest": loudest_window(x, rate),
        "centre": spectrum_centre(x, rate),
        "first": abs(x[0]),
        "last": abs(x[-1]),
        "mean": float(np.mean(x)),
        "full": int(np.sum(np.abs(x) >= FULL_SCALE)),
    }


def resolve(name):
    return name if os.path.exists(name) else os.path.join(ROOT, name)


def main(names):
    paths = [resolve(name) for name in names] or sorted(glob.glob(os.path.join(ROOT, "**", "*.ogg"), recursive=True))
    print("| file | seconds | peak | loudest | centre | first | last | mean | full |")
    print("| :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |")
    for path in paths:
        m = measure(path)
        name = os.path.relpath(os.path.abspath(path), ROOT).replace(os.sep, "/")
        print(f"| {name} | {m['seconds']:.2f} | {m['peak']:.1f} | {m['loudest']:.1f} | {m['centre']:.0f} "
              f"| {m['first']:.3f} | {m['last']:.3f} | {m['mean']:.4f} | {m['full']} |")


if __name__ == "__main__":
    main(sys.argv[1:])
