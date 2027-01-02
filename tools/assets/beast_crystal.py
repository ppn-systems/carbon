#!/usr/bin/env python3
"""Draws the two beasts of the Crystal Forest: `python3 -I tools/assets/beast_crystal.py` from anywhere.

The shard stag is a stag whose antlers and mane are crystal. The prism weaver is a spider whose body is one cut crystal
that breaks the light into colours. The script writes resources/art/monsters/shard_stag.cvg.json and
prism_weaver.cvg.json whole.
"""

import math
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

from rig_shapes import Rig, gestures, hull, key, loop, once, pivots, pose, sprawl  # noqa: E402


def shard(view, bone, base, tip, width, colour="$crystal", facet="$crystalLight", outline="$crystalInk", tag=None):
    """A spike of crystal: its body with the line around it, and the facet that catches the light."""
    dx, dy = tip[0] - base[0], tip[1] - base[1]
    d = math.hypot(dx, dy) or 1.0
    px, py = -dy / d * width / 2, dx / d * width / 2
    shoulder = (base[0] + dx * 0.62, base[1] + dy * 0.62)
    left = [(base[0] + px * 0.7, base[1] + py * 0.7), (shoulder[0] + px, shoulder[1] + py), tip]
    right = [(shoulder[0] - px, shoulder[1] - py), (base[0] - px * 0.7, base[1] - py * 0.7)]
    view.poly(bone, hull(left + right), colour, outline, 0.7, tag=tag)
    # The facet on the side the light comes from.
    lit = left if (px + py) < 0 else [tip, right[0], right[1]]
    view.poly(bone, hull([lit[0], lit[1], lit[2], base] if len(lit) == 3 else lit + [base]), facet, tag=tag)


