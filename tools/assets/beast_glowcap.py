#!/usr/bin/env python3
"""Draws the two beasts of the Glowcap Forest: `python3 -I tools/assets/beast_glowcap.py` from anywhere.

The glowcap brute is a broad walker of root and rind under a wide, flat mushroom cap whose gills are lit. The spore
drifter is a floating pod with a light inside and threads trailing under it. The script writes
resources/art/monsters/glowcap_brute.cvg.json and spore_drifter.cvg.json whole.
"""

import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

from rig_shapes import Rig, gestures, hull, key, loop, once, pivots, pose  # noqa: E402


def brute():
    rig = Rig(
        "glowcap_brute", build="giant", designHeight=52.0, worldHeight=58.0, impactMaterial="wood", arrival="rise",
        deathStyle="topple", windupTremble=0.5, headTopOffset=51.0, accentColor="#5EEAD4",
        # The arms of the profile hang on `tail` (near) and `cape` (far), which no other view draws, so that a blow can
        # bring both down in front while the front view brings its two together.
        bonePivots=pivots(root=(0, 0), legLeft=(-6, -12), legRight=(6, -12), body=(0, -18), armBack=(-12, -28),
                          armFront=(12, -28), head=(0, -28), headgear=(0, -34), cape=(0, -28), tail=(0, -28),
                          aura=(0, -26)),
        sideBonePivots=pivots(legLeft=(-9, -12), legRight=(0, -12), cape=(3, -28), tail=(-4, -28)),
        palette={
            "outline": "#1A0F08", "barkDark": "#45291A", "bark": "#6F4A2C", "barkLight": "#9B7146",
            "rind": "#C9B48A", "rindDark": "#8F7650", "rindLight": "#EADBB2",
            "capDark": "#14505F", "cap": "#1F7E8C", "capLight": "#38AEB0", "gill": "#6FE7C8", "gillDark": "#2E9C8E",
            "glow": "#B8FFE9", "moss": "#4F7A2E", "mossLight": "#7FAE3E", "socket": "#12201C", "eye": "#CFFFF0",
        },
        markers={"eyes": [{"x": -3.6, "y": -29.2}, {"x": 3.6, "y": -29.2}], "eyesSide": [{"x": 11.9, "y": -29.1}],
                 "crown": {"x": 0, "y": -52}, "eyeGlowColor": "#A7FFE4"},
        lights=[{"offsetX": 0, "offsetY": -38, "radius": 96, "color": "#6FE7C8", "intensity": 0.6,
                 "breathSeconds": 3.4, "windupScale": 1.5}],
    )
    rig.shadow(20, 4.4)
    bark = ("$bark", "$barkLight", "$barkDark")
    rind = ("$rind", "$rindLight", "$rindDark")
    cap = ("$cap", "$capLight", "$capDark")

    def leg(view, bone, x, toe):
        view.solid(bone, [(x - 4, -15), (x + 4, -15), (x + 4.6, -3), (x - 4.6, -3)], *bark)
        # Root toes splayed on the ground.
        view.solid(bone, [(x - 3, -5), (x + 3, -5), (x + max(toe * 7, -toe * 5), 0.6), (x + min(toe * 7, -toe * 5), 0.6)], *bark[:1], dark="$barkDark")
        view.line(bone, x - 1, -13, x - 2, -4, 0.9, "$barkDark")

    def arm(view, bone, s):
        # Shoulder knot, a forearm that swells towards the ground and a fist of knotted root. `s` is the side.
        view.solid(bone, [(s * 10, -31), (s * 16, -30), (s * 20.5, -17), (s * 13, -16)], "$bark", dark="$barkDark")
        view.solid(bone, [(s * 13.5, -19), (s * 20.5, -20), (s * 24, -8), (s * 15, -7)], *bark)
        view.line(bone, s * 14, -28, s * 17, -18, 0.9, "$barkDark")
        view.solid(bone, [(s * 14, -9.5), (s * 22, -11), (s * 25.5, -6), (s * 23, -2), (s * 16, -1.6), (s * 13.5, -5)],
                   *bark)
        for tip in (16, 22):
            view.poly(bone, [(s * (tip - 1.8), -3), (s * (tip + 1.4), -3), (s * (tip + 0.6), 1)], "$barkDark",
                      "$outline", 0.7)
        for x, y, r in ((12, -31, 3.2), (16, -29.5, 2.4)):
            view.oval(bone, s * x, y, r, r * 0.8, "$moss", "$outline", 0.7)
            view.oval(bone, s * x - r * 0.25, y - r * 0.25, r * 0.5, r * 0.35, "$mossLight")

    def dome(view, points, ridge):
        view.solid("headgear", hull(points), *cap, width=1.1, lit=0.34, shade=0.3)
        for x, y, r in ridge:
            view.oval("headgear", x, y, r * 1.25, r * 0.85, "$gill", "$capDark", 0.7)
            if r > 1.8:
                view.oval("headgear", x - r * 0.25, y - r * 0.2, r * 0.55, r * 0.35, "$glow")

    # ---- front ----
    f = rig.front
    leg(f, "legLeft", -7, -1)
    leg(f, "legRight", 7, 1)
    # A trunk wider at the shoulders, with a pale rind belly split by roots.
    f.solid("body", [(-14, -31), (14, -31), (12, -18), (8, -10), (-8, -10), (-12, -18)], *bark, width=1.1)
    f.solid("body", [(-6.5, -27), (6.5, -27), (5.5, -14), (0, -11.5), (-5.5, -14)], *rind, outline="$barkDark")
    for x0, y0, x1, y1 in ((-11, -28, -8, -13), (10, -29, 8.5, -14), (-6, -25, -2, -19), (-2, -19, -3.5, -12),
                           (5, -24, 2, -17), (2, -17, 3, -12)):
        f.line("body", x0, y0, x1, y1, 1.1, "$barkDark")
    f.oval("body", 0.4, -20.5, 1.5, 2.0, "$gill", "$barkDark", 0.6)
    f.oval("body", 0.1, -21, 0.6, 0.8, "$glow")
    f.solid("body", [(-10, -12), (10, -12), (8, -8), (-8, -8)], "$barkDark", outline="$outline", width=0.8)
    for x in (-6, -1.5, 3.5):
        f.poly("body", [(x, -9), (x + 2.6, -9), (x + 0.6, -4.5)], "$moss", "$outline", 0.6)
    # The face: a pale stem in the shade of the cap, deep sockets, a mouth of split rind.
    f.solid("head", [(-8.5, -35), (8.5, -35), (7.5, -25), (3.5, -22.5), (-3.5, -22.5), (-7.5, -25)], *rind)
    f.poly("head", [(-8, -35), (8, -35), (7.7, -31.5), (-7.7, -31.5)], "$rindDark")
    for s in (-1, 1):
        f.oval("head", s * 3.6, -29.3, 2.2, 1.9, "$socket")
        f.oval("head", s * 3.6, -29.2, 1.15, 1.05, "$eye")
        f.line("head", s * 1.2, -32.2, s * 6.4, -31.2, 1.2, "$barkDark")
    f.poly("head", [(-4, -25.8), (4, -25.8), (2.4, -23.8), (-2.4, -23.8)], "$socket")
    for x in (-2.4, 0, 2.4):
        f.poly("head", [(x - 0.8, -25.8), (x + 0.8, -25.8), (x, -24.2)], "$rindLight")
    arm(f, "armBack", -1)
    arm(f, "armFront", 1)
    # Gills under the brim, lit from within, then the wide flat cap.
    f.poly("headgear", [(-23, -37), (23, -37), (15, -32.5), (-15, -32.5)], "$gillDark", "$outline", 0.9)
    f.poly("headgear", [(-19, -37), (19, -37), (12, -34), (-12, -34)], "$gill")
    for x in (-17, -9, 0, 9, 17):
        f.line("headgear", x * 1.05, -37, x * 0.72, -33, 0.8, "$capDark")
    dome(f, [(-25, -36.5), (-23, -42), (-16, -47.5), (-6, -51), (6, -51), (16, -47.5), (23, -42), (25, -36.5),
             (12, -35.6), (-12, -35.6)],
         [(-13, -43, 2.7), (3, -46.5, 2.1), (14, -41, 1.9), (-3, -39.5, 1.5), (-20, -39, 1.2), (9, -38.4, 0.9)])
    for x, h in ((-22, 4.5), (20, 3.4)):
        f.line("headgear", x, -36, x - 0.4, -36 + h, 0.8, "$gillDark")
        f.oval("headgear", x - 0.4, -36 + h, 0.9, 0.9, "$glow")

    # ---- back ----
    b = rig.back
    leg(b, "legLeft", -7, -1)
    leg(b, "legRight", 7, 1)
    arm(b, "armBack", -1)
    arm(b, "armFront", 1)
    b.solid("body", [(-14, -31), (14, -31), (12, -18), (8, -10), (-8, -10), (-12, -18)], *bark, width=1.1)
    # The spine of braided roots.
    for x0, y0, x1, y1 in ((-9, -29, -3, -18), (9, -29, 3, -18), (-3, -18, 0, -9), (3, -18, -1, -11),
                           (-10, -20, -6, -11), (10, -21, 6, -12)):
        b.bar("body", x0, y0, x1, y1, 2.0, "$barkDark")
        b.line("body", x0 - 0.5, y0, x1 - 0.5, y1, 0.7, "$barkLight")
    b.solid("body", [(-12, -31), (-2, -32), (-4, -27), (-10, -26)], "$moss", "$mossLight", width=0.7)
    b.solid("body", [(4, -24), (10, -26), (9, -20), (5, -19)], "$moss", "$mossLight", width=0.7)
    b.solid("head", [(-8.5, -35), (8.5, -35), (7, -28), (-7, -28)], *rind)
    b.poly("headgear", [(-23, -37), (23, -37), (15, -32.5), (-15, -32.5)], "$gillDark", "$outline", 0.9)
    dome(b, [(-25, -36), (-23, -42), (-16, -47.5), (-6, -51), (6, -51), (16, -47.5), (23, -42), (25, -36),
             (12, -34), (-12, -34)],
         [(11, -44, 2.8), (-6, -46.5, 1.9), (-15, -40, 2.2), (4, -39, 1.6), (20, -39.5, 1.1)])

    # ---- profile, facing east ----
    s = rig.side
    # The far arm, behind everything: its fist swings forward past the belly.
    s.solid("cape", [(0, -30), (7, -28), (15, -17), (9, -14)], "$barkDark")
    s.solid("cape", [(9, -18), (15, -19), (19.5, -8), (12, -6)], "$barkDark")
    s.solid("cape", [(12, -9), (18, -10), (22, -5), (19.5, -1), (13, -1.4), (10.5, -5)], "$barkDark")
    for bone, x, shade in (("legLeft", -9, True), ("legRight", 1, False)):
        colours = ("$barkDark", None, None) if shade else bark
        s.solid(bone, [(x - 2, -16), (x + 5, -15), (x + 3.4, -3), (x - 4, -3)], *colours)
        s.solid(bone, [(x - 4, -5), (x + 3, -5), (x + 8, 0.6), (x - 5.5, 0.6)], *colours)
        s.poly(bone, [(x + 3, -2.6), (x + 10.5, -0.6), (x + 4, 0.4)], "$barkDark", "$outline", 0.7)
    # A trunk bent under the cap: the back humps far behind the legs, the belly hangs to the front.
    s.solid("body", [(-17, -26), (-12, -34), (-1, -35), (8, -29), (10, -19), (6, -11), (-8, -11), (-16, -17)], *bark,
            width=1.1)
    s.solid("body", [(4, -27), (8, -24), (9.4, -18), (6.5, -12.5), (2.5, -14), (2.4, -23)], *rind, outline="$barkDark")
    for x0, y0, x1, y1 in ((-13, -29, -8, -14), (-7, -32, -3, -22), (-3, -22, -5, -13), (-15, -23, -12, -17)):
        s.line("body", x0, y0, x1, y1, 1.1, "$barkDark")
    for points in ([(-18, -27), (-15, -32), (-9, -31), (-11, -26)], [(-13, -34), (-7, -36.5), (-3, -33), (-9, -30)]):
        s.solid("body", points, "$moss", "$mossLight", width=0.7)
    s.solid("body", [(-9, -13), (6, -13), (4, -9), (-7, -9)], "$barkDark", width=0.8)
    for x in (-6, 0):
        s.poly("body", [(x, -10), (x + 2.6, -10), (x + 0.8, -5.5)], "$moss", "$outline", 0.6)
    # The head juts forward under the cap.
    s.solid("head", [(2, -36), (13, -35), (17, -30), (14.5, -24), (9, -22.5), (2, -27)], *rind)
    s.poly("head", [(2, -36), (13, -35), (15.6, -31.6), (2.4, -31.6)], "$rindDark")
    s.oval("head", 11.4, -29.2, 2.1, 1.9, "$socket")
    s.oval("head", 11.9, -29.1, 1.15, 1.05, "$eye")
    s.line("head", 8, -31.2, 15.2, -32, 1.2, "$barkDark")
    s.poly("head", [(11, -26), (15.6, -27), (13.6, -24)], "$socket")
    s.poly("head", [(12, -26), (13.8, -26.3), (12.9, -24.6)], "$rindLight")
    # The cap leans forward with the stoop.
    s.poly("headgear", [(-16, -40), (28, -33.5), (19, -30.5), (-9, -34.5)], "$gillDark", "$outline", 0.9)
    s.poly("headgear", [(-12, -39.4), (24, -34), (18, -32), (-7, -35.6)], "$gill")
    for x in (-10, -3, 4, 11, 18, 24):
        s.line("headgear", x, -40 + (x + 16) * 0.15, x * 0.8, -35 + (x + 9) * 0.14, 0.8, "$capDark")
    dome(s, [(-20, -40.5), (-17, -46.5), (-8, -51.5), (4, -52), (16, -48), (25, -42), (30, -33.5), (17, -34.4),
             (-6, -38.4)],
         [(-9, -46, 2.6), (6, -47.6, 2.1), (18, -41.5, 2.2), (1, -41.8, 1.4), (-15, -42, 1.2), (25, -36.6, 1.0)])
    for x, y, h in ((25, -33.6, 4.2), (-14, -39, 3.4)):
        s.line("headgear", x, y, x + 0.4, y + h, 0.8, "$gillDark")
        s.oval("headgear", x + 0.4, y + h, 0.9, 0.9, "$glow")
    # The near arm, over the trunk, resting its knuckles ahead of the feet.
    s.solid("tail", [(-8, -31), (-1, -33), (5, -18), (-3, -16)], *bark)
    s.solid("tail", [(-3, -20), (5, -21), (10, -8), (1, -7)], *bark)
    s.line("tail", -4, -29, 0.5, -19, 0.9, "$barkDark")
    s.line("tail", 2, -18, 5, -10, 0.9, "$barkDark")
    s.solid("tail", [(-0.5, -9.5), (8, -11), (12.5, -6), (10, -1.6), (2, -1.4), (-1, -5)], *bark)
    for tip in (2, 6, 10):
        s.poly("tail", [(tip - 1.8, -3), (tip + 1.4, -3), (tip + 1.4, 1)], "$barkDark", "$outline", 0.7)
    s.solid("tail", [(-10, -31), (-6, -35.5), (0, -34), (1, -30), (-5, -28)], "$moss", "$mossLight", width=0.7)

    rig.clips = brute_clips() | gestures(
        ("roll_shoulders", "look_round"), ("body", "armFront", "armBack", "tail", "cape", "head", "headgear"),
        head=("head", "headgear"), legs=("legLeft", "legRight"))
    return rig


