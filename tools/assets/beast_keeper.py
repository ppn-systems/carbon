#!/usr/bin/env python3
"""Draws the boss of the Sea of Fire: root_fire_keeper, the last priest of the Root Fire.

The roots that fed the fire have grown into him: charred trunks for a body, open like a cage round the living flame,
root arms down to the ground and a broken ring of root over his hood.

Usage: python3 -I tools/assets/beast_keeper.py
"""

import math
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

from rig_shapes import Rig, gestures, hull, key, loop, once, pivots, pose  # noqa: E402

BARK = ("$bark", "$barkLight", "$barkDark")


def flame(view, bone, x, y, w, h, lean=0.0, tag=None, heart=True):
    tones = [(1.0, "$fire", "$fireDeep"), (0.66, "$fireLight", None)]
    if heart:
        tones.append((0.34, "$fireCore", None))
    for scale, colour, line in tones:
        ww, hh = w * scale, h * scale
        tongue = [(x - ww / 2, y - hh * 0.2), (x - ww * 0.3 + lean * scale, y - hh * 0.62),
                  (x + lean * scale * 1.5, y - hh), (x + ww * 0.42 + lean * scale * 0.5, y - hh * 0.5),
                  (x + ww / 2, y - hh * 0.18), (x + ww * 0.24, y), (x - ww * 0.24, y)]
        view.poly(bone, hull(tongue), colour, line, 0.7, tag=tag)


def root(view, bone, points, widths, far=False, outline="$outline"):
    """A root that bends through `points`, thinning as `widths` says; a width of 0 ends it in a point."""
    for i in range(len(points) - 1):
        tones = ("$barkDark", None, None) if far or widths[i] < 3.5 else \
            (BARK if widths[i] >= 8 else ("$bark", "$barkLight", None))
        view.limb(bone, points[i], points[i + 1], widths[i], widths[i + 1], *tones, outline=outline)


def crack(view, bone, points, tag, width=1.5):
    """A seam in the char where the fire shows through."""
    for (x, y), (x2, y2) in zip(points, points[1:]):
        view.line(bone, x, y, x2, y2, width, "$fireLight", tag=tag)


def rings(view):
    """The rings of fire it calls up from the ground, drawn on `aura` and there only while it casts."""
    for rx, ry, count, size in ((30.0, 8.0, 6, 10.0), (46.0, 12.0, 8, 7.8)):
        # A `ring` has no outline, so a wider dark one lies under it.
        for thickness, colour in ((3.2, "$fireDeep"), (1.6, "$fireLight")):
            view.shapes.append({"kind": "ring", "bone": "aura", "facing": view.facing, "x": 0, "y": -1, "rx": rx,
                                "ry": ry, "thickness": thickness, "color": colour})
        for i in range(count):
            a = math.tau * (i + 0.5) / count
            x, y = math.cos(a) * rx, -1 + math.sin(a) * ry
            flame(view, "aura", x, y + 1, size * 0.62, size * (1.25 if i % 2 else 0.95), lean=math.cos(a) * 1.6,
                  heart=False)


def burst(view, spots):
    """The ground that breaks under its slam, drawn on `cape`."""
    for i, (x, y) in enumerate(spots):
        view.oval("cape", x, y, 6.0, 2.0, "$fire", "$fireDeep", 0.7)
        flame(view, "cape", x, y, 8.0, 15.0 - (i % 2) * 4, lean=(x > 0) * 2 - 1)