def stag():
    rig = Rig(
        "shard_stag", build="beast", designHeight=52.0, worldHeight=54.0, impactMaterial="stone", arrival="leap",
        deathStyle="collapse", windupTremble=0.4, headTopOffset=52.0, accentColor="#A5B4FC",
        # Front and back draw the head on `head`; the profile draws neck and head on `cape`, which bows without tipping
        # the front view's head to a side.
        # The trunk of the front and back views is on `headgear`: a lunge slides `body` forward in profile, which would
        # slide those two sideways.
        bonePivots=pivots(root=(0, 0), legLeft=(-7, -17), legRight=(7, -17), body=(0, -20), armBack=(-4, -17),
                          armFront=(4, -17), head=(0, -28), headgear=(0, -20), cape=(7, -24), tail=(-14, -24),
                          aura=(0, -30)),
        sideBonePivots=pivots(legLeft=(-12, -19), legRight=(-10, -19), armBack=(7, -19), armFront=(9, -19),
                              tail=(-15, -25)),
        palette={
            "outline": "#141833", "coatDark": "#2B3260", "coat": "#454F8C", "coatLight": "#6C79BA",
            "belly": "#A9B1DA", "hoof": "#7DD3E8", "crystalInk": "#2E1F66", "crystal": "#8B7CF0",
            "crystalLight": "#D6CCFF", "ice": "#5FD8EE", "iceLight": "#D5FAFF", "eye": "#E0FBFF", "socket": "#0E1024",
        },
        markers={"eyes": [{"x": -3.2, "y": -36}, {"x": 3.2, "y": -36}], "eyesSide": [{"x": 17.4, "y": -37}],
                 "crown": {"x": 0, "y": -55}, "eyeGlowColor": "#A5F3FC"},
        lights=[{"offsetX": 0, "offsetY": -42, "radius": 80, "color": "#A5B4FC", "intensity": 0.6,
                 "breathSeconds": 3.0, "windupScale": 1.6}],
    )
    rig.shadow(15, 3.6)
    coat = ("$coat", "$coatLight", "$coatDark")
    ice = {"colour": "$ice", "facet": "$iceLight"}

    def leg(view, bone, hip, knee, foot, far=False):
        colours = ("$coatDark",) if far else coat
        view.limb(bone, hip, knee, 4.6, 2.8, *colours)
        view.limb(bone, knee, foot, 2.8, 2.2, *colours[:1])
        x, y = foot
        view.poly(bone, [(x - 1.6, y - 1.8), (x + 1.4, y - 1.8), (x + 2.2, y + 0.8), (x - 2.0, y + 0.8)], "$hoof",
                  "$outline", 0.7)

    def antlers(view, s, root_x, root_y, spread):
        """One antler: a beam of crystal with three tines. `s` is its side, `spread` how wide the view sees it."""
        a = (root_x, root_y)
        b = (root_x + s * 7 * spread, root_y - 6)
        c = (root_x + s * 10 * spread, root_y - 13)
        view.bar("head", a[0], a[1], b[0], b[1], 2.2, "$crystal", "$crystalInk", 0.7)
        view.bar("head", b[0], b[1], c[0], c[1], 1.8, "$crystal", "$crystalInk", 0.7)
        shard(view, "head", b, (b[0] + s * 9 * spread, b[1] - 3), 3.0)
        shard(view, "head", c, (c[0] + s * 5 * spread, c[1] - 7), 3.2, **ice)
        shard(view, "head", c, (c[0] - s * 3 * spread, c[1] - 6), 2.6)
        shard(view, "head", (root_x + s * 3 * spread, root_y - 2.6), (root_x + s * 1.5 * spread, root_y - 10), 2.4,
              **ice)

    # ---- front ----
    f = rig.front
    leg(f, "legLeft", (-7, -18), (-9, -9), (-8, -1.4), far=True)
    leg(f, "legRight", (7, -18), (9, -9), (8, -1.4), far=True)
    f.solid("headgear", [(-10, -26), (10, -26), (11, -18), (7, -12), (-7, -12), (-11, -18)], *coat, width=1.0)
    leg(f, "armBack", (-4.4, -17), (-4.8, -8), (-4.4, -0.8))
    leg(f, "armFront", (4.4, -17), (4.8, -8), (4.4, -0.8))
    f.solid("headgear", [(-5, -24), (5, -24), (3, -15), (0, -13), (-3, -15)], "$belly", outline=None)
    # The mane: a ruff of shards round the neck.
    for base, tip, w, more in (((-6, -27), (-16, -29), 4.6, {}), ((6, -27), (16, -29), 4.6, {}),
                               ((-5.5, -24), (-13, -19), 4.2, ice), ((5.5, -24), (13, -19), 4.2, ice),
                               ((-2.5, -23), (-6, -14), 3.8, {}), ((2.5, -23), (6, -14), 3.8, {}),
                               ((0, -23), (0, -11), 3.8, ice)):
        shard(f, "head", base, tip, w, **more)
    f.solid("head", [(-4, -34), (4, -34), (5.4, -24), (-5.4, -24)], *coat)
    for s in (-1, 1):
        antlers(f, s, s * 2.6, -41, 1.0)
        f.solid("head", hull([(s * 3.6, -39), (s * 11, -41.5), (s * 5, -35)]), *coat, width=0.8)
    # A long face, narrowing to a pale muzzle.
    f.solid("head", [(-5.4, -40), (-2, -42.5), (2, -42.5), (5.4, -40), (3, -30), (1.8, -26.5), (-1.8, -26.5),
                     (-3, -30)], *coat, width=1.0)
    f.poly("head", [(-2.4, -30), (2.4, -30), (1.8, -26.8), (-1.8, -26.8)], "$belly")
    f.oval("head", 0, -28.4, 1.5, 1.0, "$socket")
    for s in (-1, 1):
        f.oval("head", s * 3.2, -36, 1.6, 1.2, "$socket", turn=s * -20)
        f.oval("head", s * 3.2, -36, 0.9, 0.7, "$eye", turn=s * -20)
    shard(f, "head", (0, -37), (0, -46), 2.6, **ice)

    # ---- back ----
    b = rig.back
    for s in (-1, 1):
        antlers(b, s, s * 2.6, -41, 1.0)
        b.solid("head", hull([(s * 3.6, -39), (s * 11, -41.5), (s * 5, -35)]), "$coatDark", width=0.8)
    b.solid("head", [(-4.4, -39), (-2, -42), (2, -42), (4.4, -39), (5, -24), (-5, -24)], *coat)
    leg(b, "armBack", (-4.4, -17), (-4.8, -8), (-4.4, -1.4), far=True)
    leg(b, "armFront", (4.4, -17), (4.8, -8), (4.4, -1.4), far=True)
    b.solid("headgear", [(-10, -26), (-5, -30), (5, -30), (10, -26), (11, -17), (6, -12), (-6, -12), (-11, -17)], *coat,
            width=1.0)
    for base, tip, w, more in (((-4, -30), (-12, -35), 4.0, ice), ((4, -30), (12, -35), 4.0, ice),
                               ((0, -29), (0, -38), 4.4, {}), ((0, -25), (0, -31), 3.4, ice)):
        shard(b, "head", base, tip, w, **more)
    leg(b, "legLeft", (-7, -18), (-9, -9), (-8, -0.8))
    leg(b, "legRight", (7, -18), (9, -9), (8, -0.8))
    b.solid("tail", [(-3.4, -25), (3.4, -25), (2.2, -17), (0, -15), (-2.2, -17)], "$belly", "$iceLight", width=0.9)

    # ---- profile, facing east ----
    s = rig.side
    leg(s, "legLeft", (-12, -20), (-16, -10), (-13, -1.2), far=True)
    leg(s, "armBack", (7, -20), (7.6, -10), (7, -1.2), far=True)
    s.solid("tail", [(-14, -27), (-19.5, -30), (-18, -23), (-14, -22)], "$belly", "$iceLight", width=0.8)
    s.solid("body", [(-16, -25), (-11, -29), (3, -27.5), (11, -24), (10, -17), (4, -14), (-9, -15), (-15, -18)], *coat,
            width=1.1)
    s.solid("body", [(-7, -17), (6, -17), (3, -14.5), (-6, -15)], "$belly", outline=None)
    for x, y in ((-10, -23), (-5, -25), (-7, -20)):
        s.oval("body", x, y, 1.0, 0.8, "$coatLight")
    leg(s, "legRight", (-10, -20), (-13.5, -10), (-9, -0.8))
    s.limb("legRight", (-9, -25), (-11, -16), 7.5, 4.5, *coat)
    leg(s, "armFront", (9, -20), (11, -10), (10.5, -0.8))
    # Neck and head, with the mane of shards standing back from them.
    for base, tip, w, more in (((4, -26), (-7, -34), 4.6, {}), ((7, -29), (-3, -41), 4.8, ice),
                               ((10, -34), (2, -46), 4.4, {}), ((10, -23), (7, -12), 3.8, ice)):
        shard(s, "cape", base, tip, w, **more)
    s.limb("cape", (6, -22), (15, -37), 10, 6.4, *coat)
    s.line("cape", 11, -24, 16, -34, 1.4, "$belly")
    # The far antler, the ear, the head, then the near antler.
    shard(s, "cape", (13, -41), (16, -50), 3.0, "$crystalInk", "$crystal")
    shard(s, "cape", (13, -44), (22, -51), 2.6, "$crystalInk", "$crystal")
    s.solid("cape", [(13, -40), (7, -43.5), (12, -36)], "$coatDark", width=0.8)
    s.solid("cape", [(11.5, -38), (14, -42), (18, -41), (25, -35), (24.5, -32), (19, -31.5), (13, -33)], *coat,
            width=1.0)
    s.poly("cape", [(21.5, -36.4), (25, -35), (24.6, -32.2), (21, -32)], "$belly")
    s.oval("cape", 24.4, -34.4, 0.9, 0.9, "$socket")
    s.oval("cape", 17.4, -37, 1.6, 1.2, "$socket", turn=20)
    s.oval("cape", 17.6, -37, 0.9, 0.7, "$eye", turn=20)
    s.bar("cape", 14, -41, 10, -48, 2.4, "$crystal", "$crystalInk", 0.7)
    s.bar("cape", 10, -48, 4, -53, 2.0, "$crystal", "$crystalInk", 0.7)
    shard(s, "cape", (10, -48), (17, -54), 3.2, **ice)
    shard(s, "cape", (4, -53), (3, -62), 3.4)
    shard(s, "cape", (4.5, -53), (-6, -57), 3.2, **ice)
    shard(s, "cape", (12.5, -43.5), (19, -47), 2.6)
    # Glints that drift off the crystal.
    for view, spots in ((f, ((-19, -45), (20, -50), (-8, -56))), (b, ((19, -45), (-20, -50))),
                        (s, ((-12, -52), (22, -57), (-3, -45)))):
        for x, y in spots:
            view.poly("aura", [(x, y - 1.8), (x + 1.2, y), (x, y + 1.8), (x - 1.2, y)], "$iceLight")

    rig.clips = gestures(
        ("sniff", "stretch"), ("body", "headgear", "head", "cape", "tail", "legLeft", "legRight", "armBack", "armFront", "aura"),
        head=("head", "cape")) | sprawl(
        ("body", "headgear", "tail"), "cape", ("legLeft", "legRight", "armBack", "armFront"), drop=10, bow=46,
        extra=("aura",)) | stag_clips()
    for name in ("fallen_front", "fallen_back"):
        for frame in rig.clips[name]["tracks"]:
            frame["bones"]["head"] = {"dy": frame["bones"]["body"].get("dy", 0) * 1.25}
    return rig


