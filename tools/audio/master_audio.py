#!/usr/bin/env python3
"""Masters the shipped resources/audio/**/*.ogg in place (docs/technical/audio.md, "Mastering").

The original packs are not in the repo, so this works on the shipped files themselves. NVorbis/ffmpeg decode to float,
so overs above 0 dBFS in the encoded music are still present and are recovered by the gain change.

Per file:
  * music loops: 20 Hz high-pass, gain to the loudness target (-18 LUFS, combat/boss -17), a look-ahead peak limiter
    holding true peak at or under -1.5 dBTP, and the sample step at the wrap smoothed over 5 ms. Files not in LOOP_READY also get trailing silence trimmed and an equal-power
    seam crossfade so the loop restarts cleanly. Re-encoded stereo 44.1 kHz at 112 kbps.
  * ambience and SFX loops: 30 Hz high-pass (DC), category EQ applied circularly so the seam stays continuous, loudness
    target, peak ceiling.
  * one-shot SFX: mean removal and 30 Hz high-pass (DC), category EQ (low-pass on hissy noise, 3.5 kHz dip on shrill tones),
    1 ms fade-in, 8 ms raised-cosine fade-out, loudness set by category (at most +6 dB of boost), true-peak ceiling
    -3 dBTP.
  * derived variants (VARIANTS) for single-file cues that repeat a lot: pitch-shifted and re-filtered copies.

Every written file is tagged CARBON_MASTERED=1; tagged files are skipped, so re-running is a no-op.
Usage: python3 tools/audio/master_audio.py [--force]. Requires numpy, scipy and ffmpeg (libvorbis).
"""
import argparse
import glob
import json
import os
import re
import subprocess

import numpy as np
from scipy.signal import butter, resample_poly, sosfilt

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "resources", "audio"))
TAG = "CARBON_MASTERED"

MUSIC_LUFS = -18.0
MUSIC_LOUD_LUFS = -17.0
MUSIC_LOUD = ("music/combat.ogg", "music/boss.ogg")
MUSIC_TP = -1.5
ENCODE_HEADROOM = 0.3  # lossy encoding lifts peaks a little above what the limiter saw
# Already loop seamlessly as build_audio_assets.py writes them (authored loops, or crossfaded there at a matching point).
# A second crossfade would cut 150 ms out of the bar, so only the other music files get one.
LOOP_READY = tuple(f"music/{name}.ogg" for name in (
    "menu", "town", "temperate_day", "temperate_night", "arid_day", "arid_night", "cold_day", "cold_night", "volcanic",
    "calm_night", "combat", "boss", "underworld",
    "underworld_thin"))
SFX_TP = -3.0
SEAM_SECONDS = 0.15
MAX_BOOST_DB = 6.0  # one-shots that were deliberately quiet (soft landings) are not pushed up to the category level

# Loop targets (integrated LUFS). Spatial loops sit lower than the beds.
LOOP_LUFS = {"ambience/": -21.0, "sfx/world/rain_loop.ogg": -21.0, "sfx/world/campfire_loop.ogg": -24.0, "sfx/systems/furnace_loop.ogg": -22.0, "sfx/world/lava_loop.ogg": -22.0,
    "sfx/world/dread_layer.ogg": -26.0, "sfx/world/shaft_wind_loop.ogg": -23.0}

# One-shot targets: loudest 100 ms RMS window, dBFS. First match wins.
ONE_SHOT_TARGETS = [
    (r"sfx/world/dread_hidden", -20.0),
    (r"sfx/world/dread_", -18.0),  # under every blow, which sit at -11
    (r"sfx/world/(step_|hoof_)", -15.0),
    (r"sfx/world/(wing_|boat_)", -16.0),
    (r"sfx/world/(farm_|mount_|firework_rise)", -13.0),
    (r"sfx/world/firework_burst", -11.0),
    (r"sfx/systems/(craft|smelt)_done", -14.0),
    (r"sfx/world/(swim|splash|land|jump)", -14.0),
    (r"sfx/ui/", -14.0),
    (r"sfx/combat/(hit|crit|monster_hurt|punch|player_hurt)", -11.0),
    (r"sfx/combat/(swing|bow|staff|projectile)", -14.0),
    (r"sfx/world/(loot|harvest|build|door)", -13.0),
    (r".", -12.0),
]

# EQ per file (first match wins): ("lp", hz) low-pass; ("dip", hz, db) 3.5 kHz-type peaking cut.
EQ = [
    (r"sfx/world/(step_|harvest_pick|splash|swim)", [("lp", 6500)]),
    (r"sfx/systems/eat", [("lp", 6000)]),
    (r"sfx/combat/(projectile_launch|swing_)", [("lp", 7000)]),
    (r"sfx/combat/skill_fire", [("lp", 7000)]),
    (r"sfx/world/rain_loop", [("lp", 5000)]),
    (r"sfx/world/(loot_gold|loot_diamond|land_2)|sfx/ui/hover|sfx/combat/skill_nature|sfx/systems/portal", [("dip", 3500, -5.0), ("lp", 9000)]),
    (r"ambience/(forest_day|jungle|plains_day)", [("dip", 3500, -6.0)]),
    (r"ambience/(plains_night|forest_night)", [("dip", 4000, -4.0)]),
]

