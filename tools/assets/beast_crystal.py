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


# The colours a cut stone breaks the light into.
FIRE = ("$rose", "$gold", "$mint", "$sky", "$violet")


def weaver():
    rig = Rig(
        "prism_weaver", build="crawler", designHeight=38.0, worldHeight=42.0, impactMaterial="chitin", arrival="rise",
        deathStyle="collapse", windupTremble=0.5, headTopOffset=37.0, accentColor="#F0ABFC",
        bonePivots=pivots(root=(0, 0), legLeft=(-7, -13), legRight=(7, -13), body=(0, -20), head=(0, -12),
                          headgear=(0, -28), armBack=(-5, -12), armFront=(5, -12), aura=(0, -24), cape=(0, -14),
                          tail=(-9, -18)),
        # In profile the gem sits behind on `tail` and the head leads.
        sideBonePivots=pivots(legLeft=(-2, -13), legRight=(1, -13), armBack=(6, -12), armFront=(8, -12),
                              tail=(-4, -15), head=(8, -13), cape=(16, -14), aura=(-9, -23)),
        palette={
            "outline": "#1C1233", "chitinDark": "#33215A", "chitin": "#54378A", "chitinLight": "#8563BE",
            "gemInk": "#2E1F66", "gemDeep": "#4B3FA8", "gem": "#8B7CF0", "gemLight": "#CFC4FF", "gemWhite": "#F6F3FF",
            "rose": "#F472B6", "gold": "#FCD34D", "mint": "#6EE7B7", "sky": "#67E8F9", "violet": "#C084FC",
            "eye": "#FDF4FF", "eyeDeep": "#E879F9", "fang": "#E0F2FE",
        },
        markers={"eyes": [{"x": -2.6, "y": -13.4}, {"x": 2.6, "y": -13.4}], "eyesSide": [{"x": 16.2, "y": -15.6}],
                 "crown": {"x": 0, "y": -40}, "eyeGlowColor": "#F5D0FE"},
        lights=[{"offsetX": 0, "offsetY": -24, "radius": 84, "color": "#D8B4FE", "intensity": 0.65,
                 "breathSeconds": 2.8, "windupScale": 2.0}],
    )
    rig.shadow(21, 4.2)

    def leg(view, bone, hip, knee, foot, far=False):
        dark = "$chitinDark" if far else "$chitin"
        view.limb(bone, hip, knee, 3.4, 2.4, dark, None if far else "$chitinLight")
        view.limb(bone, knee, foot, 2.6, 0, dark)
        x, y = knee
        view.poly(bone, [(x, y - 2.4), (x + 1.7, y), (x, y + 1.9), (x - 1.7, y)],
                  "$gemDeep" if far else "$gemLight", "$gemInk", 0.6)

    def gem(view, bone, cx, cy, w, h, lean=0.0):
        """A brilliant cut: a crown of facets round a table, a point below, each facet its own colour of the light."""
        top = [(cx - w * 0.45 + lean, cy - h * 0.55), (cx + w * 0.45 + lean, cy - h * 0.55)]
        girdle = [(cx - w, cy - h * 0.05), (cx + w, cy - h * 0.05)]
        low = [(cx - w * 0.55, cy + h * 0.38), (cx, cy + h * 0.55), (cx + w * 0.55, cy + h * 0.38)]
        view.poly(bone, [top[0], top[1], girdle[1], low[2], low[1], low[0], girdle[0]], "$gem", "$gemInk", 1.1)
        table = [(cx - w * 0.32 + lean, cy - h * 0.3), (cx + w * 0.32 + lean, cy - h * 0.3),
                 (cx + w * 0.48, cy + h * 0.02), (cx, cy + h * 0.2), (cx - w * 0.48, cy + h * 0.02)]
        view.poly(bone, [top[0], table[0], table[4], girdle[0]], "$gemLight")
        view.poly(bone, [top[0], top[1], table[1], table[0]], "$gemWhite")
        view.poly(bone, [top[1], girdle[1], table[2], table[1]], FIRE[3])
        view.poly(bone, [girdle[0], table[4], low[0]], FIRE[0])
        view.poly(bone, [girdle[1], low[2], table[2]], "$gemDeep")
        view.poly(bone, [table[4], table[3], low[1], low[0]], FIRE[4])
        view.poly(bone, [table[3], table[2], low[2], low[1]], FIRE[2])
        view.poly(bone, table, "$gem", "$gemInk", 0.6)
        view.poly(bone, [table[0], table[1], table[4]], "$gemLight")
        view.poly(bone, [table[4], table[2], table[3]], FIRE[1])
        view.line(bone, table[0][0], table[0][1], table[3][0], table[3][1], 0.8, "$gemWhite")

    def glints(view, spots):
        for (x, y, r), colour in zip(spots, FIRE * 2):
            view.poly("aura", [(x, y - r * 1.7), (x + r * 0.5, y), (x, y + r * 1.7), (x - r * 0.5, y)], colour)
            view.poly("aura", [(x - r * 1.7, y), (x, y - r * 0.5), (x + r * 1.7, y), (x, y + r * 0.5)], colour)

    def volley(view, x, y, turn):
        # The shards it looses, drawn on `cape` and there only while it looses them. `turn` 1 flies east.
        if turn:
            spots = ((-2, -5, 10, -3), (1, 0, 13, 0), (-2, 5, 10, 3))
        else:
            spots = ((-5, -1, -6, 8), (0, 1, 0, 11), (5, -1, 6, 8))
        for (ax, ay, dx, dy), colour in zip(spots, ("$sky", "$gemLight", "$rose")):
            shard(view, "cape", (x + ax, y + ay), (x + ax + dx, y + ay + dy), 3.6, colour, "$gemWhite", "$gemInk")

    def head_front(view):
        view.solid("head", [(-6.5, -17), (-3, -20), (3, -20), (6.5, -17), (5.4, -9), (2, -7), (-2, -7), (-5.4, -9)],
                   "$chitin", "$chitinLight", "$chitinDark", width=1.0)
        for x, y, r in ((-2.6, -13.4, 1.6), (2.6, -13.4, 1.6), (-4.6, -15.8, 1.0), (4.6, -15.8, 1.0),
                        (-1.2, -17, 0.75), (1.2, -17, 0.75)):
            view.oval("head", x, y, r, r, "$eyeDeep", "$outline", 0.5)
            view.oval("head", x - r * 0.25, y - r * 0.25, r * 0.5, r * 0.5, "$eye")
        for s in (-1, 1):
            view.poly("head", hull([(s * 1.2, -9), (s * 4.2, -9.4), (s * 2.2, -3.4)]), "$fang", "$gemInk", 0.6)

    def spurs(view, cx, cy, spread):
        for base, tip, w in (((cx - 5 * spread, cy), (cx - 11 * spread, cy - 7), 3.6),
                             ((cx, cy - 2), (cx + 0.5, cy - 10), 4.2), ((cx + 5 * spread, cy), (cx + 11 * spread, cy - 7), 3.6)):
            shard(view, "headgear", base, tip, w, "$gem", "$gemLight", "$gemInk")

    # ---- front and back ----
    for view, behind in ((rig.front, False), (rig.back, True)):
        for s, legs, arms in ((-1, "legLeft", "armBack"), (1, "legRight", "armFront")):
            leg(view, legs, (s * 7, -15), (s * 17, -29), (s * 22, -6), far=True)
            leg(view, legs, (s * 7, -13), (s * 20, -22), (s * 26, -1.5), far=not behind)
        if behind:
            head_front_far = [(-6, -19), (6, -19), (5, -12), (-5, -12)]
            view.solid("head", head_front_far, "$chitinDark")
        spurs(view, 0, -31, 1.0)
        if behind:
            for s, legs, arms in ((-1, "legLeft", "armBack"), (1, "legRight", "armFront")):
                leg(view, arms, (s * 5, -14), (s * 13, -17), (s * 13, -3), far=True)
            gem(view, "body", 0, -22, 13.5, 22)
            for s, legs in ((-1, "legLeft"), (1, "legRight")):
                leg(view, legs, (s * 6, -10), (s * 16, -14), (s * 19, 0.4))
        else:
            gem(view, "body", 0, -23, 13.5, 22)
            for s, legs, arms in ((-1, "legLeft", "armBack"), (1, "legRight", "armFront")):
                leg(view, legs, (s * 6, -11), (s * 16, -16), (s * 18, 0.4))
            head_front(view)
            for s, arms in ((-1, "armBack"), (1, "armFront")):
                leg(view, arms, (s * 4, -10), (s * 10, -15), (s * 8, 0.6))
    glints(rig.front, ((-17, -37, 1.6), (16, -40, 1.2), (21, -29, 0.9), (-22, -27, 1.0)))
    glints(rig.back, ((17, -37, 1.6), (-16, -40, 1.2), (-21, -29, 0.9)))
    volley(rig.front, 0, -12, 0)

    # ---- profile, facing east ----
    s = rig.side
    leg(s, "legLeft", (-2, -14), (-16, -28), (-24, -2), far=True)
    leg(s, "legLeft", (0, -14), (-7, -24), (-9, -1), far=True)
    leg(s, "legRight", (4, -14), (10, -27), (13, -1), far=True)
    leg(s, "armBack", (7, -13), (20, -23), (24, -1), far=True)
    spurs(s, -11, -31, 0.9)
    s.solid("tail", [(-7, -20), (1, -17), (1, -11), (-6, -11)], "$chitinDark")
    gem(s, "tail", -11, -23, 12.5, 22, lean=-2.0)
    # The near legs first: the head is carried over them, or it is lost among them.
    leg(s, "legLeft", (0, -11), (-15, -18), (-19, 0.4))
    leg(s, "legRight", (3, -11), (-3, -19), (-5, 0.8))
    leg(s, "legRight", (5, -11), (9, -17), (7, 0.8))
    s.solid("head", [(-1, -17), (7, -22), (15, -20.5), (19.5, -14.5), (15, -8), (4, -8)], "$chitin", "$chitinLight",
            "$chitinDark", width=1.1)
    for x, y, r in ((16.2, -15.6, 2.0), (12.4, -17.6, 1.4), (9.4, -18.8, 0.9)):
        s.oval("head", x, y, r, r, "$eyeDeep", "$outline", 0.5)
        s.oval("head", x - r * 0.25, y - r * 0.25, r * 0.5, r * 0.5, "$eye")
    s.poly("head", [(14, -10), (19.4, -12), (18.4, -2.8)], "$fang", "$gemInk", 0.6)
    leg(s, "armFront", (6, -9), (20, -10), (23, 0.6))
    glints(s, ((-22, -38, 1.6), (-2, -41, 1.2), (6, -33, 0.9), (-26, -26, 1.0)))
    volley(s, 17, -13, 1)

    rig.clips = gestures(
        ("snap_claws", "sidle"), ("body", "head", "headgear", "tail", "armBack", "armFront", "legLeft", "legRight",
                                 "aura"), head=("head",)) | weaver_fall() | weaver_clips()
    return rig