def keeper():
    rig = Rig(
        "root_fire_keeper", build="giant", designHeight=80.0, worldHeight=86.0, impactMaterial="wood", arrival="burn",
        deathStyle="collapse", windupTremble=0.5, headTopOffset=82.0, accentColor="#FBBF24",
        bonePivots=pivots(root=(0, 0), legLeft=(-7, -28), legRight=(7, -28), body=(0, -30), armBack=(-16, -52),
                          armFront=(16, -52), head=(0, -58), headgear=(0, -62), tail=(0, -38), cape=(0, -1),
                          aura=(0, -1)),
        sideBonePivots=pivots(legLeft=(-5, -28), legRight=(4, -28), armBack=(-5, -53), armFront=(0, -52),
                              head=(3, -58), headgear=(0, -64), tail=(2, -38), body=(-1, -30)),
        palette={
            "outline": "#120B0C", "barkDark": "#21171A", "bark": "#3B2A2E", "barkLight": "#63474A",
            "ashDark": "#8A7B72", "ash": "#BFB0A2", "ashLight": "#E6DACB", "clothDark": "#4A1218", "cloth": "#7A1F26",
            "clothLight": "#A33A36", "gold": "#D9A53A", "goldLight": "#F8D77A", "fireDeep": "#9A2A0E",
            "fire": "#EA580C", "fireLight": "#FB923C", "fireCore": "#FEF08A", "eye": "#FDE047", "socket": "#160A08",
        },
        markers={"eyes": [{"x": -3.2, "y": -63}, {"x": 3.2, "y": -63}], "eyesSide": [{"x": 10.6, "y": -63}],
                 "crown": {"x": 0, "y": -90}, "eyeGlowColor": "#FDE047"},
        lights=[{"offsetX": 0, "offsetY": -42, "radius": 150, "color": "#FB923C", "intensity": 0.75,
                 "breathSeconds": 2.6, "windupScale": 1.6},
                {"offsetX": 0, "offsetY": -80, "radius": 70, "color": "#FBBF24", "intensity": 0.45,
                 "breathSeconds": 3.4, "windupScale": 1.4}],
    )
    rig.head["phasePalettes"] = {
        "phase2": {"eye": "#FFB020", "fireDeep": "#B45309", "fire": "#F59E0B", "fireLight": "#FCD34D",
                   "fireCore": "#FFFBEB"},
        "rage": {"eye": "#FF3B30", "fireDeep": "#7F0F0F", "fire": "#DC2626", "fireLight": "#FF5A36",
                 "fireCore": "#FFD5A0"},
    }
    rig.shadow(27, 6.0)

    def legs(view, sx, bone, far=False):
        """A bundle of roots for a leg, splaying where it meets the ground."""
        root(view, bone, [(sx * 6, -30), (sx * 14, -17), (sx * 20, -5), (sx * 28, 1)], (7.0, 5.0, 3.2, 0), far=far)
        root(view, bone, [(sx * 5, -29), (sx * 8, -15), (sx * 9, -2)], (9.0, 7.0, 6.0), far=far)
        root(view, bone, [(sx * 9, -4), (sx * 15, 1.6)], (4.4, 0), far=far)
        root(view, bone, [(sx * 8, -3), (sx * 4, 2.2)], (3.4, 0), far=far)

    def hand(view, bone, wrist, sx, far=False):
        x, y = wrist
        for dx, dy, w in ((-4.6, 9.0, 3.2), (0.4, 12.0, 3.6), (5.0, 8.4, 3.0)):
            root(view, bone, [(x, y), (x + dx * sx * 0.7, y + dy * 0.55), (x + dx * sx * 0.5, y + dy)], (w, w * 0.7, 0),
                 far=far)

    # ---- front and back ----
    for view, behind in ((rig.front, False), (rig.back, True)):
        # The broken ring over the head, behind everything.
        for sx in (-1, 1):
            root(view, "headgear", [(sx * 9, -56), (sx * 20, -64), (sx * 22, -76), (sx * 15, -85), (sx * 5, -89)],
                       (5.0, 4.4, 3.6, 2.8, 0))
            root(view, "headgear", [(sx * 21, -72), (sx * 29, -80)], (3.0, 0))
            root(view, "headgear", [(sx * 18, -81), (sx * 20, -90)], (2.6, 0))
            flame(view, "headgear", sx * 5, -88, 4.6, 8, lean=-sx * 1.4, heart=False)
            flame(view, "headgear", sx * 29, -79, 4.0, 7, lean=sx, heart=False)
        for sx, leg_bone in ((-1, "legLeft"), (1, "legRight")):
            legs(view, sx, leg_bone)
        # The dark inside of the cage, and the flame that lives in it.
        view.poly("body", [(-11, -52), (11, -52), (13, -40), (7, -29), (-7, -29), (-13, -40)], "$socket")
        flame(view, "tail", 0, -29, 19, 27, lean=2.0)
        for x, y, h, lean in ((-6, -31, 13, -2.6), (6.5, -32, 12, 2.8)):
            flame(view, "tail", x, y, 8, h, lean=lean)
        # The trunks that close round it, and the ribs that reach for each other without meeting.
        for sx in (-1, 1):
            root(view, "body", [(sx * 5, -27), (sx * 14, -36), (sx * 16, -46), (sx * 12, -57)], (8.0, 8.6, 9.0, 7.0))
            for y, reach, rise in ((-34, 4.4, -1.4), (-43, 6.0, -2.0), (-51, 4.4, 1.4)):
                root(view, "body", [(sx * 13.4, y), (sx * reach, y + rise)], (3.6, 0))
            crack(view, "body", [(sx * 10, -33), (sx * 14.6, -39), (sx * 13.4, -44)], "phase2")
            crack(view, "body", [(sx * 16.6, -47), (sx * 13, -52), (sx * 14, -56)], "phase2")
        # Hips, belt and the priest's stole.
        view.solid("body", [(-10, -31), (10, -31), (8, -25), (-8, -25)], *BARK, width=1.1)
        view.solid("body", [(-10.4, -31.6), (10.4, -31.6), (10, -28.6), (-10, -28.6)], "$gold", "$goldLight", None)
        if behind:
            # His cloak, torn at the hem.
            for x, drop in ((-5, -9), (1, -6), (6, -11)):
                view.poly("body", [(x - 4, -20), (x + 4, -20), (x + 1, drop)], "$cloth", "$outline", 1.0)
            view.solid("body", [(-7, -54), (7, -54), (10, -22), (8, -16), (-8, -16), (-10, -22)],
                       "$cloth", "$clothLight", "$clothDark", width=1.1)
            view.poly("body", [(0, -46), (4, -38), (0, -30), (-4, -38)], "$gold", "$outline", 0.6)
            view.poly("body", [(0, -42), (1.8, -38), (0, -34), (-1.8, -38)], "$fireCore")
        else:
            view.solid("body", hull([(-5.4, -29), (5.4, -29), (6.4, -13), (0, -8), (-6.4, -13)]),
                       "$cloth", "$clothLight", "$clothDark", width=1.0)
            view.poly("body", [(0, -25), (2.8, -20), (0, -15), (-2.8, -20)], "$gold", "$outline", 0.6)
        # Mantle on the shoulders: knots of root.
        for sx in (-1, 1):
            view.solid("body", hull([(sx * 7, -58), (sx * 14, -61), (sx * 21, -55), (sx * 18, -49), (sx * 9, -50)]),
                       *BARK, width=1.1)
            flame(view, "body", sx * 19, -56, 7, 17, lean=sx * 2.4, tag="rage")
            flame(view, "body", sx * 11, -60, 5, 12, lean=sx * 1.2, tag="rage")
        # Arms: root to the ground.
        for sx, arm in ((-1, "armBack"), (1, "armFront")):
            root(view, arm, [(sx * 16, -54), (sx * 26, -41), (sx * 26.5, -24)], (8.0, 6.2, 5.0))
            root(view, arm, [(sx * 25, -41), (sx * 33, -37)], (3.4, 0))
            hand(view, arm, (sx * 26.5, -24.6), sx)
            crack(view, arm, [(sx * 18, -50), (sx * 24.6, -42), (sx * 25.6, -33)], "phase2", 1.3)
            flame(view, arm, sx * 27, -40, 5, 11, lean=sx * 2, tag="rage")
        # The face under its hood.
        if behind:
            view.solid("head", [(-9, -68), (-4, -74), (4, -74), (9, -68), (8, -55), (0, -51), (-8, -55)],
                       "$cloth", "$clothLight", "$clothDark", width=1.2)
            view.line("head", 0, -72, 0, -54, 1.2, "$clothDark")
        else:
            view.solid("head", [(-9.4, -68), (-4, -75), (4, -75), (9.4, -68), (9, -56), (0, -52), (-9, -56)],
                       "$cloth", "$clothLight", "$clothDark", width=1.2)
            view.poly("head", [(-6.6, -68), (-3, -71), (3, -71), (6.6, -68), (6, -58), (0, -54), (-6, -58)], "$socket")
            view.solid("head", [(-5, -67.4), (5, -67.4), (4.4, -59.6), (1.8, -56.6), (-1.8, -56.6), (-4.4, -59.6)],
                       "$ash", "$ashLight", "$ashDark", width=0.8)
            for sx in (-1, 1):
                view.poly("head", [(sx * 5.2, -65.4), (sx * 1.2, -63.6), (sx * 1.6, -61.4), (sx * 4.6, -62)], "$socket")
                view.oval("head", sx * 3.1, -63, 1.1, 1.0, "$eye")
                view.line("head", sx * 3.4, -61, sx * 2.6, -57.6, 0.7, "$fireDeep")
            # A beard of fine roots falling over the top of the cage.
            for x, x2, y2, w in ((-2.6, -4.6, -46, 2.6), (0, 0.4, -43, 3.0), (2.6, 4.8, -47, 2.4)):
                root(view, "head", [(x, -57.4), (x2, y2)], (w, 0))
            view.poly("head", [(-1.4, -74), (1.4, -74), (0, -69.4)], "$gold", "$outline", 0.5)
        for x, y, h in ((-7, -71, 10), (0, -74, 14), (7, -71, 10)):
            flame(view, "head", x, y, 5, h, lean=x * 0.2, tag="rage")
        burst(view, ((-28, 0), (0, 4), (28, 0)))
        rings(view)

    # ---- profile, facing east ----
    s = rig.side
    # The ring seen edge on: two hooks of root that curl forward over the head.
    root(s, "headgear", [(-6, -58), (-16, -68), (-16, -80), (-7, -88), (4, -89)], (4.4, 4.0, 3.4, 2.6, 0),
               far=True)
    root(s, "headgear", [(-2, -60), (-11, -67), (-11, -78), (-3, -84), (10, -83)], (5.4, 4.6, 3.8, 2.8, 0))
    root(s, "headgear", [(-11, -75), (-22, -80)], (3.0, 0))
    root(s, "headgear", [(-6, -82), (-9, -92)], (2.6, 0))
    flame(s, "headgear", 10, -82, 4.6, 8, lean=2)
    flame(s, "headgear", -22, -79, 4.0, 7, lean=-1.6)
    flame(s, "headgear", 4, -88, 4.0, 7, lean=1.4)
    legs(s, -1, "legLeft", far=True)
    root(s, "armBack", [(-5, -54), (6, -40), (17, -28)], (7.0, 5.4, 4.4), far=True)
    hand(s, "armBack", (17, -28), 1, far=True)
    legs(s, 1, "legRight")
    s.poly("body", [(-9, -54), (6, -53), (13, -42), (7, -29), (-6, -29), (-11, -42)], "$socket")
    flame(s, "tail", 2.4, -29, 17, 26, lean=4.0)
    flame(s, "tail", 8, -32, 7, 12, lean=3.2)
    # His back is one bowed trunk; in front the ribs curve round and leave the fire open.
    root(s, "body", [(-4, -27), (-12, -38), (-13, -50), (-6, -59)], (9.0, 10.4, 11.0, 8.0))
    for y, x2, rise in ((-33, 11, -2), (-42, 15, -3), (-52, 11, -0.5)):
        root(s, "body", [(-9, y), (2, y + 3.4), (x2, y + rise)], (3.8, 3.0, 0))
    crack(s, "body", [(-8, -33), (-13, -41), (-11, -46)], "phase2")
    crack(s, "body", [(-14, -49), (-10, -55), (-7, -56)], "phase2")
    s.solid("body", [(-9, -31), (8, -31), (7, -25), (-7, -25)], *BARK, width=1.1)
    s.solid("body", [(-9.4, -31.6), (8.4, -31.6), (8, -28.6), (-9, -28.6)], "$gold", "$goldLight", None)
    s.solid("body", [(0, -29), (8, -29), (10, -12), (6, -8), (1, -14)], "$cloth", "$clothLight", "$clothDark")
    s.solid("body", hull([(-11, -60), (-3, -62), (3, -56), (-2, -50), (-14, -52)]), *BARK, width=1.1)
    flame(s, "body", -13, -56, 7, 18, lean=-4, tag="rage")
    flame(s, "body", -8, -61, 5, 13, lean=-2.4, tag="rage")
    s.solid("head", [(-5, -68), (1, -76), (9, -74), (13, -68), (11, -55), (3, -52), (-4, -57)],
            "$cloth", "$clothLight", "$clothDark", width=1.2)
    s.poly("head", [(6, -71), (11.4, -69), (13, -63), (10, -55.6), (5, -57)], "$socket")
    s.solid("head", [(7.6, -68), (11.8, -66.6), (12.8, -61), (10.4, -56.8), (7, -59)], "$ash", "$ashLight", "$ashDark",
            width=0.8)
    s.poly("head", [(8.4, -65.2), (12.4, -64), (12, -61.6), (9, -62)], "$socket")
    s.oval("head", 10.6, -63, 1.1, 1.0, "$eye")
    for x, x2, y2, w in ((7.4, 9, -45, 2.8), (9.6, 14, -49, 2.4)):
        root(s, "head", [(x, -58), (x2, y2)], (w, 0))
    for x, y, h in ((-4, -70, 11), (2, -75, 14), (8, -74, 9)):
        flame(s, "head", x, y, 5, h, lean=-2.4, tag="rage")
    root(s, "armFront", [(-3, -53), (-13, -39), (-6, -24)], (8.4, 6.4, 5.0))
    root(s, "armFront", [(-12.4, -40), (-20, -36)], (3.4, 0))
    hand(s, "armFront", (-6, -24.4), 1)
    crack(s, "armFront", [(-5, -50), (-11.6, -40), (-9, -32)], "phase2", 1.3)
    flame(s, "armFront", -13, -40, 5, 11, lean=-2, tag="rage")
    burst(s, ((10, 3), (25, -1), (39, 2)))
    rings(s)

    rig.clips = gestures(("roll_shoulders", "look_round"),
                         ("body", "head", "headgear", "tail", "armBack", "armFront", "legLeft", "legRight"),
                         head=("head", "headgear")) | keeper_fall() | keeper_clips()
    return rig