def brute_clips():
    def frame(t, body=(0, 0, 0, 1, 1), head=(0, 0, 0), cap=None, front=(0, 0), back=(0, 0), near=(0, 0), far=(0, 0),
              left=(0, 0, 0), right=(0, 0, 0), ease=None, arm_scale=1.0):
        cap = cap or head
        stretch = arm_scale if arm_scale != 1.0 else None
        return key(t, {
            "body": pose(body[0], body[1], body[2], body[3], body[4]),
            "head": pose(*head),
            "headgear": pose(*cap),
            "armFront": pose(rot=front[0], dy=front[1], sy=stretch),
            "armBack": pose(rot=back[0], dy=back[1], sy=stretch),
            "tail": pose(rot=near[0], dy=near[1], sy=stretch),
            "cape": pose(rot=far[0], dy=far[1], sy=stretch),
            "legLeft": pose(left[0], left[1], left[2]),
            "legRight": pose(right[0], right[1], right[2]),
        }, ease)

    idle = loop(2.4, [
        frame(0),
        frame(0.5, body=(0, 0.7, 0, 1.015, 0.98), head=(0, 1.0, 0), cap=(0, 1.6, 0), front=(-2, 0.6),
              back=(2, 0.6), near=(-2, 0.6), far=(2, 0.6)),
        frame(1),
    ])

    # A rolling, heavy step: the weight goes over the planted leg, the cap lags a little behind.
    def step(t, sway, lift_l, lift_r, swing, dip, cap_dy):
        return frame(t, body=(sway, dip, sway * 2.2, 1, 1), head=(sway * 1.3, dip, sway), cap=(sway * 0.8, cap_dy, sway * 2),
                     front=(swing * 0.45, -0.6 if swing < 0 else 0.4), back=(swing * 0.45, -0.6 if swing > 0 else 0.4),
                     near=(-swing, 0), far=(swing, 0), left=(0, lift_l, swing * 0.8), right=(0, lift_r, -swing * 0.8))

    walk = loop(1.0, [
        step(0, -1.9, 0, 0, 20, 1.5, 0.4),
        step(0.25, -0.8, 0, -4.4, 0, -1.2, 0.4),
        step(0.5, 1.9, 0, 0, -20, 1.5, 0.4),
        step(0.75, 0.8, -4.4, 0, 0, -1.2, 0.4),
        step(1, -1.9, 0, 0, 20, 1.5, 0.4),
    ], stride=34)

    # The slow slam: both arms go up over the cap, hang there, and come down together in front.
    attack = once(1.0, [
        frame(0),
        frame(0.3, body=(-1, -0.6, -3, 1, 1.03), head=(-1, -1.5, -3), front=(-105, -1), back=(105, -1),
              near=(-100, -1), far=(-85, -1)),
        frame(0.46, body=(-2, -2, -5, 0.98, 1.07), head=(-2, -3.6, -5), cap=(-2.6, -4.4, -7), front=(-158, -4),
              back=(158, -4), near=(-165, -3), far=(-150, -3), arm_scale=1.08),
        frame(0.6, body=(3, 3.4, 8, 1.08, 0.9), head=(5, 5.5, 6), cap=(6, 7.5, 12), front=(24, 5), back=(-24, 5),
              near=(-42, 4), far=(-30, 4), arm_scale=1.14, ease="out"),
        frame(0.74, body=(3, 3.0, 7, 1.07, 0.92), head=(5, 5.0, 5), cap=(6, 6.0, 9), front=(22, 4.6), back=(-22, 4.6),
              near=(-40, 3.6), far=(-28, 3.6), arm_scale=1.12),
        frame(1),
    ], marks=(0.46, 0.6, 0.74))

    # The stamp all round: it rears with the arms flung wide and drops its whole weight.
    slam = once(1.1, [
        frame(0),
        frame(0.28, body=(0, 2.4, 0, 1.06, 0.92), head=(0, 3, 0), front=(-34, 0), back=(34, 0), near=(35, 0),
              far=(20, 0)),
        frame(0.48, body=(0, -4, 0, 0.94, 1.1), head=(0, -6, 0), cap=(0, -8, 0), front=(-96, -5), back=(96, -5),
              near=(-112, -5), far=(-70, -5), left=(0, -2, 10), right=(0, -2, -10)),
        frame(0.62, body=(0, 5.6, 0, 1.16, 0.82), head=(0, 8, 0), cap=(0, 10, 0), front=(-34, 6.5), back=(34, 6.5),
              near=(-22, 6), far=(14, 6), ease="out"),
        frame(0.78, body=(0, 4.6, 0, 1.12, 0.85), head=(0, 6.4, 0), cap=(0, 7.6, 0), front=(-30, 5.5), back=(30, 5.5),
              near=(-20, 5), far=(12, 5)),
        frame(1),
    ], marks=(0.48, 0.62, 0.78))

    return {"idle": idle, "walk": walk, "attack": attack, "attack_slam": slam}


