#!/usr/bin/env python3
"""Builds resources/audio/{sfx,ambience,music}/*.ogg and ATTRIBUTION.txt (ADR-057).

Sources:
  * The Juhani Junkala CC0 sound effect pack from OpenGameArt (downloaded separately, path passed on the command line).
  * One CC0 music track per cue from OpenGameArt (see MUSIC below), downloaded into one folder.
  * Procedural sounds synthesized here (numpy), released by Carbon under CC0.

Usage:
  python3 tools/audio/build_audio_assets.py --synthesized [--force <path under resources/audio>]
      Builds, without any download, the sounds that have a seed of their own, and only those that are missing
      (--force builds one of them again), and puts their lines in place in ATTRIBUTION.txt.
  python3 tools/audio/build_audio_assets.py --sfx-pack <dir of "The Essential Retro ... By Juhani Junkala">
      --music <folder holding every MUSIC source file, under the name on its page; unpack the archives into it>
Run tools/audio/master_audio.py afterwards. Requires numpy and ffmpeg (libvorbis).
"""
import argparse
import os
import subprocess
import tempfile
import wave

import numpy as np

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "resources", "audio")
SR = 44100
AMB_SR = 22050

SFX_PACK_URL = "https://opengameart.org/content/512-sound-effects-8-bit-style"
CC0 = "CC0 1.0 (https://creativecommons.org/publicdomain/zero/1.0/)"

rng = np.random.default_rng(57)

# --------------------------------------------------------------------------- synthesis helpers


def noise(n):
    return rng.uniform(-1.0, 1.0, n)


def onepole_lowpass(x, cutoff, sr=SR):
    a = np.exp(-2.0 * np.pi * cutoff / sr)
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc = (1 - a) * v + a * acc
        y[i] = acc
    return y


def highpass(x, cutoff, sr=SR):
    return x - onepole_lowpass(x, cutoff, sr)


def bandpass(x, lo, hi, sr=SR):
    return onepole_lowpass(highpass(x, lo, sr), hi, sr)


def env(n, attack, decay, sr=SR):
    t = np.arange(n) / sr
    a = np.clip(t / max(attack, 1e-4), 0, 1)
    return a * np.exp(-t / max(decay, 1e-4))


def norm(x, peak=0.8):
    m = np.max(np.abs(x)) or 1.0
    return x / m * peak


def seconds(s, sr=SR):
    return int(s * sr)