def keeper_fall():
    """The fire goes out and the roots that held him up give way: he sinks where he stood, head bowed."""
    def fall(sign):
        def at(t, share, out, ease=None):
            return key(t, {
                "body": pose(dy=24 * share, rot=sign * 9 * share),
                "head": pose(dx=sign * 7 * share, dy=35 * share, rot=sign * 34 * share),
                "headgear": pose(dx=sign * 16 * share, dy=46 * share, rot=sign * 38 * share),
                "tail": pose(dy=20 * share, sx=1 - out, sy=1 - out),
                "armBack": pose(dy=23 * share, rot=52 * share),
                "armFront": pose(dy=23 * share, rot=-52 * share),
                "legLeft": pose(dy=12 * share, sx=1 + 0.3 * share, sy=1 - 0.46 * share),
                "legRight": pose(dy=12 * share, sx=1 + 0.3 * share, sy=1 - 0.46 * share),
                "aura cape": pose(sx=0, sy=0),
            }, ease)

        return once(1.4, [at(0, 0, 0), at(0.3, 0.25, 0.1, "in"), at(0.62, 1.06, 0.55, "in"), at(0.82, 0.97, 0.85),
                          at(1, 1.0, 1.0)])

    return {"fallen_front": fall(-1), "fallen_back": fall(1)}