def drifter():
    rig = Rig(
        "spore_drifter", build="flyer", designHeight=46.0, worldHeight=50.0, impactMaterial="slime", arrival="gather",
        deathStyle="splat", flies=True, headTopOffset=46.0, accentColor="#BEF264",
        bonePivots=pivots(root=(0, 0), body=(0, -25), head=(0, -24), headgear=(0, -41), armBack=(-8, -27),
                          armFront=(8, -27), legLeft=(-5, -17), legRight=(5, -17), tail=(0, -16), aura=(0, -25), cape=(0, -28)),
        sideBonePivots=pivots(cape=(15, -27)),
        palette={
            "outline": "#1E0F26", "huskDark": "#4A2556", "husk": "#713C80", "huskLight": "#A866AE",
            "leafDark": "#3F5A22", "leaf": "#66892F", "leafLight": "#9DBE4C",
            "core": "#D9F99D", "coreDeep": "#84CC16", "glow": "#F7FEE7", "thread": "#B98BC2", "socket": "#1E0F26",
            "eye": "#ECFCCB",
        },
        markers={"eyes": [{"x": -4.3, "y": -32.9}, {"x": 4.3, "y": -32.9}], "eyesSide": [{"x": 6.4, "y": -31.4}],
                 "crown": {"x": 0, "y": -49}, "eyeGlowColor": "#D9F99D"},
        lights=[{"offsetX": 0, "offsetY": -23, "radius": 88, "color": "#BEF264", "intensity": 0.65,
                 "breathSeconds": 2.6, "windupScale": 1.8}],
    )
    rig.shadow(8.5, 2.4, "#07181052")
    husk = ("$husk", "$huskLight", "$huskDark")
    leaf = ("$leaf", "$leafLight", "$leafDark")

    def thread(view, bone, points, bead=1.5):
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            view.bar(bone, x0, y0, x1, y1, 1.1, "$thread", "$outline", 0.6)
        x, y = points[-1]
        view.oval(bone, x, y, bead, bead, "$coreDeep", "$outline", 0.6)
        view.oval(bone, x - bead * 0.25, y - bead * 0.25, bead * 0.45, bead * 0.45, "$glow")

    def sprout(view, lean):
        view.bar("headgear", lean * 0.5, -41, lean, -45, 1.6, "$leafDark", "$outline", 0.7)
        view.solid("headgear", [(lean, -44), (lean - 5, -47.5), (lean - 7.5, -46), (lean - 3, -43)], *leaf, width=0.7)
        view.solid("headgear", [(lean, -44.5), (lean + 3, -49), (lean + 6.5, -48), (lean + 3.5, -44)], *leaf,
                   width=0.7)

    def cloud(view, x, y, reach):
        for dx, dy, r in ((0, 0, 3.4), (3.6, -2.2, 2.4), (3.2, 2.6, 2.1), (6.8, 0.4, 1.7), (-2.4, 2.4, 1.6)):
            view.oval("cape", x + dx * reach, y + dy, r, r * 0.9, "#A3E635C0", "#3F6212", 0.6)
            view.oval("cape", x + dx * reach - r * 0.2, y + dy - r * 0.25, r * 0.45, r * 0.4, "$core")

    def motes(view, spots):
        for x, y, r in spots:
            view.oval("aura", x, y, r, r, "#BEF264B0")
            view.oval("aura", x, y, r * 0.45, r * 0.45, "$glow")

    # The pod, point up: four plates of husk round a lit heart.
    pod = [(0, -43), (5, -36.5), (10.5, -28), (10, -21), (6, -16), (0, -14), (-6, -16), (-10, -21), (-10.5, -28),
           (-5, -36.5)]

    for view in (rig.front, rig.back):
        thread(view, "legLeft", [(-6, -18), (-8.5, -12), (-7.5, -6)], 1.4)
        thread(view, "tail", [(-2, -15), (-2.8, -9), (-1, -3)], 1.7)
        thread(view, "tail", [(2.5, -15), (3.6, -10), (2.8, -7)], 1.2)
        thread(view, "legRight", [(6, -18), (9, -11), (8, -8), (9.5, -4)], 1.3)
        for bone, x in (("armBack", -1), ("armFront", 1)):
            view.solid(bone, [(x * 8, -29), (x * 14, -33), (x * 19, -29), (x * 15, -25), (x * 9, -23)], *leaf,
                       width=0.8)
            view.line(bone, x * 9, -26.5, x * 17, -29.5, 0.8, "$leafDark")
        view.solid("body", pod, *husk, width=1.1)
        sprout(view, 0.5)

    f = rig.front
    # The window in the husk, and the light that hangs in it.
    f.poly("body", [(0, -27.5), (5.5, -23), (3.8, -17.5), (-3.8, -17.5), (-5.5, -23)], "$coreDeep", "$huskDark", 1.2)
    f.oval("body", 0, -21.8, 3.6, 3.4, "$core")
    f.oval("body", -0.8, -22.8, 1.5, 1.4, "$glow")
    f.line("body", 2.6, -25.5, 1.4, -18, 0.8, "$husk")
    for x0, y0, x1, y1 in ((-2, -37, -7.5, -24), (2, -37, 7.5, -24), (-7.5, -24, -5, -17), (7.5, -24, 5, -17)):
        f.line("body", x0, y0, x1, y1, 0.9, "$huskDark")
    # Two pits and the puckered mouth that spits.
    for x in (-1, 1):
        f.oval("head", x * 4.4, -33, 2.2, 1.5, "$socket", turn=x * -24)
        f.oval("head", x * 4.3, -32.9, 1.1, 0.8, "$eye", turn=x * -24)
    f.oval("head", 0, -29.6, 2.4, 2.0, "$huskLight", "$outline", 0.8)
    f.oval("head", 0, -29.4, 1.2, 1.1, "$socket")
    motes(f, [(-15, -17, 1.4), (14, -37, 1.2), (16, -18, 0.9), (-13, -38, 0.9)])
    cloud(f, -1.5, -27.5, 0.5)

    b = rig.back
    # Behind, a seam splits and the light shows through it.
    for x0, y0, x1, y1 in ((0, -38, 0, -16), (-2, -37, -8, -23), (2, -37, 8, -23), (-8, -23, -5, -17), (8, -23, 5, -17)):
        b.line("body", x0, y0, x1, y1, 1.0, "$huskDark")
    b.poly("body", [(0, -31), (1.8, -25), (0, -18), (-1.8, -25)], "$coreDeep", "$huskDark", 0.8)
    b.poly("body", [(0, -28), (0.8, -25), (0, -21), (-0.8, -25)], "$core")
    motes(b, [(15, -17, 1.4), (-14, -37, 1.2), (-16, -18, 0.9)])

    s = rig.side
    thread(s, "legLeft", [(-3, -17), (-9, -13), (-12, -7)], 1.4)
    thread(s, "tail", [(-1, -15), (-5, -9), (-6, -3)], 1.7)
    thread(s, "tail", [(2.5, -15), (0.5, -10), (1, -7)], 1.2)
    thread(s, "legRight", [(5, -17), (3, -11), (-1, -8), (-1.5, -4)], 1.3)
    s.solid("armBack", [(-4, -32), (-9, -38), (-15, -37), (-13, -32), (-7, -28)], "$leafDark", width=0.8)
    # The pod tips its point back as it floats; the spout is to the front.
    s.solid("body", [(-7, -43), (2, -37.5), (9.5, -30), (10.5, -23), (6.5, -16.5), (0, -14), (-6, -15.5), (-10.5, -21),
                     (-11, -29), (-9.5, -37)], *husk, width=1.1)
    for x0, y0, x1, y1 in ((-4, -37, -7, -24), (-2, -37, 3, -28), (-7, -24, -3, -15.5)):
        s.line("body", x0, y0, x1, y1, 0.9, "$huskDark")
    s.poly("body", [(2.5, -26), (8.2, -23), (6.5, -17.5), (1, -16.5), (-1, -21)], "$coreDeep", "$huskDark", 1.2)
    s.oval("body", 3.6, -21.2, 3.2, 3.2, "$core")
    s.oval("body", 2.8, -22.2, 1.3, 1.3, "$glow")
    s.line("body", 2, -26, 4.5, -17, 0.8, "$husk")
    s.oval("head", 6.4, -31.5, 2.0, 1.5, "$socket", turn=-24)
    s.oval("head", 6.6, -31.4, 0.9, 0.8, "$eye")
    s.solid("head", [(7.5, -29), (14, -29.5), (14, -24.5), (8.5, -23.5)], *husk, width=0.9)
    s.oval("head", 14, -27, 1.5, 2.8, "$huskLight", "$outline", 0.8)
    s.oval("head", 14.2, -27, 0.7, 1.5, "$socket")
    sprout(s, -6)
    s.solid("armFront", [(-2, -27), (-10, -31), (-18, -28), (-13, -23), (-5, -22)], *leaf, width=0.8)
    s.line("armFront", -3, -25, -15, -28, 0.8, "$leafDark")
    motes(s, [(-17, -17, 1.4), (13, -38, 1.2), (16, -17, 0.9), (-16, -41, 0.9)])
    cloud(s, 18, -27, 1.0)

    rig.clips = drifter_clips() | gestures(
        ("fold_wing", "look_round"), ("body", "armFront", "armBack", "tail", "legLeft", "legRight", "aura", "head",
                                      "headgear"), head=("head", "headgear"))
    return rig