def weaver_fall():
    """It dies as a spider does on stone: the legs give way outwards and the gem comes down on them and cracks over."""
    def fall(sign):
        def at(t, share, turn, ease=None):
            return key(t, {
                "body headgear": pose(dy=11 * share, rot=turn),
                "tail": pose(dy=11 * share, rot=-turn),
                "head": pose(dy=6.5 * share),
                "legLeft armBack": pose(dy=7 * share, rot=10 * share, sx=1 + 0.22 * share, sy=1 - 0.55 * share),
                "legRight armFront": pose(dy=7 * share, rot=-10 * share, sx=1 + 0.22 * share, sy=1 - 0.55 * share),
                "aura cape": pose(sx=1 - share, sy=1 - share),
            }, ease)

        return once(1.0, [at(0, 0, 0), at(0.34, 0.35, sign * 4, "in"), at(0.66, 1.08, sign * 16), at(1, 1.0, sign * 13)])

    return {"fallen_front": fall(-1), "fallen_back": fall(1)}


def weaver_clips():
    def frame(t, lift=0.0, dx=0.0, gem_at=(0, 0, 0, 1.0), head=(0, 0), arms=(0, 0), legs=(0, 0), leg_lift=(0, 0),
              glint=(1.0, 0), shot=(0, 0, 0.0), ease=None):
        # `gem_at` is (dx, dy, turn, size) of the gem; `arms` is (turn, lift) of the two front legs, mirrored.
        gx, gy, turn, size = gem_at
        return key(t, {
            "body": pose(dx * 0.2, lift + gy, 0, size, size),
            "headgear": pose(dx * 0.2, lift + gy - (size - 1) * 10, 0, size, size),
            "tail": pose(dx + gx, lift + gy, turn, size, size),
            "head": pose(dx + head[0], lift + head[1], 0),
            "armFront": pose(dx, arms[1], -arms[0]),
            "armBack": pose(dx, arms[1], arms[0]),
            "legLeft": pose(dx * 0.4, leg_lift[0], legs[0]),
            "legRight": pose(dx * 0.4, leg_lift[1], legs[1]),
            "aura": pose(0, lift + glint[1], 0, glint[0], glint[0]),
            "cape": pose(shot[0], shot[1], 0, shot[2], shot[2]),
        }, ease)

    idle = loop(2.4, [
        frame(0),
        frame(0.25, lift=0.5, glint=(1.06, -0.8)),
        frame(0.5, lift=0.9, gem_at=(0, -0.4, 2, 1.03), head=(0, 0.5), glint=(0.94, 0), arms=(3, -1)),
        frame(0.75, lift=0.4, glint=(1.04, 0.6)),
        frame(1),
    ])
    walk = loop(0.5, [
        frame(0, legs=(9, 9), leg_lift=(0, -2.6), arms=(8, -2)),
        frame(0.25, lift=-1.0),
        frame(0.5, legs=(-9, -9), leg_lift=(-2.6, 0), arms=(-6, 0)),
        frame(0.75, lift=-1.0),
        frame(1, legs=(9, 9), leg_lift=(0, -2.6), arms=(8, -2)),
    ], stride=26)
    stab = once(0.6, [
        frame(0),
        frame(0.25, lift=-1.5, dx=-1.5, arms=(34, -5), gem_at=(-1, 0, -5, 1.0), head=(-1, -1.5)),
        frame(0.44, lift=-4, dx=-3, arms=(58, -9), gem_at=(-2, 1, -10, 1.02), head=(-1.5, -3), legs=(-4, 4)),
        frame(0.56, lift=2.6, dx=5, arms=(-20, 3), gem_at=(1, -2, 10, 1.0), head=(3, 2.4), legs=(8, -8), ease="out"),
        frame(0.72, lift=2.2, dx=4.4, arms=(-16, 2.6), gem_at=(1, -1.4, 7, 1.0), head=(2.4, 2), legs=(6, -6)),
        frame(1),
    ], marks=(0.44, 0.56, 0.72))
    # It raises the gem, fills it with light and looses a fan of shards.
    loose = once(1.0, [
        frame(0),
        frame(0.25, lift=1.2, gem_at=(-1, -3, -8, 1.08), glint=(1.3, -2), arms=(14, -1)),
        frame(0.46, lift=2.2, dx=-2, gem_at=(-2, -6, -16, 1.24), head=(0, 1), glint=(1.6, -3), arms=(24, -2),
              legs=(5, -5)),
        frame(0.54, lift=1.6, dx=-1, gem_at=(-1, -5, -10, 1.2), glint=(1.5, -2), shot=(0, 0, 0.7), arms=(20, -2)),
        frame(0.64, lift=-0.5, dx=-3, gem_at=(3, 1, 14, 0.9), head=(-1.5, 0), glint=(1.9, 0), shot=(2, 1, 1.5),
              arms=(-8, 0), legs=(-6, 6), ease="out"),
        frame(0.78, dx=-2, gem_at=(1.5, 0.4, 6, 0.96), glint=(1.4, 0), shot=(5, 2, 1.9), arms=(-4, 0)),
        frame(1),
    ], marks=(0.46, 0.64, 0.78))
    return {"idle": idle, "walk": walk, "attack": stab, "attack_cast": loose}


if __name__ == "__main__":
    stag().write()
    weaver().write()