def keeper_clips():
    def frame(t, lift=0.0, dx=0.0, tilt=0.0, head=(0, 0, 0), near=(0, 0, 0), far=(0, 0, 0), fire=(1.0, 0.0),
              crown=(0, 0, 0), legs=(0, 0), rings=0.0, burst=0.0, ease=None):
        # `near` is `armFront` (the right of the front view) and `far` `armBack`, as (turn, dx, dy).
        size, sway = fire
        return key(t, {
            "body": pose(dx, lift, tilt),
            "head": pose(dx + head[0], lift + head[1], head[2]),
            "headgear": pose(dx + crown[0], lift + crown[1], crown[2]),
            "tail": pose(dx + sway, lift, 0, size, size),
            "armFront": pose(dx + near[1], lift + near[2], near[0]),
            "armBack": pose(dx + far[1], lift + far[2], far[0]),
            "legLeft": pose(dx * 0.3, legs[0]),
            "legRight": pose(dx * 0.3, legs[1]),
            "aura": pose(0, 0, 0, rings, rings),
            "cape": pose(0, 0, 0, burst, burst),
        }, ease)

    idle = loop(3.0, [
        frame(0),
        frame(0.25, lift=0.6, fire=(1.07, 0.6), crown=(0, -0.5, 0)),
        frame(0.5, lift=1.1, head=(0, 0.6, 0), near=(-3, 0, 0), far=(3, 0, 0), fire=(0.94, 0), crown=(0, -1.0, 0)),
        frame(0.75, lift=0.5, fire=(1.05, -0.6), crown=(0, -0.4, 0)),
        frame(1),
    ])
    walk = loop(1.4, [
        frame(0, tilt=-2.5, near=(13, 0, 0), far=(13, 0, 0), legs=(0, -6)),
        frame(0.25, lift=1.8, head=(0.8, 0.5, 3), fire=(1.08, -1.5), crown=(-1, 0, -3)),
        frame(0.5, tilt=2.5, near=(-13, 0, 0), far=(-13, 0, 0), legs=(-6, 0)),
        frame(0.75, lift=1.8, head=(-0.8, 0.5, -3), fire=(0.95, 1.5), crown=(1, 0, 3)),
        frame(1, tilt=-2.5, near=(13, 0, 0), far=(13, 0, 0), legs=(0, -6)),
    ], stride=30)
    # The sweep: the right arm is drawn across and back, then flung wide in one long arc.
    sweep = once(1.1, [
        frame(0),
        frame(0.25, dx=-1, tilt=-3, near=(44, -2, -1), far=(18, 0, 0), head=(-1, 0, -4), fire=(1.08, -1)),
        frame(0.45, dx=-2.5, lift=1, tilt=-6, near=(72, -4, -2), far=(30, 0, -1), head=(-2, 0, -6), fire=(1.15, -2)),
        frame(0.53, dx=2, tilt=2, near=(-20, 2, 2), far=(8, 0, 0), head=(1, 1, 4), fire=(1.2, 2), ease="in"),
        frame(0.62, dx=5, lift=1.6, tilt=7, near=(-102, 6, -1), far=(-22, 0, 0), head=(3, 1.5, 10), fire=(1.25, 3),
              crown=(2, 0, 5), ease="out"),
        frame(0.76, dx=4, lift=1, tilt=5, near=(-88, 5, 0), far=(-16, 0, 0), head=(2, 1, 7), fire=(1.1, 2)),
        frame(1),
    ], marks=(0.45, 0.62, 0.76))
    # The slam: both arms high, then the whole weight of him into the ground.
    slam = once(1.4, [
        frame(0),
        frame(0.25, lift=-1, near=(-96, 0, -4), far=(96, 0, -4), head=(0, -1, 0), fire=(1.15, 0)),
        frame(0.5, lift=-5, near=(-158, -3, -9), far=(158, 3, -9), head=(0, -3, 0), crown=(0, -5, 0), fire=(1.35, 0),
              legs=(-1, -1)),
        frame(0.6, lift=9, near=(-30, -2, 5), far=(30, 2, 5), head=(0, 4, 0), crown=(0, 11, 0), fire=(0.9, 0),
              burst=1.0, ease="in"),
        frame(0.72, lift=8, near=(-26, -2, 4), far=(26, 2, 4), head=(0, 3, 0), crown=(0, 8, 0), fire=(1.2, 0),
              burst=1.35, ease="out"),
        frame(0.86, lift=3, near=(-12, 0, 2), far=(12, 0, 2), head=(0, 1, 0), crown=(0, 2, 0), burst=0.9),
        frame(1),
    ], marks=(0.5, 0.6, 0.86))
    # The spell: he lifts the fire out of his own chest, and the ground answers in rings.
    spell = once(1.8, [
        frame(0),
        frame(0.25, lift=-1.5, near=(-52, 2, -2), far=(52, -2, -2), head=(0, -1.5, 0), fire=(1.3, 0),
              crown=(0, -3, 0), rings=0.25),
        frame(0.5, lift=-3.5, near=(-118, 2, -4), far=(118, -2, -4), head=(0, -3, 0), fire=(1.65, 0),
              crown=(0, -7, 0), rings=0.45),
        frame(0.64, lift=2, near=(-74, 4, 0), far=(74, -4, 0), head=(0, 2, 0), fire=(0.75, 0), crown=(0, 0, 0),
              rings=1.1, ease="out"),
        frame(0.8, lift=1, near=(-68, 3, 0), far=(68, -3, 0), head=(0, 1, 0), fire=(1.0, 0), rings=1.3),
        frame(0.9, near=(-30, 1, 0), far=(30, -1, 0), fire=(1.05, 0), rings=1.0),
        frame(1),
    ], marks=(0.5, 0.64, 0.8))
    return {"idle": idle, "walk": walk, "attack": sweep, "attack_slam": slam, "attack_spell": spell}


if __name__ == "__main__":
    keeper().write()