def footstep(lo, hi, decay, crunch=0.0, thump=0.0, wet=False):
    n = seconds(0.22)
    x = bandpass(noise(n), lo, hi) * env(n, 0.004, decay)
    if crunch:
        grains = np.zeros(n)
        for _ in range(int(40 * crunch)):
            p = rng.integers(0, n // 2)
            grains[p:p + 30] += rng.uniform(-1, 1) * np.exp(-np.arange(min(30, n - p)) / 6)
        x += highpass(grains, 2500) * crunch
    if thump:
        t = np.arange(n) / SR
        x += np.sin(2 * np.pi * 90 * t) * env(n, 0.002, 0.03) * thump
    if wet:
        t = np.arange(n) / SR
        f = 500 + 900 * t / 0.22
        x += np.sin(2 * np.pi * np.cumsum(f) / SR) * env(n, 0.01, 0.05) * 0.4
    return norm(x, 0.7)


def chop():
    n = seconds(0.35)
    t = np.arange(n) / SR
    body = np.sin(2 * np.pi * (140 + rng.uniform(-15, 15)) * t) * env(n, 0.001, 0.07)
    crack = bandpass(noise(n), 800, 4000) * env(n, 0.001, 0.03)
    return norm(body * 0.9 + crack * 0.8)


def clink():
    n = seconds(0.5)
    t = np.arange(n) / SR
    base = rng.uniform(1700, 2300)
    tone = sum(np.sin(2 * np.pi * base * r * t) / (i + 1) for i, r in enumerate((1.0, 2.76, 5.4)))
    hit = highpass(noise(n), 1500) * env(n, 0.0005, 0.01)
    return norm(tone * env(n, 0.001, 0.09) + hit * 0.7)


def rustle():
    n = seconds(0.4)
    x = bandpass(noise(n), 1500, 7000) * env(n, 0.03, 0.12)
    am = 0.6 + 0.4 * np.sin(2 * np.pi * 23 * np.arange(n) / SR)
    return norm(x * am, 0.6)


def anvil(pitch=1.0, decay=0.6):
    n = seconds(decay * 1.6)
    t = np.arange(n) / SR
    f = 880 * pitch
    tone = sum(np.sin(2 * np.pi * f * r * t) * np.exp(-t / (decay / (1 + i))) for i, r in enumerate((1.0, 2.41, 3.93, 5.6)))
    hit = highpass(noise(n), 2000) * env(n, 0.0005, 0.008)
    return norm(tone + hit)


def dull_clank():
    n = seconds(0.35)
    t = np.arange(n) / SR
    tone = sum(np.sin(2 * np.pi * 210 * r * t) for r in (1.0, 1.7, 2.9)) * env(n, 0.001, 0.06)
    return norm(onepole_lowpass(tone + noise(n) * env(n, 0.001, 0.02), 1800))


def whoosh(length=0.28, lo=300, hi=2500):
    n = seconds(length)
    t = np.arange(n) / n
    shape = np.sin(np.pi * t) ** 2
    x = bandpass(noise(n), lo, hi) * shape
    return norm(x, 0.6)


def twang():
    n = seconds(0.45)
    period = int(SR / 180)
    buf = noise(period)
    out = np.empty(n)
    for i in range(n):
        v = buf[i % period]
        out[i] = v
        buf[i % period] = 0.5 * (v + buf[(i + 1) % period]) * 0.996
    return norm(out * env(n, 0.001, 0.15) + whoosh(0.45, 600, 3000) * 0.4)


def splash(size=1.0):
    n = seconds(0.6 * size)
    x = bandpass(noise(n), 400, 6000) * env(n, 0.005, 0.18 * size)
    bub = np.zeros(n)
    t = np.arange(n) / SR
    for _ in range(int(10 * size)):
        p = rng.integers(0, n // 2)
        f = rng.uniform(500, 1400)
        m = min(n - p, seconds(0.05))
        tt = t[:m]
        bub[p:p + m] += np.sin(2 * np.pi * (f + 3000 * tt) * tt) * np.exp(-tt / 0.015)
    return norm(x + bub * 0.5)


def swim_stroke():
    return norm(splash(0.6) * 0.6 + whoosh(0.36, 200, 1200) * 0.4, 0.6)


def munch():
    n = seconds(0.45)
    x = np.zeros(n)
    for k in range(3):
        p = seconds(0.13 * k)
        m = seconds(0.1)
        x[p:p + m] += bandpass(noise(m), 900, 5000) * env(m, 0.003, 0.03)
    return norm(x, 0.6)


def gulp():
    n = seconds(0.5)
    t = np.arange(n) / SR
    x = np.zeros(n)
    for k in range(2):
        p = seconds(0.2 * k)
        m = seconds(0.12)
        tt = t[:m]
        x[p:p + m] += np.sin(2 * np.pi * (220 + 600 * tt) * tt) * np.exp(-tt / 0.04)
    return norm(onepole_lowpass(x, 1500), 0.6)


def knock():
    n = seconds(0.25)
    t = np.arange(n) / SR
    return norm(np.sin(2 * np.pi * 180 * t) * env(n, 0.001, 0.04) + bandpass(noise(n), 500, 2500) * env(n, 0.001, 0.02) * 0.6)


def seamless(x, sr, fade=1.0):
    """Crossfades the tail into the head so the loop has no click."""
    f = int(fade * sr)
    head, body, tail = x[:f], x[f:-f], x[-f:]
    ramp = np.linspace(0, 1, f)
    return np.concatenate([body, tail * (1 - ramp) + head * ramp])


def wind(n, sr, strength=1.0, howl=False):
    base = onepole_lowpass(noise(n), 500 if not howl else 900, sr)
    t = np.arange(n) / sr
    lfo = 0.55 + 0.45 * np.sin(2 * np.pi * 0.11 * t + rng.uniform(0, 6)) * np.sin(2 * np.pi * 0.047 * t)
    x = base * lfo
    if howl:
        x += np.sin(2 * np.pi * (380 + 60 * np.sin(2 * np.pi * 0.08 * t)) * t) * 0.05 * lfo
    return x * strength


def chirps(n, sr, rate, f_lo, f_hi, length=0.08):
    x = np.zeros(n)
    count = int(rate * n / sr)
    for _ in range(count):
        p = rng.integers(0, n - seconds(0.4, sr))
        m = seconds(length * rng.uniform(0.6, 1.4), sr)
        t = np.arange(m) / sr
        f0 = rng.uniform(f_lo, f_hi)
        sweep = f0 * (1 + 0.35 * np.sin(2 * np.pi * rng.uniform(8, 25) * t))
        x[p:p + m] += np.sin(2 * np.pi * np.cumsum(sweep) / sr) * np.sin(np.pi * t / t[-1]) * rng.uniform(0.2, 0.6)
    return x


def crickets(n, sr):
    t = np.arange(n) / sr
    carrier = np.sin(2 * np.pi * 4400 * t)
    pulses = (np.sin(2 * np.pi * 30 * t) > 0.6) * (np.sin(2 * np.pi * 0.9 * t) > -0.2)
    x = carrier * pulses * 0.12
    x += chirps(n, sr, 3, 3600, 5200, 0.04) * 0.4
    return x


def waves(n, sr):
    t = np.arange(n) / sr
    swell = np.clip(np.sin(2 * np.pi * t / 6.0), 0, 1) ** 1.6
    return onepole_lowpass(noise(n), 1200, sr) * (0.25 + swell)


def rain(n, sr):
    x = highpass(onepole_lowpass(noise(n), 6000, sr), 600, sr) * 0.5
    drops = np.zeros(n)
    for _ in range(int(25 * n / sr)):
        p = rng.integers(0, n - 200)
        drops[p:p + 120] += rng.uniform(-1, 1) * np.exp(-np.arange(120) / 20)
    return x + highpass(drops, 1500, sr) * 0.5


def frogs(n, sr):
    x = np.zeros(n)
    for _ in range(int(1.2 * n / sr)):
        p = rng.integers(0, n - seconds(0.6, sr))
        m = seconds(0.25, sr)
        t = np.arange(m) / sr
        f = rng.uniform(140, 260)
        croak = np.sign(np.sin(2 * np.pi * f * t)) * (np.sin(2 * np.pi * 28 * t) > 0)
        x[p:p + m] += onepole_lowpass(croak, 900, sr) * np.sin(np.pi * t / t[-1]) * 0.4
    bubbles = chirps(n, sr, 2, 300, 700, 0.05) * 0.3
    return x + bubbles + onepole_lowpass(noise(n), 300, sr) * 0.3


def lava(n, sr):
    t = np.arange(n) / sr
    rumble = onepole_lowpass(noise(n), 120, sr) * (0.7 + 0.3 * np.sin(2 * np.pi * 0.2 * t))
    pops = np.zeros(n)
    for _ in range(int(3 * n / sr)):
        p = rng.integers(0, n - 2000)
        m = 1500
        pops[p:p + m] += bandpass(noise(m), 200, 1500, sr) * np.exp(-np.arange(m) / 200)
    return rumble * 3 + pops * 0.6


def crackle(n, sr):
    bed = onepole_lowpass(noise(n), 400, sr) * 0.4
    pops = np.zeros(n)
    for _ in range(int(14 * n / sr)):
        p = rng.integers(0, n - 400)
        m = rng.integers(40, 300)
        pops[p:p + m] += rng.uniform(-1, 1) * np.exp(-np.arange(m) / (m / 5))
    return bed + highpass(pops, 900, sr) * 0.9


def furnace(n, sr):
    t = np.arange(n) / sr
    roar = bandpass(noise(n), 60, 700, sr) * (0.8 + 0.2 * np.sin(2 * np.pi * 0.7 * t))
    return roar + crackle(n, sr) * 0.3


def cave(n, sr):
    """A low wide breath, and drops with a long echo at uneven times. Its own generator, so the sounds built after it do
    not change when it does."""
    own = np.random.default_rng(333)
    t = np.arange(n) / sr
    swell = 0.6 + 0.4 * np.sin(2 * np.pi * (1.0 / 12.0) * t)
    x = onepole_lowpass(onepole_lowpass(own.uniform(-1.0, 1.0, n), 220, sr), 220, sr) * swell * 2.6
    x += (np.sin(2 * np.pi * 55 * t) + np.sin(2 * np.pi * 82.5 * t) * 0.6) * swell * 0.05
    at = 0.9
    while at < n / sr - 2.4:
        m = seconds(0.09, sr)
        u = np.arange(m) / sr
        pitch = own.uniform(900, 1700)
        drop = np.sin(2 * np.pi * np.cumsum(pitch * (1 + u * 6.0)) / sr) * np.exp(-u / 0.016)
        drop *= own.uniform(0.18, 0.4)
        for echo in range(6):
            p = seconds(at + echo * 0.31, sr)
            if p + m < n:
                x[p:p + m] += onepole_lowpass(drop, 4000 / (1 + echo), sr) * (0.55 ** echo)
        at += own.uniform(1.3, 3.4)
    return x


def ambience(builder, secs=12.0, sr=AMB_SR):
    n = seconds(secs + 1.0, sr)
    return norm(seamless(builder(n, sr), sr), 0.55)


AMBIENCE = {
    "amb_plains_day": lambda n, sr: wind(n, sr, 0.6) + chirps(n, sr, 2.0, 2500, 4500),
    "amb_plains_night": lambda n, sr: wind(n, sr, 0.4) + crickets(n, sr),
    "amb_forest_day": lambda n, sr: wind(n, sr, 0.35) + chirps(n, sr, 4.0, 2000, 5200, 0.12),
    "amb_forest_night": lambda n, sr: wind(n, sr, 0.5) + crickets(n, sr) * 0.7,
    "amb_jungle": lambda n, sr: chirps(n, sr, 6.0, 1500, 6000, 0.1) + crickets(n, sr) * 0.8 + wind(n, sr, 0.2),
    "amb_swamp": frogs,
    "amb_desert": lambda n, sr: wind(n, sr, 1.0),
    "amb_snow": lambda n, sr: wind(n, sr, 1.0, howl=True),
    "amb_beach": lambda n, sr: waves(n, sr) + chirps(n, sr, 0.6, 1800, 2600) * 0.5,
    "amb_volcanic": lava,
    "amb_sky": lambda n, sr: wind(n, sr, 0.9, howl=True),
    "amb_cave": cave,
}

LOOPS = {
    "sfx/world/rain_loop.ogg": (rain, 10.0),
    "sfx/world/campfire_loop.ogg": (crackle, 8.0),
    "sfx/systems/furnace_loop.ogg": (furnace, 8.0),
}

PROCEDURAL = {}
for surface, args in {
    "grass": dict(lo=300, hi=3000, decay=0.05, crunch=0.3),
    "sand": dict(lo=1200, hi=8000, decay=0.06, crunch=0.6),
    "stone": dict(lo=600, hi=5000, decay=0.025, thump=0.6),
    "snow": dict(lo=500, hi=4000, decay=0.08, crunch=1.0),
    "water": dict(lo=400, hi=4000, decay=0.07, wet=True),
    "wood": dict(lo=200, hi=2000, decay=0.04, thump=1.0),
}.items():
    for k in range(1, 5):
        PROCEDURAL[f"sfx/world/step_{surface}_{k}.ogg"] = (lambda a=args: footstep(**a))
for k in range(1, 4):
    PROCEDURAL[f"sfx/world/harvest_chop_{k}.ogg"] = chop
    PROCEDURAL[f"sfx/world/harvest_mine_{k}.ogg"] = clink
    PROCEDURAL[f"sfx/world/harvest_pick_{k}.ogg"] = rustle
    PROCEDURAL[f"sfx/combat/swing_heavy_{k}.ogg"] = lambda: whoosh(0.34, 150, 1400)
    PROCEDURAL[f"sfx/combat/projectile_launch_{k}.ogg"] = lambda: whoosh(0.22, 800, 5000)
PROCEDURAL.update({
    "sfx/combat/bow_twang_1.ogg": twang,
    "sfx/combat/bow_twang_2.ogg": twang,
    "sfx/world/splash_1.ogg": lambda: splash(1.0),
    "sfx/world/splash_2.ogg": lambda: splash(1.3),
    "sfx/world/swim_1.ogg": swim_stroke,
    "sfx/world/swim_2.ogg": swim_stroke,
    "sfx/world/build_place_1.ogg": knock,
    "sfx/world/build_place_2.ogg": knock,
    "sfx/systems/forge_hammer_1.ogg": lambda: anvil(1.0, 0.5),
    "sfx/systems/forge_hammer_2.ogg": lambda: anvil(1.06, 0.5),
    "sfx/systems/forge_success_chime.ogg": lambda: anvil(2.0, 1.1),
    "sfx/systems/forge_dull_clank.ogg": dull_clank,
    "sfx/systems/repair_1.ogg": lambda: anvil(1.3, 0.25),
    "sfx/systems/repair_2.ogg": lambda: anvil(1.4, 0.25),
    "sfx/systems/eat_1.ogg": munch,
    "sfx/systems/eat_2.ogg": munch,
    "sfx/systems/drink_1.ogg": gulp,
})

# --------------------------------------------------------------------------- the underworld (ADR-227)
# Each of these is a loop built on a circle: what runs past the end comes in again at the start, so there is no seam to
# fade. Each takes its own generator.


def ring_noise(own, n, lo, hi, sr):
    """Band-limited noise that meets itself: filtered twice around, the second turn kept."""
    white = own.uniform(-1.0, 1.0, n)
    band = bandpass(np.concatenate([white, white]), lo, hi, sr)[n:]
    return band / (np.std(band) or 1.0)


def ring_add(x, at, sound):
    x[(at + np.arange(len(sound))) % len(x)] += sound


def ring_swell(n, cycles, phase=0.0, depth=0.4):
    """A slow swell that turns a whole number of times around the loop."""
    return 1.0 - depth + depth * np.sin(2 * np.pi * (cycles * np.arange(n) / n + phase))


def ring_tone(n, sr, freq):
    """A sine that fits the loop a whole number of times, so it has no step at the wrap."""
    turns = round(freq * n / sr)
    return np.sin(2 * np.pi * turns * np.arange(n) / n)


def ping(sr, freq, decay, partials=(1.0,), attack=0.004):
    n = seconds(decay * 5, sr)
    t = np.arange(n) / sr
    tone = sum(np.sin(2 * np.pi * freq * r * t) * np.exp(-t * (1 + 0.8 * i) / decay) / (1 + i) for i, r in enumerate(partials))
    return tone * np.clip(t / attack, 0, 1) * np.clip((n / sr - t) / 0.05, 0, 1)


def echoed(x, sr, at, sound, gain, gap=0.33, times=5, fall=0.5):
    for echo in range(times):
        ring_add(x, seconds(at + echo * gap, sr), sound * gain * fall ** echo)


def blop(own, sr, gain):
    """One bubble of thick stone coming up and breaking."""
    m = seconds(own.uniform(0.12, 0.3), sr)
    t = np.arange(m) / sr
    f = own.uniform(60, 120) * (1.0 + 1.6 * (t / t[-1]) ** 2)
    body = np.sin(2 * np.pi * np.cumsum(f) / sr) * np.sin(np.pi * t / t[-1]) ** 2
    burst = own.uniform(-1.0, 1.0, m) * np.exp(-((t - t[-1] * 0.85) / 0.012) ** 2)
    return (body + burst * 0.25) * gain


def glowcap(n, sr, own):
    """Great caps that glow: a soft warm hum, spores that chime high and faint, and water now and then."""
    x = ring_noise(own, n, 90, 420, sr) * 0.10 * ring_swell(n, 2)
    x += (ring_tone(n, sr, 110) + ring_tone(n, sr, 110.25) + ring_tone(n, sr, 165) * 0.5) * 0.09 * ring_swell(n, 1, 0.2)
    for _ in range(22):
        note = own.choice([880.0, 987.8, 1174.7, 1318.5, 1568.0])
        echoed(x, sr, own.uniform(0, n / sr), ping(sr, note, 0.22, attack=0.05), own.uniform(0.03, 0.09), 0.27, 4)
    for _ in range(5):
        echoed(x, sr, own.uniform(0, n / sr), ping(sr, own.uniform(1500, 2100), 0.018), own.uniform(0.15, 0.25))
    return x


def sunless(n, sr, own):
    """A black shore under rock: water that laps slowly, and drops that ring far off."""
    lap = np.clip(ring_swell(n, 3, 0.0, 1.0), 0, 1) ** 2 + 0.6 * np.clip(ring_swell(n, 5, 0.35, 1.0), 0, 1) ** 3
    x = ring_noise(own, n, 150, 900, sr) * (0.05 + 0.16 * lap)
    x += ring_noise(own, n, 30, 110, sr) * 0.10 * ring_swell(n, 1)
    for _ in range(9):
        echoed(x, sr, own.uniform(0, n / sr), ping(sr, own.uniform(700, 1500), 0.03), own.uniform(0.14, 0.3), 0.41, 6, 0.55)
    return x


def crystal(n, sr, own):
    """A wood of crystal: long clear tones that answer each other over thin air."""
    x = ring_noise(own, n, 2500, 5000, sr) * 0.012 * ring_swell(n, 2, 0.1, 0.8)
    x += ring_noise(own, n, 80, 260, sr) * 0.07
    x += (ring_tone(n, sr, 587.3) + ring_tone(n, sr, 587.55)) * 0.018 * ring_swell(n, 1, 0.6, 0.8)
    for k in range(16):
        note = own.choice([587.3, 880.0, 932.3, 1174.7, 1396.9, 1760.0])
        bell = ping(sr, note, own.uniform(0.5, 1.1), (1.0, 2.76, 5.4), attack=0.02)
        echoed(x, sr, (k + own.uniform(-0.4, 0.4)) * n / sr / 16, bell, own.uniform(0.04, 0.12), 0.46, 3)
    return x


def firesea(n, sr, own):
    """The sea of fire: a deep roar that breathes, slow bubbles far and near, and the hiss of the crust."""
    x = ring_noise(own, n, 25, 130, sr) * 0.30 * ring_swell(n, 2, 0.0, 0.3)
    x += ring_noise(own, n, 130, 600, sr) * 0.07 * ring_swell(n, 3, 0.4)
    x += ring_noise(own, n, 2500, 7000, sr) * 0.018 * ring_swell(n, 5, 0.7, 0.8)
    for _ in range(int(2.2 * n / sr)):
        ring_add(x, int(own.integers(0, n)), blop(own, sr, own.uniform(0.12, 0.45)))
    return x


def lava_near(n, sr, own):
    """Lava close by: thick bubbles breaking, crackling stone and a hiss."""
    x = ring_noise(own, n, 60, 300, sr) * 0.08 * ring_swell(n, 2)
    x += ring_noise(own, n, 3000, 8000, sr) * 0.015 * ring_swell(n, 3, 0.25, 0.9)
    for _ in range(int(4 * n / sr)):
        ring_add(x, int(own.integers(0, n)), blop(own, sr, own.uniform(0.25, 0.8)))
    for _ in range(int(9 * n / sr)):
        m = int(own.integers(40, 260))
        snap = own.uniform(-1.0, 1.0, m) * np.exp(-np.arange(m) / (m / 5))
        ring_add(x, int(own.integers(0, n)), snap * own.uniform(0.08, 0.35))
    return x


def note_hz(semitones_from_a4):
    return 440.0 * 2.0 ** (semitones_from_a4 / 12.0)


def underworld_music(sr):
    """One slow piece for the world below, in D minor: a held bass, soft chords that change every six seconds and a few
    bell notes with a long answer. In stereo; the last chord rings on into the first."""
    own = np.random.default_rng([471, *b"music/underworld.ogg"])
    bar = 6.0
    # (bass, chord) in semitones from A4: Dm, Bb, Gm, A, Dm, F, Gm, A
    chords = [(-31, (-19, -16, -12)), (-35, (-23, -19, -16)), (-38, (-26, -23, -19)), (-36, (-24, -20, -17)),
              (-31, (-19, -16, -12)), (-28, (-16, -12, -9)), (-38, (-26, -23, -19)), (-36, (-24, -20, -17))]
    n = seconds(bar * len(chords), sr)
    out = np.zeros((n, 2))
    m = seconds(bar + 2.5, sr)
    t = np.arange(m) / sr
    shape = np.clip(t / 2.2, 0, 1) * np.clip((bar + 2.5 - t) / 2.5, 0, 1)
    for i, (bass, voices) in enumerate(chords):
        at = seconds(i * bar, sr)
        low = np.sin(2 * np.pi * note_hz(bass) * t) + 0.35 * np.sin(2 * np.pi * note_hz(bass) * 2 * t)
        for side in (0, 1):
            ring_add(out[:, side], at, low * shape * 0.22)
        for k, semi in enumerate(voices):
            for detune, side in ((-0.07, 0), (0.07, 1), (0.02 * (k - 1), 0), (0.02 * (1 - k), 1)):
                f = note_hz(semi + detune)
                wobble = 1.0 + 0.12 * np.sin(2 * np.pi * (0.17 + 0.03 * k) * t + own.uniform(0, 6))
                voice_ = sum(np.sin(2 * np.pi * f * h * t + own.uniform(0, 6)) / h ** 2 for h in (1, 2, 3))
                ring_add(out[:, side], at, voice_ * shape * wobble * 0.06)
    # The bell line: (beat of six to the bar, semitones from A4).
    melody = [(3, -7), (9, -11), (11, -12), (15, -14), (20, -12), (27, -7), (28, -5), (33, -9), (38, -14), (44, -17)]
    for i, (beat, semi) in enumerate(melody):
        bell = ping(sr, note_hz(semi), 1.1, (1.0, 2.0, 3.01), attack=0.012)
        side = i % 2
        for echo in range(5):
            at = seconds(beat * bar / 6 + echo * 0.75, sr)
            gain = 0.13 * 0.5 ** echo
            ring_add(out[:, side ^ (echo % 2)], at, bell * gain)
            ring_add(out[:, 1 - (side ^ (echo % 2))], at, bell * gain * 0.35)
    air = ring_noise(own, n, 120, 500, sr) * 0.012 * ring_swell(n, 4)
    out[:, 0] += air
    out[:, 1] += np.roll(air, n // 2)
    return out


UNDERWORLD_MUSIC = "music/underworld.ogg"
# Output path -> (seconds, sample rate, builder).
UNDERWORLD_LOOPS = {
    "ambience/glowcap.ogg": (14.0, AMB_SR, glowcap),
    "ambience/sunless.ogg": (14.0, AMB_SR, sunless),
    "ambience/crystal.ogg": (14.0, AMB_SR, crystal),
    "ambience/firesea.ogg": (14.0, AMB_SR, firesea),
    "sfx/world/lava_loop.ogg": (7.0, AMB_SR, lava_near),
}


# --------------------------------------------------------------------------- creature voices, thunder, heartbeat


def tone(f, sr=SR):
    """A sine that follows the frequency curve f (one value per sample)."""
    return np.sin(2 * np.pi * np.cumsum(f) / sr)


def glide(n, start, end):
    return start * (end / start) ** (np.arange(n) / n)


def voice(n, start, end, harmonics, rough=0.0, rough_hz=30.0, vibrato=0.0, vibrato_hz=6.0):
    """A throat: falling harmonics on a gliding pitch, roughened by amplitude modulation."""
    t = np.arange(n) / SR
    f = glide(n, start, end) * (1 + vibrato * np.sin(2 * np.pi * vibrato_hz * t))
    x = sum(tone(f * k) / k for k in range(1, harmonics + 1))
    return x * (1 - rough * (0.5 + 0.5 * np.sin(2 * np.pi * rough_hz * t)))


def swell(n, attack=0.3):
    """Rises over the first part of the clip and falls away over the rest."""
    t = np.arange(n) / n
    return np.where(t < attack, t / attack, ((1 - t) / (1 - attack)) ** 1.5)


def clicks(n, count, lo, hi, length=0.008, spread=0.8):
    x = np.zeros(n)
    m = seconds(length)
    for k in range(count):
        p = int((k / count) * n * spread) + int(rng.integers(0, max(1, n // (count * 4))))
        take = min(m, n - p)
        x[p:p + take] += bandpass(noise(take), lo, hi) * np.exp(-np.arange(take) / (take / 4))
    return x


# Each sound is (length in seconds, builder of the samples).
CREATURES = {
    "beast": {
        "windup": (0.7, lambda n: voice(n, 75, 110, 12, 0.7, 34) * swell(n, 0.8) + bandpass(noise(n), 200, 900) * swell(n, 0.8) * 0.4),
        "strike": (0.35, lambda n: voice(n, 190, 90, 10, 0.5, 48) * swell(n, 0.1) + bandpass(noise(n), 500, 2500) * env(n, 0.003, 0.05)),
        "hurt": (0.3, lambda n: voice(n, 320, 170, 8, 0.3, 40) * swell(n, 0.08)),
        "death": (1.0, lambda n: voice(n, 210, 55, 10, 0.6, 26) * swell(n, 0.12) + bandpass(noise(n), 150, 800) * swell(n, 0.5) * 0.3),
    },
    "undead": {
        "windup": (0.8, lambda n: voice(n, 120, 165, 6, 0.3, 11, 0.04, 5) * swell(n, 0.75) + clicks(n, 7, 900, 3500) * 0.9),
        "strike": (0.3, lambda n: clicks(n, 5, 700, 4000, 0.015) + voice(n, 240, 130, 5) * env(n, 0.003, 0.07) * 0.6),
        "hurt": (0.32, lambda n: clicks(n, 4, 1200, 4500, 0.012) * 1.2 + voice(n, 210, 150, 5, 0.4, 24) * swell(n, 0.1) * 0.7),
        "death": (1.1, lambda n: clicks(n, 16, 600, 3500, 0.02) * np.linspace(1, 0.3, n) + voice(n, 190, 60, 6, 0.3, 9) * swell(n, 0.1) * 0.6),
    },
    "slime": {
        "windup": (0.6, lambda n: tone(glide(n, 140, 420) * (1 + 0.18 * np.sin(2 * np.pi * 14 * np.arange(n) / SR))) * swell(n, 0.8)),
        "strike": (0.28, lambda n: tone(glide(n, 520, 110)) * swell(n, 0.05) + bandpass(noise(n), 300, 2000) * env(n, 0.002, 0.04) * 0.8),
        "hurt": (0.26, lambda n: tone(glide(n, 260, 520)) * swell(n, 0.1) + bandpass(noise(n), 500, 3000) * env(n, 0.002, 0.025) * 0.5),
        "death": (0.9, lambda n: tone(glide(n, 340, 55) * (1 + 0.25 * np.sin(2 * np.pi * 11 * np.arange(n) / SR))) * swell(n, 0.05)
                  + bandpass(noise(n), 200, 1500) * env(n, 0.005, 0.2) * 0.6),
    },
    "insect": {
        "windup": (0.65, lambda n: clicks(n, 24, 2000, 6000, 0.006, 0.95) * np.linspace(0.3, 1, n) + voice(n, 90, 130, 14) * swell(n, 0.85) * 0.2),
        "strike": (0.25, lambda n: bandpass(noise(n), 2500, 7000) * env(n, 0.002, 0.05) + clicks(n, 3, 1500, 5000, 0.012) * 1.4),
        "hurt": (0.3, lambda n: voice(n, 950, 620, 5, 0.9, 62) * swell(n, 0.08) + clicks(n, 5, 2500, 6000) * 0.5),
        "death": (0.95, lambda n: voice(n, 800, 180, 6, 0.9, 40) * swell(n, 0.06) * 0.8 + clicks(n, 14, 1500, 5000, 0.01) * np.linspace(1, 0.2, n)),
    },
    "stone": {
        "windup": (0.8, lambda n: onepole_lowpass(noise(n), 260) * swell(n, 0.8) * 6 + clicks(n, 9, 200, 1400, 0.03) * 0.8),
        "strike": (0.4, lambda n: tone(glide(n, 110, 45)) * env(n, 0.002, 0.12) + bandpass(noise(n), 150, 2200) * env(n, 0.001, 0.05) * 1.5),
        "hurt": (0.3, lambda n: clicks(n, 4, 400, 2600, 0.03) * 1.5 + tone(glide(n, 150, 90)) * env(n, 0.002, 0.07)),
        "death": (1.15, lambda n: clicks(n, 18, 150, 2000, 0.05) * np.linspace(1, 0.3, n) + onepole_lowpass(noise(n), 200) * swell(n, 0.15) * 5),
    },
    "flying": {
        "windup": (0.6, lambda n: bandpass(noise(n), 300, 2500) * np.abs(np.sin(2 * np.pi * 7 * np.arange(n) / SR)) ** 3 * swell(n, 0.8)
                   + voice(n, 500, 900, 3) * swell(n, 0.85) * 0.25),
        "strike": (0.4, lambda n: voice(n, 1500, 850, 4, 0.5, 55) * swell(n, 0.12)),
        "hurt": (0.24, lambda n: voice(n, 1900, 1200, 3, 0.4, 70) * swell(n, 0.1)),
        "death": (0.85, lambda n: voice(n, 1400, 320, 4, 0.6, 33, 0.06, 13) * swell(n, 0.08)
                  + bandpass(noise(n), 400, 2500) * np.abs(np.sin(2 * np.pi * 9 * np.arange(n) / SR)) ** 3 * env(n, 0.01, 0.35) * 0.7),
    },
    "humanoid": {
        "windup": (0.55, lambda n: onepole_lowpass(voice(n, 115, 155, 20, 0.25, 22), 1100) * swell(n, 0.75)),
        "strike": (0.32, lambda n: onepole_lowpass(voice(n, 230, 150, 20, 0.2, 30), 1600) * swell(n, 0.12)
                   + bandpass(noise(n), 600, 3000) * env(n, 0.002, 0.03) * 0.4),
        "hurt": (0.28, lambda n: onepole_lowpass(voice(n, 260, 185, 18), 1400) * swell(n, 0.08)),
        "death": (1.05, lambda n: onepole_lowpass(voice(n, 200, 75, 20, 0.35, 17, 0.03, 7), 1000) * swell(n, 0.1)),
    },
    "caster": {
        "windup": (0.95, lambda n: (voice(n, 330, 495, 3, 0.0, 1, 0.02, 7) + voice(n, 336, 505, 3, 0.0, 1, 0.02, 5)) * swell(n, 0.85)),
        "strike": (0.45, lambda n: (voice(n, 880, 330, 3) + voice(n, 1320, 495, 2) * 0.6) * swell(n, 0.05)
                   + highpass(noise(n), 2500) * env(n, 0.003, 0.06) * 0.5),
        "hurt": (0.34, lambda n: (voice(n, 620, 430, 3, 0.0, 1, 0.05, 17) + voice(n, 655, 455, 2) * 0.7) * swell(n, 0.1)),
        "death": (1.15, lambda n: (voice(n, 560, 140, 4, 0.0, 1, 0.05, 6) + voice(n, 590, 150, 3, 0.0, 1, 0.05, 9)) * swell(n, 0.08)
                  + bandpass(noise(n), 800, 4000) * swell(n, 0.4) * 0.3),
    },
}


def thunder_crack(n):
    x = noise(n) * env(n, 0.001, 0.035) * 1.6
    x += onepole_lowpass(noise(n), 900) * env(n, 0.02, 0.28) * 2.5
    x += clicks(n, 6, 300, 3000, 0.04, 0.35)
    return x * np.clip((1 - np.arange(n) / n) * 4, 0, 1)


def thunder_roll(n):
    t = np.arange(n) / SR
    rumble = onepole_lowpass(onepole_lowpass(noise(n), 220), 220)
    waves_of_it = 0.55 + 0.45 * np.sin(2 * np.pi * 2.3 * t + 1.1) * np.sin(2 * np.pi * 0.9 * t)
    return rumble * waves_of_it * swell(n, 0.25)


def heartbeat(n):
    """Lub-dub at the start; the silent tail keeps the clip a second long, so the faster rate overlaps only silence."""
    x = np.zeros(n)
    for start, f, level in ((0.0, 62, 1.0), (0.19, 78, 0.7)):
        p, m = seconds(start), seconds(0.16)
        x[p:p + m] += (tone(glide(m, f * 1.5, f * 0.8)) + 0.35 * tone(glide(m, f * 3, f * 1.6))) * env(m, 0.008, 0.045) * level
    return x


# --------------------------------------------------------------------------- acts, fireworks, passers, boats


def t_of(n):
    return np.arange(n) / SR


def muffled(n, lo, hi):
    """Noise between two edges that fall off steeply enough to place the centre of the spectrum."""
    return bandpass(bandpass(noise(n), lo, hi), lo, hi)


def dense(x, drive=2.0):
    """Rounds the peaks off, so a sound with a sharp start can still be as loud as its target."""
    return np.tanh(x / (np.max(np.abs(x)) or 1.0) * drive)


def farm_till(n):
    thud = tone(glide(n, 190, 90)) * env(n, 0.003, 0.07)
    earth = muffled(n, 200, 800) * env(n, 0.004, 0.1) * 4
    grit = clicks(n, 6, 300, 1500, 0.02) * env(n, 0.01, 0.14)
    return dense(thud + earth + grit, 1.8)


def farm_sow(n):
    seeds = clicks(n, 22, 2200, 5200, 0.012, 0.85) * swell(n, 0.25)
    x = seeds + muffled(n, 2500, 4800) * swell(n, 0.3) * 0.5
    return dense(bandpass(bandpass(x, 1800, 3400), 1800, 3400), 3.5)


def farm_pour(n):
    stream = muffled(n, 700, 2600) * swell(n, 0.15) * 3
    drops = np.zeros(n)
    for _ in range(24):
        p, m = int(rng.integers(0, n - seconds(0.06))), seconds(0.05)
        drops[p:p + m] += tone(glide(m, rng.uniform(700, 1300), rng.uniform(1400, 2400))) * env(m, 0.004, 0.015)
    return dense(stream + drops * swell(n, 0.2) * 0.8, 1.6)


def firework_rise(n):
    wobble = 1 + 0.02 * np.sin(2 * np.pi * 23 * t_of(n))
    whistle = tone(glide(n, 1500, 3400) * wobble) * swell(n, 0.7)
    hiss = muffled(n, 1800, 4500) * swell(n, 0.5) * 1.5
    return dense(whistle + hiss, 1.4)


def firework_burst(n):
    bang = muffled(n, 150, 1400) * env(n, 0.002, 0.22) * 7
    boom = tone(glide(n, 130, 55)) * env(n, 0.002, 0.25)
    sparks = clicks(n, 46, 900, 3800, 0.012, 0.9) * swell(n, 0.25) * 0.9
    tail = muffled(n, 300, 1800) * env(n, 0.02, 0.6) * 1.5
    return dense(bang + boom + sparks + tail, 2.6)


def charge_fuse(n):
    # A hiss that spits: the spits come closer together and the hiss climbs as the fuse runs out.
    rise = np.linspace(0.0, 1.0, n)
    hiss = muffled(n, 2200, 6500) * (0.35 + 0.65 * rise ** 2) * 2.2
    spits = np.zeros(n)
    at, m = 0, seconds(0.02)
    while at < n - m:
        spits[at:at + m] += muffled(m, 900, 4200) * env(m, 0.001, 0.005) * rng.uniform(5, 9)
        left = 1 - at / n
        at += seconds(0.035 + 0.17 * left * rng.uniform(0.6, 1.0))
    return dense(hiss + spits, 1.3)


def charge_blast(n):
    # The crack, the blow in the belly, then stone coming down and the rumble going away.
    crack = muffled(n, 500, 5000) * env(n, 0.001, 0.035) * 9
    blow = muffled(n, 60, 500) * env(n, 0.003, 0.3) * 9
    boom = tone(glide(n, 95, 32)) * env(n, 0.003, 0.42) * 1.4
    stones = clicks(n, 60, 250, 2200, 0.018, 0.8) * swell(n, 0.22) * 0.8
    rumble = muffled(n, 40, 220) * env(n, 0.05, 0.8) * 5
    return dense(crack + blow + boom + stones + rumble, 2.8)


def craft_done(n):
    x = np.zeros(n)
    for at, f in ((0.0, 880), (0.13, 1320)):
        p = seconds(at)
        m = n - p
        x[p:] += (tone(np.full(m, f)) + 0.35 * tone(np.full(m, f * 2.01))) * env(m, 0.003, 0.11)
    tap = muffled(n, 700, 2500) * env(n, 0.001, 0.015) * 2
    return dense(x + tap, 1.5)


def smelt_done(n):
    bell = sum(tone(np.full(n, f)) * a for f, a in ((2093, 1.0), (3136, 0.6), (4186, 0.25))) * env(n, 0.002, 0.2)
    hiss = muffled(n, 2500, 6000) * env(n, 0.02, 0.18) * 0.6
    return dense(bell + hiss, 1.3)


def mount_call(n):
    throat = voice(n, rng.uniform(620, 700), rng.uniform(330, 390), 5, 0.35, 28, 0.09, 9) * swell(n, 0.15)
    breath = muffled(n, 400, 1400) * swell(n, 0.4) * 0.8
    return dense(throat + breath, 1.6)


def hoof_soft(n):
    thud = tone(glide(n, rng.uniform(150, 190), 80)) * env(n, 0.002, 0.04)
    earth = muffled(n, 100, 500) * env(n, 0.002, 0.035) * 6
    return dense(thud + earth, 2.0)


def hoof_hard(n):
    f = rng.uniform(950, 1100)
    clop = (tone(glide(n, f, f * 0.8)) + 0.5 * tone(glide(n, f * 1.7, f * 1.4))) * env(n, 0.001, 0.03)
    knock_of_it = muffled(n, 800, 2400) * env(n, 0.001, 0.02) * 4
    return dense(clop + knock_of_it, 2.2)


def step_heavy(n):
    thud = tone(glide(n, rng.uniform(95, 115), 48)) * env(n, 0.003, 0.1)
    ground = muffled(n, 60, 280) * env(n, 0.004, 0.09) * 8
    rubble = clicks(n, 5, 150, 600, 0.03) * env(n, 0.02, 0.15) * 0.5
    return dense(thud + ground + rubble, 2.2)


def wing_beat(n):
    air = muffled(n, 150, 900) * np.sin(np.pi * t_of(n) / (n / SR)) ** 3 * 5
    return dense(air + muffled(n, 200, 600) * swell(n, 0.35) * 2, 1.3)


def boat_wash(n):
    water = muffled(n, 300, 1500) * swell(n, 0.35) * 4
    lap = splash(0.8)
    lap = bandpass(lap, 200, 1800)
    water[:len(lap)] += lap * swell(len(lap), 0.2) * 1.2
    return dense(water, 1.5)


def rock_split(n):
    """A great rock splitting: a dry crack, the two halves groaning apart, then chips that patter down."""
    crack = noise(n) * env(n, 0.001, 0.02) * 2.0 + clicks(n, 4, 900, 4000, 0.02, 0.12) * 1.5
    thud = tone(glide(n, 120, 45)) * env(n, 0.004, 0.16) * 1.6
    groan = muffled(n, 90, 420) * env(n, 0.03, 0.22) * (0.6 + 0.4 * np.sin(2 * np.pi * 23 * t_of(n))) * 5
    chips = clicks(n, 14, 700, 3200, 0.012, 0.75) * swell(n, 0.35)
    return dense(crack + thud + groan + chips, 1.9)


# Path under resources/audio -> (length in seconds, builder of the samples).
ACTS = {}
for name, takes, length, clip in (
        ("world/farm_till", 2, 0.30, farm_till),
        ("world/farm_sow", 2, 0.25, farm_sow),
        ("world/farm_pour", 2, 0.90, farm_pour),
        ("world/firework_rise", 1, 0.70, firework_rise),
        ("world/firework_burst", 2, 1.40, firework_burst),
        ("world/charge_fuse", 1, 3.00, charge_fuse),
        ("world/charge_fuse_long", 1, 4.00, charge_fuse),
        ("world/charge_blast", 2, 1.90, charge_blast),
        ("world/rock_split", 1, 0.90, rock_split),
        ("systems/craft_done", 1, 0.50, craft_done),
        ("systems/smelt_done", 1, 0.60, smelt_done),
        ("world/mount_call", 2, 0.60, mount_call),
        ("world/hoof_soft", 2, 0.22, hoof_soft),
        ("world/hoof_hard", 2, 0.22, hoof_hard),
        ("world/step_heavy", 2, 0.35, step_heavy),
        ("world/wing_beat", 2, 0.30, wing_beat),
        ("world/boat_wash", 3, 0.80, boat_wash)):
    for take in range(1, takes + 1):
        ACTS[f"sfx/{name}{'_' + str(take) if takes > 1 else ''}.ogg"] = (length, clip)


# --------------------------------------------------------------------------- the dread of the underworld (prompt 477)
# No sound here starts sharply or is as loud as a blow; each has several takes, so that none is recognised.


def place(x, at, clip, level=1.0):
    """Lays a clip into x from a time in seconds, as far as it fits."""
    p = seconds(at)
    take = min(len(clip), len(x) - p)
    if take > 0:
        x[p:p + take] += clip[:take] * level


def low(x, cutoff, times=2):
    for _ in range(times):
        x = onepole_lowpass(x, cutoff)
    return x


def echoes(x, delay, gain, count, cutoff=1800):
    """The same again, later, weaker and duller, as rock answers."""
    y = x.copy()
    tail = x
    for k in range(1, count + 1):
        tail = onepole_lowpass(tail, cutoff / k)
        p = seconds(delay * k)
        if p < len(x):
            y[p:] += tail[:len(x) - p] * gain ** k
    return y


def dread_steps(n):
    x = np.zeros(n)
    at = 0.04
    for k in range(3):
        m = seconds(0.16)
        boot = low(noise(m), rng.uniform(500, 800)) * env(m, 0.006, 0.035) * 4
        boot += tone(glide(m, rng.uniform(95, 125), 60)) * env(m, 0.005, 0.03) * 0.7
        grit = bandpass(noise(m), 1500, 4000) * env(m, 0.01, 0.04) * 0.25
        place(x, at, boot + grit, 1.0 - 0.22 * k)
        at += rng.uniform(0.38, 0.52)
    return echoes(x, 0.17, 0.3, 3)


def dread_stone(n):
    x = np.zeros(n)
    at, gap, level = 0.03, rng.uniform(0.2, 0.3), 1.0
    while at < n / SR * 0.6 and level > 0.15:
        m = seconds(0.07)
        f = rng.uniform(700, 1500)
        tick = tone(glide(m, f, f * 0.7)) * env(m, 0.002, 0.012) * 0.6 + bandpass(noise(m), 500, 3000) * env(m, 0.002, 0.015)
        place(x, at, tick, level)
        at += gap
        gap *= rng.uniform(0.6, 0.8)
        level *= rng.uniform(0.65, 0.8)
    return echoes(x, 0.23, 0.35, 4)


def dread_drag(n):
    t = t_of(n)
    scrape = low(noise(n), 420) * 5
    catches = 0.55 + 0.45 * np.sin(2 * np.pi * rng.uniform(5, 8) * t + 3 * np.sin(2 * np.pi * rng.uniform(0.6, 1.1) * t))
    grit = bandpass(noise(n), 600, 1500) * clicks(n, 30, 100, 900, 0.02, 0.95) * 0.5
    weight = tone(glide(n, rng.uniform(52, 62), 44)) * 0.35
    return (scrape * catches + grit + weight) * swell(n, rng.uniform(0.45, 0.6))


def dread_breath(n):
    x = np.zeros(n)
    inhale = seconds(n / SR * 0.38)
    out = n - inhale - seconds(0.12)
    x[:inhale] += muffled(inhale, 500, rng.uniform(1300, 1700)) * np.sin(np.pi * np.arange(inhale) / inhale) ** 2 * 0.6
    x[n - out:] += muffled(out, 250, rng.uniform(800, 1100)) * swell(out, 0.2)
    return x


def dread_knock(n):
    x = np.zeros(n)
    at = 0.03
    gap = rng.uniform(0.24, 0.42)
    for k in range(int(rng.integers(2, 4))):
        m = seconds(0.18)
        f = rng.uniform(120, 160)
        knock_of_it = tone(glide(m, f, f * 0.75)) * env(m, 0.004, 0.035) + low(noise(m), 700) * env(m, 0.003, 0.02) * 3
        place(x, at, knock_of_it, 1.0 if k == 0 else rng.uniform(0.55, 0.85))
        at += gap * rng.uniform(0.85, 1.25)
    return echoes(x, 0.09, 0.4, 4, 900)


def dread_whisper(n):
    x = np.zeros(n)
    at = 0.05
    while at < n / SR - 0.45:
        length = rng.uniform(0.12, 0.3)
        m = seconds(length)
        centre = rng.uniform(900, 2600)
        syllable = muffled(m, centre * 0.7, centre * 1.3) * np.sin(np.pi * np.arange(m) / m) ** 2
        place(x, at, syllable, rng.uniform(0.4, 1.0))
        at += length * rng.uniform(0.8, 1.3)
    return echoes(x, 0.13, 0.3, 3, 3000)


def dread_groan(n):
    start = rng.uniform(62, 78)
    throat = low(voice(n, start, start * 0.62, 9, 0.5, rng.uniform(6, 11), 0.05, 1.3), 500)
    crust = low(noise(n), 160) * 4 + clicks(n, 8, 150, 700, 0.05) * 0.5
    return (throat + crust * 0.5) * swell(n, rng.uniform(0.35, 0.55))


def dread_pass(n):
    t = np.arange(n) / n
    air = muffled(n, 180, rng.uniform(700, 1100)) * np.sin(np.pi * t) ** 2.5
    cloth = bandpass(noise(n), 900, 2600) * np.sin(np.pi * t) ** 4 * (0.6 + 0.4 * np.sin(2 * np.pi * rng.uniform(9, 14) * t_of(n)))
    return air * 3 + cloth * 0.35


def dread_gutter(n):
    t = t_of(n)
    flutter = np.clip(np.sin(2 * np.pi * rng.uniform(13, 18) * t + 2 * np.sin(2 * np.pi * 3 * t)), 0, 1)
    flame = muffled(n, 120, 700) * (0.35 + 0.65 * flutter) * swell(n, 0.3)
    return flame * 3 + tone(glide(n, rng.uniform(90, 110), 55)) * swell(n, 0.35) * 0.25


def dread_wilt(n):
    x = np.zeros(n)
    at = 0.05
    for k in range(5):
        m = seconds(0.22)
        f = rng.uniform(260, 420) * (1 - 0.08 * k)
        puff = tone(glide(m, f, f * 0.45)) * swell(m, 0.2) * 0.7 + low(noise(m), 900) * swell(m, 0.15) * 1.5
        place(x, at, puff, rng.uniform(0.6, 1.0))
        at += rng.uniform(0.26, 0.4)
    return x


def dread_drip(n):
    x = np.zeros(n)
    m = seconds(0.12)
    f = rng.uniform(520, 760)
    place(x, 0.03, tone(glide(m, f, f * 2.1)) * env(m, 0.005, 0.028))
    ring = n - seconds(0.16)
    place(x, 0.16, muffled(ring, 300, 1100) * swell(ring, 0.15), 0.35)
    return echoes(x, 0.21, 0.4, 3, 3500)


def dread_chime(n):
    t = t_of(n)
    f = rng.uniform(980, 1450)
    x = sum(np.sin(2 * np.pi * f * r * t + rng.uniform(0, 6)) * np.exp(-t / (0.5 / (1 + i)))
            for i, r in enumerate((1.0, 1.006, 2.32, 3.9)))
    return x * np.clip(t / 0.25, 0, 1)


def dread_hidden(n):
    x = np.zeros(n)
    at = 0.02
    for _ in range(int(rng.integers(4, 7))):
        m = seconds(0.025)
        place(x, at, bandpass(noise(m), 1800, 4200) * env(m, 0.001, 0.006), rng.uniform(0.5, 1.0))
        at += rng.uniform(0.045, 0.08)
    return x


# Path under resources/audio -> (length in seconds, builder of the samples).
DREAD = {}
for name, takes, length, clip in (
        ("dread_steps", 3, 1.9, dread_steps),
        ("dread_stone", 3, 1.8, dread_stone),
        ("dread_drag", 3, 2.6, dread_drag),
        ("dread_breath", 3, 2.0, dread_breath),
        ("dread_knock", 3, 1.6, dread_knock),
        ("dread_whisper", 3, 2.2, dread_whisper),
        ("dread_groan", 3, 2.8, dread_groan),
        ("dread_pass", 3, 1.4, dread_pass),
        ("dread_gutter", 3, 1.5, dread_gutter),
        ("dread_wilt", 2, 2.2, dread_wilt),
        ("dread_drip", 3, 1.2, dread_drip),
        ("dread_chime", 3, 1.6, dread_chime),
        ("dread_hidden", 3, 0.5, dread_hidden)):
    for take in range(1, takes + 1):
        DREAD[f"sfx/world/{name}_{take}.ogg"] = (length, clip)


def underworld_bed(n, sr):
    """Low and uneven: a rumble that swells at times of its own, two drones that never quite agree, a far drop."""
    own = np.random.default_rng(477)
    t = np.arange(n) / sr
    uneven = 0.55 + 0.25 * np.sin(2 * np.pi * t / 7.3) + 0.2 * np.sin(2 * np.pi * t / 3.1 + 1.7) * np.sin(2 * np.pi * t / 11.0)
    x = onepole_lowpass(onepole_lowpass(own.uniform(-1.0, 1.0, n), 150, sr), 150, sr) * uneven * 4.0
    x += (np.sin(2 * np.pi * 43 * t) + 0.7 * np.sin(2 * np.pi * 45.5 * t) + 0.25 * np.sin(2 * np.pi * 86.5 * t)) * 0.07
    x += onepole_lowpass(own.uniform(-1.0, 1.0, n), 900, sr) * (0.03 + 0.03 * np.sin(2 * np.pi * t / 9.0))
    at = 2.6
    while at < n / sr - 2.5:
        m = seconds(0.08, sr)
        u = np.arange(m) / sr
        drop = np.sin(2 * np.pi * np.cumsum(own.uniform(650, 1100) * (1 + u * 7.0)) / sr) * np.exp(-u / 0.014)
        level = own.uniform(0.05, 0.14)
        for echo in range(5):
            p = seconds(at + echo * 0.43, sr)
            if p + m < n:
                x[p:p + m] += onepole_lowpass(drop, 2500 / (1 + echo), sr) * (level * 0.6 ** echo)
        at += own.uniform(3.5, 8.0)
    return x


def dread_layer(n, sr):
    """What is added as the dread grows: a beating low hum, and rock that creaks now and then."""
    own = np.random.default_rng(1477)
    t = np.arange(n) / sr
    hum = np.sin(2 * np.pi * 58 * t) + np.sin(2 * np.pi * 61.25 * t) + 0.5 * np.sin(2 * np.pi * 87 * t)
    hum += 0.16 * np.sin(2 * np.pi * 233 * t) * np.clip(np.sin(2 * np.pi * t / 5.7), 0, 1)
    x = hum * (0.6 + 0.4 * np.sin(2 * np.pi * t / 6.4)) * 0.2
    at = 1.4
    while at < n / sr - 2.0:
        m = seconds(own.uniform(0.5, 1.1), sr)
        u = np.arange(m) / sr
        pitch = own.uniform(140, 230)
        creak = np.sin(2 * np.pi * np.cumsum(pitch * (1 + 0.1 * np.sin(2 * np.pi * 3 * u))) / sr)
        creak *= (np.sin(2 * np.pi * own.uniform(22, 38) * u) > 0.4) * np.sin(np.pi * u / u[-1]) ** 2
        p = seconds(at, sr)
        x[p:p + m] += onepole_lowpass(creak, 900, sr) * own.uniform(0.15, 0.3)
        at += own.uniform(2.8, 5.5)
    return x


def underworld_thin(n, sr):
    """The music worn thin: single low notes with long rooms between them."""
    own = np.random.default_rng(2477)
    t = np.arange(n) / sr
    x = (np.sin(2 * np.pi * 65.5 * t) + 0.4 * np.sin(2 * np.pi * 98.25 * t)) * (0.05 + 0.03 * np.sin(2 * np.pi * t / 13.0))
    notes = (131.0, 155.6, 174.6, 196.0, 207.7)
    at = 1.5
    while at < n / sr - 7.0:
        m = seconds(6.0, sr)
        u = np.arange(m) / sr
        f = notes[own.integers(0, len(notes))]
        note = np.sin(2 * np.pi * f * u) + 0.3 * np.sin(2 * np.pi * f * 2.003 * u) + 0.12 * np.sin(2 * np.pi * f * 3.01 * u)
        p = seconds(at, sr)
        x[p:p + m] += note * np.clip(u / 0.8, 0, 1) * np.exp(-u / 2.2) * np.clip((6.0 - u) / 0.5, 0, 1) * 0.22
        at += own.uniform(5.0, 9.0)
    return x


def shaft_wind(n, sr):
    """Wind out of a deep shaft: air drawn through a narrow mouth, gusting, with a low hollow note under it."""
    own = np.random.default_rng(3477)
    t = np.arange(n) / sr
    gust = 0.55 + 0.3 * np.sin(2 * np.pi * t / 4.0) + 0.15 * np.sin(2 * np.pi * t / 1.6 + 2.1)
    air = onepole_lowpass(own.uniform(-1.0, 1.0, n), 950, sr) - onepole_lowpass(own.uniform(-1.0, 1.0, n), 220, sr)
    hollow = np.sin(2 * np.pi * 174 * t + 2.5 * np.sin(2 * np.pi * t / 6.0)) * (0.5 + 0.5 * np.sin(2 * np.pi * t / 8.0))
    return air * gust + hollow * gust * 0.06


# Seamless loops of the underworld and of the way to it: path -> (builder, seconds, rate, channels).
DREAD_LOOPS = {
    "ambience/underworld.ogg": (underworld_bed, 24.0, AMB_SR, 1),
    "sfx/world/dread_layer.ogg": (dread_layer, 14.0, AMB_SR, 1),
    "sfx/world/shaft_wind_loop.ogg": (shaft_wind, 8.0, AMB_SR, 1),
    "music/underworld_thin.ogg": (underworld_thin, 40.0, SR, 2),
}


def creature_files():
    """Output path -> (length, builder) for everything synthesized in this block."""
    files = {}
    for family, sounds in CREATURES.items():
        for sound, clip in sounds.items():
            takes = (1, 2) if sound == "hurt" else (1,)
            for take in takes:
                files[f"sfx/creatures/{family}_{sound}{'_' + str(take) if sound == 'hurt' else ''}.ogg"] = clip
    files["sfx/world/thunder_crack_1.ogg"] = (1.1, thunder_crack)
    files["sfx/world/thunder_crack_2.ogg"] = (1.15, thunder_crack)
    files["sfx/world/thunder_roll.ogg"] = (2.6, thunder_roll)
    files["sfx/systems/heartbeat.ogg"] = (1.05, heartbeat)
    return files


SECOND_TAKE_PITCH = 1.12


CREDIT = "original, Carbon (procedural, tools/audio/build_audio_assets.py)"
CAVE = "ambience/cave.ogg"
EDGE_SECONDS = 0.004


def seeded_files():
    """Every file that has a seed of its own, so any one of them can be built without moving the others."""
    return [*creature_files(), *ACTS, CAVE, UNDERWORLD_MUSIC, *UNDERWORLD_LOOPS, *DREAD, *DREAD_LOOPS]


def build_seeded_file(out, dst):
    """Writes one of them and answers with its line for ATTRIBUTION.txt."""
    global rng
    if dst == CAVE:
        encode_array(ambience(cave), os.path.join(out, dst), AMB_SR)
        return (dst, CREDIT, "-", CC0, "synthesized seamless loop")
    if dst == UNDERWORLD_MUSIC:
        encode_array(norm(underworld_music(AMB_SR * 2), 0.7), os.path.join(out, dst), AMB_SR * 2)
        return (dst, CREDIT, "-", CC0, "synthesized seamless loop")
    if dst in UNDERWORLD_LOOPS:
        secs, sr, builder = UNDERWORLD_LOOPS[dst]
        own = np.random.default_rng([471, *dst.encode()])
        encode_array(norm(builder(seconds(secs, sr), sr, own), 0.55), os.path.join(out, dst), sr)
        return (dst, CREDIT, "-", CC0, "synthesized seamless loop")
    if dst in DREAD_LOOPS:
        builder, secs, sr, channels = DREAD_LOOPS[dst]
        encode_array(ambience(builder, secs, sr), os.path.join(out, dst), sr, channels)
        return (dst, CREDIT, "-", CC0, "synthesized seamless loop")
    padded = ACTS.get(dst) or DREAD.get(dst)
    length, builder = padded or creature_files()[dst]
    shared = rng
    rng = np.random.default_rng([130, *dst.encode()])
    if padded:
        # A breath of silence at either end: the lossy encoder smears a sharp start back onto the first sample.
        edge = np.zeros(seconds(EDGE_SECONDS))
        x = np.concatenate([edge, builder(seconds(length) - 2 * len(edge)), edge])
    else:
        x = builder(seconds(length))
    if dst.endswith("_2.ogg") and dst.startswith("sfx/creatures/"):
        # The second take is the throat a little higher, so the two do not sound like one.
        x = np.interp(np.arange(0, len(x) - 1, SECOND_TAKE_PITCH), np.arange(len(x)), x)
    encode_array(norm(x, 0.8), os.path.join(out, dst), SR)
    rng = shared
    return (dst, CREDIT, "-", CC0, "synthesized")


def build_synthesized(out, force=None):
    """The run without downloads: builds what is missing (and the forced one) and credits it in place."""
    if force and force not in seeded_files():
        raise SystemExit(f"{force} has no seed of its own; only {', '.join(seeded_files())} can be forced")
    built = [build_seeded_file(out, dst) for dst in seeded_files() if dst == force or not os.path.exists(os.path.join(out, dst))]
    credit_in_place(os.path.join(out, "ATTRIBUTION.txt"), built)
    for dst, *_ in built:
        print(f"built {dst}")


def credit_line(dst, author, url, lic, note):
    return f"{dst} | {author} | {url} | {lic} | {note}\n"


def credit_in_place(path, credits):
    """Puts each line where its path sorts in the list of files; every other line stays as it is."""
    with open(path, encoding="utf-8", newline="") as f:
        lines = f.readlines()
    first = next(i for i, line in enumerate(lines) if line.startswith("Files (path")) + 1
    for credit in credits:
        line, dst = credit_line(*credit), credit[0]
        paths = [other.split(" | ")[0] for other in lines[first:]]
        if dst in paths:
            lines[first + paths.index(dst)] = line
        else:
            lines.insert(first + sum(other < dst for other in paths), line)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.writelines(lines)


# Output path -> path inside the Juhani Junkala SFX pack.
PACK = {
    "sfx/combat/swing_sword_1.ogg": "Weapons/Melee/sfx_wpn_sword1.wav",
    "sfx/combat/swing_sword_2.ogg": "Weapons/Melee/sfx_wpn_sword2.wav",
    "sfx/combat/swing_sword_3.ogg": "Weapons/Melee/sfx_wpn_sword3.wav",
    "sfx/combat/punch_1.ogg": "Weapons/Melee/sfx_wpn_punch1.wav",
    "sfx/combat/punch_2.ogg": "Weapons/Melee/sfx_wpn_punch2.wav",
    "sfx/combat/punch_3.ogg": "Weapons/Melee/sfx_wpn_punch3.wav",
    "sfx/combat/staff_cast_1.ogg": "Weapons/Lasers/sfx_wpn_laser3.wav",
    "sfx/combat/staff_cast_2.ogg": "Weapons/Lasers/sfx_wpn_laser5.wav",
    "sfx/combat/hit_1.ogg": "General Sounds/Simple Damage Sounds/sfx_damage_hit1.wav",
    "sfx/combat/hit_2.ogg": "General Sounds/Simple Damage Sounds/sfx_damage_hit2.wav",
    "sfx/combat/hit_3.ogg": "General Sounds/Simple Damage Sounds/sfx_damage_hit3.wav",
    "sfx/combat/hit_4.ogg": "General Sounds/Simple Damage Sounds/sfx_damage_hit4.wav",
    "sfx/combat/crit_1.ogg": "General Sounds/Impacts/sfx_sounds_impact3.wav",
    "sfx/combat/crit_2.ogg": "General Sounds/Impacts/sfx_sounds_impact7.wav",
    "sfx/combat/monster_hurt_1.ogg": "General Sounds/Simple Damage Sounds/sfx_damage_hit6.wav",
    "sfx/combat/monster_hurt_2.ogg": "General Sounds/Simple Damage Sounds/sfx_damage_hit8.wav",
    "sfx/combat/monster_death_1.ogg": "Death Screams/Alien/sfx_deathscream_alien1.wav",
    "sfx/combat/monster_death_2.ogg": "Death Screams/Alien/sfx_deathscream_alien2.wav",
    "sfx/combat/monster_death_3.ogg": "Death Screams/Alien/sfx_deathscream_alien4.wav",
    "sfx/combat/boss_death.ogg": "Explosions/Long/sfx_exp_long1.wav",
    "sfx/combat/boss_telegraph.ogg": "General Sounds/Weird Sounds/sfx_sound_poweron.wav",
    "sfx/combat/boss_roar.ogg": "Death Screams/Robot/sfx_deathscream_robot1.wav",
    "sfx/combat/boss_enrage.ogg": "Explosions/Double/sfx_exp_double1.wav",
    "sfx/combat/projectile_impact_1.ogg": "Explosions/Shortest/sfx_exp_shortest_soft1.wav",
    "sfx/combat/projectile_impact_2.ogg": "Explosions/Shortest/sfx_exp_shortest_soft2.wav",
    "sfx/combat/skill_fire.ogg": "Explosions/Short/sfx_exp_short_soft3.wav",
    "sfx/combat/skill_lightning.ogg": "Weapons/Lasers/sfx_wpn_laser1.wav",
    "sfx/combat/skill_arcane.ogg": "Movement/Portals and Transitions/sfx_movement_portal2.wav",
    "sfx/combat/skill_earth.ogg": "Explosions/Clusters/sfx_exp_cluster1.wav",
    "sfx/combat/skill_shadow.ogg": "General Sounds/Weird Sounds/sfx_sound_depressurizing.wav",
    "sfx/combat/skill_guard.ogg": "General Sounds/Pause Sounds/sfx_sounds_pause2_in.wav",
    "sfx/combat/skill_nature.ogg": "General Sounds/High Pitched Sounds/sfx_sounds_high1.wav",
    "sfx/combat/player_hurt_1.ogg": "General Sounds/Negative Sounds/sfx_sounds_damage1.wav",
    "sfx/combat/player_hurt_2.ogg": "General Sounds/Negative Sounds/sfx_sounds_damage2.wav",
    "sfx/combat/player_death.ogg": "Death Screams/Human/sfx_deathscream_human1.wav",
    "sfx/combat/level_up.ogg": "General Sounds/Fanfares/sfx_sounds_fanfare1.wav",
    "sfx/world/jump_1.ogg": "Movement/Jumping and Landing/sfx_movement_jump1.wav",
    "sfx/world/jump_2.ogg": "Movement/Jumping and Landing/sfx_movement_jump2.wav",
    "sfx/world/land_1.ogg": "Movement/Jumping and Landing/sfx_movement_jump9_landing.wav",
    "sfx/world/land_2.ogg": "Movement/Jumping and Landing/sfx_movement_jump12_landing.wav",
    "sfx/world/harvest_break.ogg": "General Sounds/Impacts/sfx_sounds_impact11.wav",
    "sfx/world/loot_item.ogg": "General Sounds/Interactions/sfx_sounds_interaction1.wav",
    "sfx/world/loot_gold_1.ogg": "General Sounds/Coins/sfx_coin_single1.wav",
    "sfx/world/loot_gold_2.ogg": "General Sounds/Coins/sfx_coin_single3.wav",
    "sfx/world/loot_diamond.ogg": "General Sounds/Weird Sounds/sfx_sound_bling.wav",
    "sfx/world/door_open.ogg": "Movement/Opening Doors/sfx_movement_dooropen1.wav",
    "sfx/world/door_close.ogg": "Movement/Opening Doors/sfx_movement_dooropen3.wav",
    "sfx/world/build_break.ogg": "Explosions/Short/sfx_exp_short_soft5.wav",
    "sfx/systems/forge_charge.ogg": "General Sounds/Weird Sounds/sfx_sound_poweron.wav",
    "sfx/systems/forge_crack.ogg": "Explosions/Shortest/sfx_exp_shortest_hard2.wav",
    "sfx/systems/forge_shatter.ogg": "Explosions/Various/sfx_exp_various1.wav",
    "sfx/systems/enchant_roll.ogg": "Movement/Portals and Transitions/sfx_movement_portal3.wav",
    "sfx/systems/enchant_success.ogg": "General Sounds/Positive Sounds/sfx_sounds_powerup1.wav",
    "sfx/systems/enchant_fail.ogg": "General Sounds/Negative Sounds/sfx_sounds_negative1.wav",
    "sfx/systems/trade_buy.ogg": "General Sounds/Coins/sfx_coin_double1.wav",
    "sfx/systems/trade_sell.ogg": "General Sounds/Coins/sfx_coin_cluster1.wav",
    "sfx/systems/portal.ogg": "Movement/Portals and Transitions/sfx_movement_portal4.wav",
    "sfx/systems/airship.ogg": "Movement/Portals and Transitions/sfx_movement_portal5.wav",
    "sfx/ui/click.ogg": "General Sounds/Menu Sounds/sfx_menu_select1.wav",
    "sfx/ui/hover.ogg": "General Sounds/Menu Sounds/sfx_menu_move1.wav",
    "sfx/ui/open.ogg": "General Sounds/Pause Sounds/sfx_sounds_pause1_in.wav",
    "sfx/ui/close.ogg": "General Sounds/Pause Sounds/sfx_sounds_pause1_out.wav",
    "sfx/ui/error.ogg": "General Sounds/Negative Sounds/sfx_sounds_error1.wav",
    "sfx/ui/notify.ogg": "General Sounds/Simple Bleeps/sfx_sounds_Blip3.wav",
}

# Output path -> (author, title, page slug, source file, loop start s, loop end s, seam crossfade s). Every page states CC0.
# Loop end None keeps the whole file (an authored loop, or the death sting). Otherwise the crossfade takes the audio that
# follows the end point into the head; the points were picked where that audio matches the start.
OGA = "https://opengameart.org/content/"
MUSIC = {
    "music/menu.ogg": ("RandomMind", "Medieval: Exploration", "medieval-exploration", "Exploration_0.mp3", 1.15, 217.14, 0.3),
    "music/town.ogg": ("RandomMind", "Medieval: The Bard's Tale", "medieval-the-bards-tale", "Loop_The_Bards_Tale.wav", 0, None, 0),
    "music/temperate_day.ogg": ("RandomMind", "Medieval: Harvest Season", "medieval-harvest-season", "harvestseason.wav", 0.2, 196.03, 0.3),
    "music/temperate_night.ogg": ("CleytonKauffman", "Forest Whisper Theme", "forest-whisper-theme", "Forest Whisper.wav", 0, None, 0),
    "music/arid_day.ogg": ("KarateStudios", "Desert Overworld", "desert-overworld", "Desert Overworld.flac", 0.0, 51.69, 0.3),
    "music/arid_night.ogg": ("yd", "Desert Theme", "desert-theme", "caravan.ogg.ogg", 3.0, 76.20, 3.0),
    "music/cold_day.ogg": ("Synth-thetic", "Beyond the Frozen Veil", "beyond-the-frozen-veil", "Beyond the Frozen Veil (Loop).flac", 0, None, 0),
    "music/cold_night.ogg": ("RandomMind", "Fantasy: Rising Moon", "fantasy-rising-moon", "Rising_Moon_0.mp3", 0.5, 212.06, 3.0),
    "music/volcanic.ogg": ("Umplix", "Ambience of a Fallen Age: entering the volcano", "ambience-of-a-fallen-age", "entering_the_volcano.wav", 0.15, 120.14, 3.0),
    "music/calm_night.ogg": ("yd", "Dungeon Ambience", "dungeon-ambience", "dungeon002_0.ogg", 6.0, 193.96, 3.0),
    "music/combat.ogg": ("RandomMind", "Medieval: Battle", "medieval-battle", "battle_1.wav", 0.05, 61.19, 0.3),
    "music/boss.ogg": ("Umplix", "The Fire Dragon (loop v2)", "the-fire-dragon", "the_fire_dragon_loopv2.wav", 0.93, None, 0),
    "music/death_sting.ogg": ("CleytonKauffman", "Game Over Theme II (v1)", "game-over-theme-ii", "Game Over II ~ v1.wav", 0, None, 0),
}
STINGS = ("music/death_sting.ogg",)  # not streamed, so mono like every loaded clip


def find(root, name):
    for folder, _, files in os.walk(root):
        if name in files:
            return os.path.join(folder, name)
    raise FileNotFoundError(f"{name} is not under {root}")


def loop_cut(x, start, end, fade, sr=SR):
    """Cuts [start, end) out of x (samples x channels) so that it restarts without a seam."""
    s = seconds(start, sr)
    if end is None:
        return x[s:]
    e, f = seconds(end, sr), seconds(fade, sr)
    t = np.linspace(0, np.pi / 2, f)[:, None]
    y = x[s:e].copy()
    y[:f] = x[e:e + f] * np.cos(t) + x[s:s + f] * np.sin(t)
    return y


def encode_music(src, dst, channels, start, end, fade):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", src, "-ac", str(channels), "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    y = loop_cut(np.frombuffer(raw, "<f4").reshape(-1, channels), start, end, fade)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "f32le", "-ar", str(SR), "-ac", str(channels), "-i", "-",
                    "-c:a", "libvorbis", "-q:a", "8", dst], input=y.astype("<f4").tobytes(), check=True)


# --------------------------------------------------------------------------- encoding


def encode_array(x, path, sr, channels=1):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    channels = channels if x.ndim == 1 else x.shape[1]
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as tmp:
        tmp_path = tmp.name
    with wave.open(tmp_path, "wb") as w:
        w.setnchannels(channels)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes((np.repeat(pcm, channels) if x.ndim == 1 else pcm).tobytes())
    ffmpeg(tmp_path, path, ["-ac", str(channels), "-q:a", "3"])
    os.unlink(tmp_path)


def ffmpeg(src, dst, extra):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", src, *extra, "-c:a", "libvorbis", dst], check=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--synthesized", action="store_true", help="only the sounds with a seed of their own, only where missing")
    ap.add_argument("--force", metavar="PATH", help="with --synthesized: build this file again")
    ap.add_argument("--sfx-pack")
    ap.add_argument("--music")
    args = ap.parse_args()
    out = os.path.abspath(OUT)
    if args.synthesized or args.force:
        build_synthesized(out, args.force)
        return
    if not args.sfx_pack or not args.music:
        ap.error("--sfx-pack and --music are needed, or --synthesized")
    credits = []

    for dst, src in PACK.items():
        ffmpeg(os.path.join(args.sfx_pack, src), os.path.join(out, dst), ["-ac", "1", "-q:a", "3"])
        credits.append((dst, "Juhani Junkala", SFX_PACK_URL, CC0, "The Essential Retro Video Game Sound Effects Collection: " + os.path.basename(src)))

    for dst, (author, title, slug, name, start, end, fade) in MUSIC.items():
        encode_music(find(args.music, name), os.path.join(out, dst), 1 if dst in STINGS else 2, start, end, fade)
        note = f"{title}: {name}" + ("" if end is None and not start else " (trimmed to a seamless loop by Carbon)")
        credits.append((dst, author, OGA + slug, CC0, note))

    for dst, builder in PROCEDURAL.items():
        encode_array(builder(), os.path.join(out, dst), SR)
        credits.append((dst, "original, Carbon (procedural, tools/audio/build_audio_assets.py)", "-", CC0, "synthesized"))

    for dst, (builder, secs) in LOOPS.items():
        encode_array(ambience(builder, secs), os.path.join(out, dst), AMB_SR)
        credits.append((dst, "original, Carbon (procedural, tools/audio/build_audio_assets.py)", "-", CC0, "synthesized seamless loop"))

    credits.extend(build_seeded_file(out, dst) for dst in seeded_files() if dst != CAVE)

    for cue, builder in AMBIENCE.items():
        dst = f"ambience/{cue[4:]}.ogg"
        encode_array(ambience(builder), os.path.join(out, dst), AMB_SR)
        credits.append((dst, "original, Carbon (procedural, tools/audio/build_audio_assets.py)", "-", CC0, "synthesized seamless loop"))

    with open(os.path.join(out, "ATTRIBUTION.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("Carbon audio assets - attribution (ADR-057)\n")
        f.write("Every file below allows free commercial use and bundling. Regenerate with tools/audio/build_audio_assets.py.\n\n")
        f.write("Sources\n")
        f.write(f"  Juhani Junkala - The Essential Retro Video Game Sound Effects Collection [512 sounds] - {CC0} - {SFX_PACK_URL}\n")
        for author, title, slug in sorted({(m[0], m[1], m[2]) for m in MUSIC.values()}):
            f.write(f"  {author} - {title} - {CC0} - {OGA}{slug}\n")
        f.write(f"  original, Carbon - procedural sounds synthesized by tools/audio/build_audio_assets.py - {CC0}\n\n")
        f.write("Runtime libraries (not audio assets): OpenAL Soft (LGPL-2.0-or-later, dynamically loaded, replaceable), NVorbis (MIT), Silk.NET OpenAL bindings (MIT). See docs/technical/audio.md.\n\n")
        f.write("Files (path | author | source | license | note)\n")
        for credit in sorted(credits):
            f.write(credit_line(*credit))


if __name__ == "__main__":
    main()