# Derived variants: new file <- (source, pitch ratio, low-pass Hz).
VARIANTS = {
    "sfx/world/loot_item_2.ogg": ("sfx/world/loot_item.ogg", 0.94, 8000),
    "sfx/world/loot_item_3.ogg": ("sfx/world/loot_item.ogg", 1.06, 7000),
    "sfx/world/door_open_2.ogg": ("sfx/world/door_open.ogg", 0.9, 6000),
    "sfx/world/door_close_2.ogg": ("sfx/world/door_close.ogg", 0.9, 6000),
    "sfx/ui/click_2.ogg": ("sfx/ui/click.ogg", 1.05, 8000),
    "sfx/ui/click_3.ogg": ("sfx/ui/click.ogg", 0.95, 8000),
}


def probe(path):
    out = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=sample_rate,channels:format_tags:stream_tags", "-of", "json", path],
                         capture_output=True, text=True, check=True).stdout
    j = json.loads(out)
    s = j["streams"][0]
    tags = {k.upper(): v for k, v in {**j.get("format", {}).get("tags", {}), **s.get("tags", {})}.items()}
    return int(s["sample_rate"]), int(s["channels"]), tags.get(TAG) == "1"


def decode(path, channels):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).astype(np.float64).reshape(-1, channels)


def encode(x, path, sr, music, mastered=True):
    pcm = np.clip(x, -1.0, 1.0).astype("<f4")
    channels = x.shape[1]
    q = ["-b:a", "112k"] if music else ["-q:a", "4"]
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "f32le", "-ar", str(sr), "-ac", str(channels), "-i", "-",
                    "-c:a", "libvorbis", *q, *(["-metadata", f"{TAG}=1"] if mastered else []), path], input=pcm.tobytes(), check=True)


def lufs(x, sr):
    """Integrated loudness via ffmpeg ebur128 (None when the clip is under 400 ms)."""
    if len(x) < 0.45 * sr:
        return None
    pcm = x.astype("<f4").tobytes()
    err = subprocess.run(["ffmpeg", "-hide_banner", "-f", "f32le", "-ar", str(sr), "-ac", str(x.shape[1]), "-i", "-",
                          "-af", "ebur128", "-f", "null", "-"], input=pcm, capture_output=True).stderr.decode()
    m = re.findall(r"I:\s+(-?[\d.]+) LUFS", err)
    return float(m[-1]) if m else None


def true_peak_db(x):
    up = resample_poly(x, 4, 1, axis=0)
    return 20 * np.log10(np.max(np.abs(up)) + 1e-12)


def short_rms_db(x, sr):
    mono = x.mean(axis=1)
    w = max(1, int(0.1 * sr))
    if len(mono) <= w:
        return 10 * np.log10(np.mean(mono ** 2) + 1e-12)
    c = np.cumsum(np.concatenate([[0.0], mono ** 2]))
    return 10 * np.log10(np.max((c[w:] - c[:-w]) / w) + 1e-12)


def peaking(f0, db, sr, q=1.0):
    a = 10 ** (db / 40)
    w = 2 * np.pi * f0 / sr
    al = np.sin(w) / (2 * q)
    b = np.array([1 + al * a, -2 * np.cos(w), 1 - al * a])
    d = np.array([1 + al / a, -2 * np.cos(w), 1 - al / a])
    return np.concatenate([b / d[0], d / d[0]])[None, :]


def eq_chain(rel, sr, hp):
    sos = [butter(2, hp, "highpass", fs=sr, output="sos")]
    for pattern, ops in EQ:
        if re.search(pattern, rel):
            for op in ops:
                if op[0] == "lp" and op[1] < sr / 2:
                    sos.append(butter(4, op[1], "lowpass", fs=sr, output="sos"))
                elif op[0] == "dip":
                    sos.append(peaking(op[1], op[2], sr))
            break
    return np.concatenate(sos)


def apply_eq(x, sos, circular):
    if not circular:
        return sosfilt(sos, x, axis=0)
    n = len(x)
    y = sosfilt(sos, np.concatenate([x, x, x]), axis=0)
    return y[n:2 * n]