def stag_clips():
    def frame(t, body=(0, 0, 0), bow=0.0, drop=0.0, neck=(0, 0), legs=(0, 0, 0, 0), lifts=(0, 0, 0, 0), tail=0.0,
              glint=(0, 0, 1.0), squash=1.0, ease=None):
        # `bow` lowers the neck of the profile (degrees); `drop` lowers the head of the front and back views.
        # `legs` and `lifts` are hind left, hind right, fore back, fore front.
        dx, dy, rot = body
        return key(t, {
            "body": pose(dx, dy, rot, 1.0, squash),
            "headgear": pose(0, dy, 0, 1.0, squash),
            "head": pose(0, dy + drop, 0, 1, 1 - drop * 0.012),
            "cape": pose(dx + neck[0], dy + neck[1], bow),
            "tail": pose(dx, dy, tail),
            "legLeft": pose(dx * 0.5, lifts[0], legs[0]),
            "legRight": pose(dx * 0.5, lifts[1], legs[1]),
            "armBack": pose(dx * 0.7, lifts[2], legs[2]),
            "armFront": pose(dx * 0.7, lifts[3], legs[3]),
            "aura": pose(glint[0], dy + glint[1], 0, glint[2], glint[2]),
        }, ease)

    idle = loop(3.2, [
        frame(0),
        frame(0.25, body=(0, 0.4, 0), bow=2, drop=0.5, glint=(0.6, -1, 1.02)),
        frame(0.5, body=(0, 0.7, 0), bow=7, drop=1.6, tail=14, glint=(0, -1.8, 1.04)),
        frame(0.75, body=(0, 0.3, 0), bow=0, drop=0.3, tail=-6, glint=(-0.6, -0.8, 1.02)),
        frame(1),
    ])
    walk = loop(0.9, [
        frame(0, body=(0, -0.3, 0), bow=3, legs=(20, -18, -18, 20), tail=10),
        frame(0.25, body=(0, -1.3, 0), bow=-2, drop=-0.8, lifts=(0, -2.6, -2.6, 0), glint=(0, -1, 1.02)),
        frame(0.5, body=(0, 0.5, 0), bow=4, legs=(-18, 20, 20, -18), tail=-8),
        frame(0.75, body=(0, -1.3, 0), bow=-2, drop=-0.8, lifts=(-2.6, 0, 0, -2.6), glint=(0, -1, 1.02)),
        frame(1, body=(0, -0.3, 0), bow=3, legs=(20, -18, -18, 20), tail=10),
    ], stride=42)
    # Close by, it lowers the antlers and throws them up.
    hook = once(0.65, [
        frame(0),
        frame(0.22, body=(-1, 0.8, -2), bow=26, drop=4, legs=(-6, -6, 4, 4), tail=10),
        frame(0.42, body=(-2.5, 1.8, -4), bow=52, drop=9, neck=(0, 1), legs=(-10, -10, 8, 8), tail=20, squash=0.95),
        frame(0.54, body=(4, -1.2, 6), bow=-26, drop=-6, neck=(2, -2), legs=(16, 16, -14, -20), tail=-18, squash=1.04,
              glint=(5, -3, 1.2), ease="out"),
        frame(0.72, body=(3, -0.6, 4), bow=-18, drop=-4, neck=(1.4, -1), legs=(10, 10, -10, -14), glint=(6, -2, 1.25)),
        frame(1),
    ], marks=(0.42, 0.54, 0.72))
    # The charge: it paws, drops the antlers level and drives in behind them.
    charge = once(1.0, [
        frame(0),
        frame(0.14, body=(-1, 0.6, -1), bow=30, drop=4, legs=(0, 0, 0, -30), lifts=(0, 0, 0, -3)),
        frame(0.26, body=(-3, 1.4, -2), bow=56, drop=9, legs=(-6, -6, 6, 18), tail=22, squash=0.95),
        frame(0.34, body=(-4, 2.0, -3), bow=68, drop=11, neck=(0, 1.5), legs=(-14, -12, 10, -34), lifts=(0, 0, 0, -3.4),
              tail=26, squash=0.93),
        frame(0.5, body=(5, -4.5, -6), bow=64, drop=8, neck=(1, 0), legs=(34, 26, -40, -46), lifts=(-4, -4, -6, -6),
              tail=30, glint=(-5, 0, 1.15), squash=1.04),
        frame(0.66, body=(10, 0.4, 5), bow=72, drop=12, neck=(3, 1), legs=(20, 14, -8, -12), tail=12,
              glint=(-9, 0, 1.25), squash=0.96, ease="out"),
        frame(0.8, body=(9, 0.2, 2), bow=30, drop=4, neck=(1, 0), legs=(6, 4, -4, -6), glint=(-6, -1, 1.1)),
        frame(1),
    ], marks=(0.34, 0.66, 0.8))
    return {"idle": idle, "walk": walk, "attack": hook, "attack_leap": charge}


if __name__ == "__main__":
    stag().write()
