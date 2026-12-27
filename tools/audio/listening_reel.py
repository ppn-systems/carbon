#!/usr/bin/env python3
"""Writes the listening sheet of the sounds of prompt 337, for a person to judge by ear.

Usage:
  python3 tools/audio/listening_reel.py [out.ogg]     default docs/audio/337-acts-one-can-hear.ogg

First each new sound twice at its table volume, then four scenes over the music at the shipped levels: a field, a
festival, a street with five passers, a ride and a row. Volumes, reach and pan follow the engine (the default sliders,
VolumeMath and SpatialPanner) and audio.json; the sheet is one mono file, so pan is not heard in it. It prints what
stands at which second.

Requires numpy, scipy and ffmpeg.
"""
import json
import os
import subprocess
import sys

import numpy as np

from measure_audio import ROOT, decode

RATE = 22050
OUT = os.path.join(ROOT, "..", "..", "docs", "audio", "337-acts-one-can-hear.ogg")
# The default sliders (master 100, music 70, effects 80) on the engine's curve.
MIN_DECIBELS = -48.0
REFERENCE_DISTANCE = 96.0

NEW_CUES = [
    "farm_till", "farm_sow", "farm_pour", "dig_spade", "firework_rise", "firework_burst", "craft_done", "smelt_done",
    "mount_call", "hoof_soft", "hoof_hard", "step_heavy", "wing_beat", "boat_wash",
]


def slider(percent):
    return 10 ** (MIN_DECIBELS * (1 - (percent - 1) / 99) / 20)


def resample(x, rate, ratio=1.0):
    length = int(len(x) * RATE / (rate * ratio))
    return np.interp(np.arange(length) * rate * ratio / RATE, np.arange(len(x)), x)


class Reel:
    def __init__(self):
        with open(os.path.join(ROOT, "audio.json"), encoding="utf-8") as catalog:
            self.cues = {cue["id"]: cue for cue in json.load(catalog)["cues"]}
        self.samples = np.zeros(RATE * 90)
        self.takes = {}
        self.played = {}
        self.end = 0.0

    def clip(self, file, pitch=1.0):
        if file not in self.takes:
            self.takes[file] = decode(os.path.join(ROOT, file))
        x, rate = self.takes[file]
        return resample(x, rate, pitch)

    def put(self, at, x, gain):
        start = int(at * RATE)
        x = x[: len(self.samples) - start]
        self.samples[start:start + len(x)] += x * gain
        self.end = max(self.end, at + len(x) / RATE)

    def play(self, at, cue_id, distance=0.0):
        """One sound of a cue, its takes in turn, as loud as the engine plays it this far from the listener."""
        cue = self.cues[cue_id]
        gain = cue["volume"] * slider(80)
        if cue.get("spatial") and distance > REFERENCE_DISTANCE:
            t = 1 - (distance - REFERENCE_DISTANCE) / (cue["maxDistance"] - REFERENCE_DISTANCE)
            gain *= max(0.0, t) ** 2
        turn = self.played.get(cue_id, 0)
        self.played[cue_id] = turn + 1
        pitch = (cue["pitchMin"] + cue["pitchMax"]) / 2
        self.put(at, self.clip(cue["files"][turn % len(cue["files"])], pitch), gain)

    def music(self, at, cue_id, seconds):
        cue = self.cues[cue_id]
        bed = self.clip(cue["files"][0])[: int(seconds * RATE)].copy()
        fade = int(RATE / 2)
        bed[:fade] *= np.linspace(0, 1, fade)
        bed[-fade:] *= np.linspace(1, 0, fade)
        self.put(at, bed, cue["volume"] * slider(70))


def each_new_sound(reel):
    at = 0.3
    for name in NEW_CUES:
        print(f"{at:5.1f} s  {name}, twice")
        for _ in range(2):
            reel.play(at, name)
            at += max(0.45, len(reel.clip(reel.cues[name]["files"][0])) / RATE + 0.2)
        at += 0.3
    return at


def field(reel, at):
    print(f"{at:5.1f} s  a field: the hero hoes twice, sows, pours and digs; another hoes and sows nearby")
    reel.music(at, "music_temperate_day", 10)
    for when, cue, distance in [
        (0.6, "farm_till", 0), (1.6, "farm_till", 0), (2.2, "farm_till_other", 200), (2.8, "farm_sow", 0),
        (3.6, "farm_sow", 0), (4.0, "farm_sow_other", 200), (4.8, "farm_pour", 0), (6.4, "dig_spade", 0),
        (7.2, "dig_spade", 0), (8.0, "dig_spade", 0), (8.8, "dig_spade", 0),
    ]:
        reel.play(at + when, cue, distance)
    return at + 10.3


def festival(reel, at):
    print(f"{at:5.1f} s  a festival: five fireworks rise and burst, near and far")
    reel.music(at, "music_town", 10)
    for when, distance in [(0.5, 120), (2.0, 320), (3.6, 80), (4.4, 500), (6.8, 200)]:
        reel.play(at + when, "firework_rise", distance)
        reel.play(at + when + 0.7, "firework_burst", distance)
    return at + 10.3


def street(reel, at):
    print(f"{at:5.1f} s  a street: the hero and five passers (two on stone, one on horseback, a heavy one, a flier)")
    reel.music(at, "music_town", 12)
    walkers = [
        # cue, units a second, units between sounds, units to the side of the street, where it starts
        ("step_stone", 180, 68, None, 0), ("step_stone_other", 120, 68, 90, -500), ("step_wood_other", 110, 68, 160, 420),
        ("hoof_hard_other", 290, 81, 60, -1400), ("step_heavy", 90, 110, 130, 350), ("wing_beat", 200, 90, 110, -900),
    ]
    sounds = []
    for cue, pace, stride, aside, start in walkers:
        way = stride / 2
        while way / pace < 11.5:
            distance = 0 if aside is None else float(np.hypot(start + (way if start < 0 else -way), aside))
            reach = reel.cues[cue].get("maxDistance", 1e9)
            if distance < min(reach, 560):
                sounds.append((way / pace + 0.3, cue, distance))
            way += stride
    for when, cue, distance in sorted(sounds):
        reel.play(at + when, cue, distance)
    return at + 12.3


def ride_and_row(reel, at):
    print(f"{at:5.1f} s  a ride: the horse is called, soft ground then stone")
    print(f"{at + 6.5:5.1f} s  a row: the hero's boat, another's beside it")
    reel.music(at, "music_temperate_day", 13)
    reel.play(at + 0.4, "mount_call")
    for i in range(16):
        reel.play(at + 1.3 + i * 0.28, "hoof_soft" if i < 8 else "hoof_hard")
    for i in range(6):
        reel.play(at + 6.6 + i * 0.95, "boat_wash")
        reel.play(at + 7.0 + i * 0.95, "boat_wash_other", 220)
    return at + 13.0


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    reel = Reel()
    at = each_new_sound(reel)
    for scene in (field, festival, street, ride_and_row):
        at = scene(reel, at)
    x = reel.samples[: int(reel.end * RATE)]
    print(f"{len(x) / RATE:5.1f} s  end; peak {20 * np.log10(np.max(np.abs(x))):.1f} dBFS")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-",
                    "-c:a", "libvorbis", "-qscale:a", "2", "-map_metadata", "-1", "-flags:a", "+bitexact", "-fflags", "+bitexact", out],
                   input=np.clip(x, -1, 1).astype(np.float32).tobytes(), check=True)
    print(f"{os.path.getsize(out)} bytes")


if __name__ == "__main__":
    main()