def limit(x, ceiling_db, sr):
    """Look-ahead peak limiter (5 ms attack, 120 ms release) on the 4x-oversampled peak envelope."""
    ceiling = 10 ** (ceiling_db / 20)
    peak = np.abs(resample_poly(x, 4, 1, axis=0)).max(axis=1).reshape(-1, 4).max(axis=1)[:len(x)]
    need = np.minimum(1.0, ceiling / np.maximum(peak, 1e-9))
    if need.min() >= 1.0:
        return x
    look = int(0.005 * sr)
    # Hold the minimum over the look-ahead window, then smooth the release.
    held = np.array([need[max(0, i - look):i + look + 1].min() for i in range(len(need))]) if len(need) < 20000 else _sliding_min(need, look)
    rel = np.exp(-1.0 / (0.12 * sr))
    g = np.empty_like(held)
    acc = 1.0
    for i, v in enumerate(held):
        acc = v if v < acc else v + (acc - v) * rel
        g[i] = acc
    return x * g[:, None]


def _sliding_min(v, r):
    from scipy.ndimage import minimum_filter1d
    return minimum_filter1d(v, size=2 * r + 1, mode="nearest")


def fit_gain(x, sr, target, measure, ceiling):
    y = x * 10 ** ((target - measure(x)) / 20)
    for _ in range(3):
        y = limit(y, ceiling - 0.3, sr)
        m = measure(y)
        if abs(m - target) < 0.3:
            break
        y = y * 10 ** ((target - m) / 20)
    return limit(y, ceiling - 0.3, sr)


def music_seam(x, sr):
    level = np.abs(x).max(axis=1)
    loud = np.nonzero(level > 10 ** (-60 / 20))[0]
    if len(loud):
        x = x[:loud[-1] + 1]
    f = min(int(SEAM_SECONDS * sr), len(x) // 4)
    t = np.linspace(0, np.pi / 2, f)[:, None]
    y = x[:-f].copy()
    y[:f] = x[-f:] * np.cos(t) + x[:f] * np.sin(t)
    return y


def close_seam(x, sr):
    """Spreads the sample step between the last and the first frame over 5 ms on each side, so the wrap does not click."""
    n = int(0.005 * sr)
    half = (x[0] - x[-1]) / 2
    ramp = np.linspace(0, 1, n)[:, None]
    x = x.copy()
    x[-n:] += half * ramp
    x[:n] -= half * ramp[::-1]
    return x


def fades(x, sr):
    fi = int(0.001 * sr)
    fo = min(int(0.008 * sr), len(x) // 2)
    x = x.copy()
    x[:fi] *= np.linspace(0, 1, fi)[:, None]
    x[-fo:] *= (0.5 + 0.5 * np.cos(np.linspace(0, np.pi, fo)))[:, None]
    return x


def first(rules, rel):
    for pattern, value in rules:
        if re.search(pattern, rel):
            return value
    return None


def master(rel, x, sr):
    if rel.startswith("music/") and x.shape[1] == 2:
        x = apply_eq(x, butter(2, 20, "highpass", fs=sr, output="sos"), circular=True)
        if rel not in LOOP_READY:
            x = music_seam(x, sr)
        target = MUSIC_LOUD_LUFS if rel in MUSIC_LOUD else MUSIC_LUFS
        y = fit_gain(x, sr, target, lambda y: lufs(y, sr), MUSIC_TP - ENCODE_HEADROOM)
        return close_seam(y, sr), True
    if not rel.startswith("music/"):
        x = x - x.mean(axis=0)
    loop_target = next((v for k, v in LOOP_LUFS.items() if rel.startswith(k)), None)
    x = apply_eq(x, eq_chain(rel, sr, 30), circular=loop_target is not None)
    if loop_target is not None:
        return fit_gain(x, sr, loop_target, lambda y: lufs(y, sr), SFX_TP), False
    x = fades(x, sr)
    target = first(ONE_SHOT_TARGETS, rel)
    y = x * 10 ** (min(MAX_BOOST_DB, target - short_rms_db(x, sr)) / 20)
    tp = true_peak_db(y)
    if tp > SFX_TP - 0.3:
        y *= 10 ** ((SFX_TP - 0.3 - tp) / 20)
    return y, False


def variant(src, ratio, lowpass, sr):
    up, down = int(round(1000 / ratio)), 1000
    y = resample_poly(src, up, down, axis=0)
    return sosfilt(butter(4, lowpass, "lowpass", fs=sr, output="sos"), y, axis=0)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--force", action="store_true", help="re-master files already tagged")
    args = ap.parse_args()
    for dst, (src, ratio, lp) in VARIANTS.items():
        path = os.path.join(ROOT, dst)
        if os.path.exists(path) and not args.force:
            continue
        sr, ch, _ = probe(os.path.join(ROOT, src))
        x = variant(decode(os.path.join(ROOT, src), ch), ratio, lp, sr)
        encode(x, path, sr, False, mastered=False)  # mastered below like any other file
    for path in sorted(glob.glob(os.path.join(ROOT, "**", "*.ogg"), recursive=True)):
        rel = os.path.relpath(path, ROOT).replace(os.sep, "/")
        sr, ch, done = probe(path)
        if done and not args.force:
            continue
        y, music = master(rel, decode(path, ch), sr)
        encode(y, path, sr, music)
        print(f"mastered {rel}")


if __name__ == "__main__":
    main()