def drifter_clips():
    def frame(t, lift=0.0, dx=0.0, sx=1.0, sy=1.0, tilt=0.0, leaves=0.0, threads=(0, 0, 0), motes_at=(0, 0, 1.0),
              spout=(0, 0), cloud=0.0, ease=None):
        pod = (dx, lift, tilt)
        return key(t, {
            "body": pose(dx, lift, tilt, sx, sy),
            "head": pose(dx + spout[0], lift + spout[1], tilt),
            "headgear": pose(dx, lift - (sy - 1) * 14, tilt * 1.5),
            "armBack": pose(pod[0], lift, leaves),
            "armFront": pose(pod[0], lift, -leaves),
            "legLeft": pose(dx, lift, threads[0]),
            "tail": pose(dx, lift, threads[1]),
            "legRight": pose(dx, lift, threads[2]),
            "aura": pose(dx + motes_at[0], lift + motes_at[1], 0, motes_at[2], motes_at[2]),
            # The spat cloud is drawn on `cape`, and is there only while it spits.
            "cape": pose(dx, lift, 0, cloud, cloud),
        }, ease)

    idle = loop(2.8, [
        frame(0, threads=(-5, 4, -3), leaves=-8),
        frame(0.25, lift=-1.2, threads=(0, -3, 4), motes_at=(0.8, -1, 1.03)),
        frame(0.5, lift=-2.0, sx=1.02, sy=0.98, threads=(5, -6, 3), leaves=10),
        frame(0.75, lift=-1.0, threads=(1, 2, -4), motes_at=(-0.8, 1, 0.97)),
        frame(1, threads=(-5, 4, -3), leaves=-8),
    ])
    # It drifts with its point back and its threads trailing.
    walk = loop(1.2, [
        frame(0, tilt=7, threads=(26, 18, 30), leaves=-18),
        frame(0.25, lift=-1.8, tilt=5, threads=(20, 28, 22), leaves=2),
        frame(0.5, lift=-0.4, tilt=7, threads=(30, 22, 18), leaves=20),
        frame(0.75, lift=1.0, tilt=9, threads=(22, 14, 26), leaves=2),
        frame(1, tilt=7, threads=(26, 18, 30), leaves=-18),
    ], stride=30)
    # The spit: it swells till the husk is tight, then squeezes the spores out of the spout.
    cast = once(0.9, [
        frame(0),
        frame(0.25, lift=-1.5, sx=1.1, sy=1.04, tilt=-4, leaves=22, threads=(8, -4, -8), motes_at=(0, 0, 0.75)),
        frame(0.5, dx=-2, lift=-3.5, sx=1.3, sy=1.14, tilt=-10, leaves=42, threads=(16, 4, -14), motes_at=(0, 0, 0.45),
              spout=(-2, 0)),
        frame(0.62, dx=2.5, lift=-1, sx=0.82, sy=1.06, tilt=10, leaves=-30, threads=(30, 22, 26),
              motes_at=(13, 2, 1.25), spout=(4, 1), cloud=0.9, ease="out"),
        frame(0.76, dx=1, sx=0.93, sy=1.02, tilt=5, leaves=-12, threads=(16, 10, 14), motes_at=(20, 3, 1.4),
              spout=(1.5, 0.5), cloud=1.4),
        frame(1),
    ], marks=(0.5, 0.62, 0.76))
    # Crowded, it lashes out with its threads.
    lash = once(0.6, [
        frame(0),
        frame(0.4, dx=-3, lift=-3, tilt=-12, leaves=28, threads=(48, 40, 56)),
        frame(0.55, dx=5, lift=1, tilt=14, leaves=-26, threads=(-64, -52, -72), ease="out"),
        frame(0.72, dx=4, lift=1, tilt=9, leaves=-14, threads=(-48, -38, -54)),
        frame(1),
    ], marks=(0.4, 0.55, 0.72))
    return {"idle": idle, "walk": walk, "attack": lash, "attack_cast": cast}


if __name__ == "__main__":
    brute().write()
    drifter().write()
