#!/usr/bin/env python3
"""Draws the two beasts of the Sunless Shore: `python3 -I tools/assets/beast_shore.py` from anywhere.

The gloom snapper is a pale, blind, shelled jaw the size of a boulder that lies in the silt with its fin showing. The
pale wader is a tall, thin bird with no eyes and a beak like a lance. The script writes
resources/art/monsters/gloom_snapper.cvg.json and pale_wader.cvg.json whole.
"""

import math
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

from rig_shapes import Rig, arc, gestures, hull, key, loop, once, pivots, pose  # noqa: E402

# The bones a hidden snapper puts away; the fin (`tail`) and the silt (`cape`) are all that it leaves.
SNAPPER_BODY = ("root", "legLeft", "legRight", "body", "head", "headgear", "armBack", "armFront", "aura")


def snapper():
    rig = Rig(
        "gloom_snapper", build="beast", designHeight=34.0, worldHeight=36.0, impactMaterial="chitin", arrival="rise",
        deathStyle="collapse", windupTremble=0.4, headTopOffset=34.0, accentColor="#CBD5E1",
        # The front view lifts its upper jaw on `headgear` and drops the lower on `head`. A profile has to hinge them, so
        # its jaws ride `armBack` (upper) and `armFront` (lower), which no other view draws.
        bonePivots=pivots(root=(0, 0), legLeft=(-16, -6), legRight=(16, -6), body=(0, -10), head=(0, -8),
                          headgear=(0, -18), armBack=(-13, -13), armFront=(-13, -10), tail=(-2, -28), cape=(0, 0),
                          aura=(0, -14)),
        sideBonePivots=pivots(legLeft=(-13, -5), legRight=(7, -5), tail=(-9, -27)),
        palette={
            "outline": "#1B2233", "shellDark": "#7C879C", "shell": "#B9C2CF", "shellLight": "#E4E9EF",
            "ridge": "#929DB2", "hide": "#A59C99", "hideLight": "#CBC3BD", "hideDark": "#6F6670",
            "maw": "#3B1030", "gum": "#8E3A5A", "tooth": "#F7F2E2", "fin": "#8FA3BD", "finLight": "#C3D3E6",
            "finDark": "#58698A", "silt": "#4B4856", "siltLight": "#6C6878", "barnacle": "#DDD5C4",
        },
        markers={"crown": {"x": 0, "y": -40}},
    )
    rig.shadow(23, 4.6)
    shell = ("$shell", "$shellLight", "$shellDark")
    hide = ("$hide", "$hideLight", "$hideDark")

    def teeth(view, bone, xs, y, drop):
        for x, length in xs:
            view.poly(bone, [(x - 1.6, y), (x + 1.6, y), (x + 0.2, y + drop * length)], "$tooth", "$outline", 0.6)

    def barnacle(view, bone, x, y, r):
        view.oval(bone, x, y, r, r * 0.8, "$barnacle", "$outline", 0.6)
        view.oval(bone, x, y, r * 0.4, r * 0.3, "$hideDark")

    def flipper(view, bone, x, s, colours):
        view.solid(bone, hull([(x - 3 * s, -9), (x + 3 * s, -8), (x + 8 * s, -2), (x + 7 * s, 1), (x - 2 * s, -1)]),
                   *colours)
        view.line(bone, x + 1 * s, -6, x + 5.5 * s, 0, 0.8, "$outline")

    def silt(view, width):
        view.oval("cape", 0, -0.6, width, 4.2, "$silt", "$outline", 0.8)
        view.oval("cape", -width * 0.25, -2, width * 0.55, 2.4, "$siltLight")
        for x, y, r in ((-width * 0.75, -2.6, 2.0), (width * 0.62, -2.4, 2.4), (width * 0.2, -3.6, 1.6)):
            view.oval("cape", x, y, r, r * 0.7, "$siltLight", "$outline", 0.6)

    def fin(view, lean):
        # Three spines with skin between: the one thing that shows.
        view.solid("tail", [(-7, -28), (-10 + lean, -40), (-3 + lean * 0.4, -34), (0, -28)], "$fin", "$finLight",
                   "$finDark", width=0.8)
        view.solid("tail", [(-2, -28), (1 + lean, -44), (5 + lean * 0.4, -35), (6, -28)], "$fin", "$finLight",
                   "$finDark", width=0.8)
        view.solid("tail", [(3, -28), (9 + lean * 0.8, -37), (10, -28)], "$fin", "$finLight", width=0.8)
        for x0, x1, y1 in ((-6, -10, -40), (1, 1, -44), (6, 9, -37)):
            view.line("tail", x0, -28, x1 + lean, y1, 1.0, "$shellLight")

    # ---- front ----
    f = rig.front
    silt(f, 17)
    fin(f, 0)
    for s, bone in ((-1, "legLeft"), (1, "legRight")):
        flipper(f, bone, s * 17, s, hide)
    f.solid("body", [(-23, -14), (-19, -25), (-9, -30), (9, -30), (19, -25), (23, -14), (19, -4), (-19, -4)],
            "$hideDark", "$hide", width=1.1)
    f.poly("body", [(-18, -19), (18, -19), (15, -6), (-15, -6)], "$maw", "$outline", 0.8)
    f.poly("body", [(-10, -11), (10, -11), (7, -7), (-7, -7)], "$gum")
    # Lower jaw: a wide scoop with its teeth up.
    teeth(f, "head", ((-16, 1.0), (-10.5, 0.7), (-4, 0.55), (4, 0.55), (10.5, 0.7), (16, 1.0)), -11.5, -6.5)
    f.solid("head", [(-21, -12), (21, -12), (18.5, -5), (11, -0.6), (-11, -0.6), (-18.5, -5)], *hide, width=1.1)
    f.line("head", -19, -10.4, 19, -10.4, 1.6, "$gum")
    for x in (-7, 0, 7):
        f.line("head", x, -8, x * 1.15, -2, 0.8, "$hideDark")
    # Upper jaw: the shell, its lip set with fangs, and no eyes, only two healed pits.
    teeth(f, "headgear", ((-17, 1.25), (-11, 0.7), (-5.5, 0.9), (0, 0.5), (5.5, 0.9), (11, 0.7), (17, 1.25)), -14.5, 5.5)
    f.solid("headgear", [(-23.5, -14), (-22, -23), (-13, -31), (-4, -33.5), (4, -33.5), (13, -31), (22, -23),
                         (23.5, -14)], *shell, width=1.2, lit=0.4, shade=0.28)
    for x0, y0, x1, y1 in ((-9, -31, -15, -17), (0, -33, 0, -20), (9, -31, 15, -17)):
        f.bar("headgear", x0, y0, x1, y1, 2.4, "$ridge", "$outline", 0.7)
        f.line("headgear", x0 - 0.6, y0, x1 - 0.6, y1, 0.8, "$shellLight")
    f.bar("headgear", -22, -15.4, 22, -15.4, 2.6, "$ridge", "$outline", 0.8)
    for x in (-7.5, 7.5):
        f.line("headgear", x - 3, -20.6, x + 3, -19.4 if x < 0 else -21.8, 1.4, "$shellDark")
    for x, y, r in ((-17, -24, 2.2), (-14.4, -21.6, 1.3), (13, -28, 1.9), (18, -20, 1.4)):
        barnacle(f, "headgear", x, y, r)
    for x in (-23, 23):
        f.line("headgear", x * 0.94, -16, x * 1.14, -10, 0.9, "$shell")
        f.line("headgear", x * 1.14, -10, x * 1.1, -5, 0.8, "$shell")

    # ---- back ----
    b = rig.back
    silt(b, 17)
    for s, bone in ((-1, "legLeft"), (1, "legRight")):
        flipper(b, bone, s * 17, s, hide)
    b.solid("head", [(-20, -11), (20, -11), (16, -3), (-16, -3)], "$hideDark", width=1.0)
    b.solid("headgear", [(-23.5, -12), (-22, -23), (-13, -31), (-4, -33.5), (4, -33.5), (13, -31), (22, -23),
                         (23.5, -12), (14, -6), (-14, -6)], *shell, width=1.2, lit=0.4, shade=0.3)
    # The growth rings of the shell, one inside the other, and the keel down the middle.
    for rx, ry, colour in ((19.5, 17.5, "$shellDark"), (13.5, 12.5, "$ridge"), (7.5, 7.5, "$shellDark")):
        run = arc(0, -9, rx, ry, 180, 360, 6)
        for (x0, y0), (x1, y1) in zip(run, run[1:]):
            b.line("headgear", x0, y0, x1, y1, 1.3, colour)
            b.line("headgear", x0 - 0.4, y0 - 1.1, x1 - 0.4, y1 - 1.1, 0.7, "$shellLight")
    b.bar("headgear", 0, -32, 0, -10, 2.6, "$ridge", "$outline", 0.7)
    for x, y, r in ((-15, -20, 2.0), (12, -14, 2.4), (16, -26, 1.4), (-6, -9, 1.5)):
        barnacle(b, "headgear", x, y, r)
    b.solid("body", [(-7, -8), (7, -8), (4, -3), (-4, -3)], "$hide", width=0.8)
    fin(b, 0)

    # ---- profile, facing east ----
    s = rig.side
    silt(s, 22)
    fin(s, -5)
    flipper(s, "legLeft", -11, -1, ("$hideDark",))
    # The hinge and the back of the beast, then the dark of the mouth that the jaws open on.
    s.solid("body", [(-27, -10), (-25, -19), (-18, -25), (-8, -24), (-4, -6), (-10, -2), (-22, -3)], *hide, width=1.1)
    for x0, y0, x1, y1 in ((-24, -16, -19, -5), (-19, -21, -14, -5)):
        s.line("body", x0, y0, x1, y1, 0.9, "$hideDark")
    s.poly("body", [(-16, -14), (24, -19), (27, -10), (10, -6), (-10, -6)], "$maw", "$outline", 0.8)
    s.poly("body", [(-12, -11.6), (10, -12), (8, -8.4), (-8, -8.4)], "$gum")
    flipper(s, "legRight", 7, 1, hide)
    # Lower jaw: a chin that juts and turns up.
    teeth(s, "armFront", ((-1, 0.6), (6, 0.8), (13.5, 0.7), (23, 1.5)), -8.6, -5.4)
    s.solid("armFront", [(-15, -12), (27, -10.5), (25, -5), (16, -1.4), (-3, -0.6), (-13, -4)], *hide,
            width=1.1)
    s.line("armFront", -12, -10.6, 25, -9.4, 1.5, "$gum")
    for x in (-5, 4, 13):
        s.line("armFront", x, -6.6, x - 1.4, -2.4, 0.8, "$hideDark")
    # Upper jaw: a long wedge of shell that ends in a hook.
    teeth(s, "armBack", ((2, 0.6), (9.5, 1.1), (17, 0.75), (26, 1.35)), -14.5, 5.6)
    s.solid("armBack", [(-18, -14), (-17, -24), (-8, -31.5), (4, -31), (17, -26), (27, -21), (31, -16), (28, -14.6),
                        (-12, -11.6)], *shell, width=1.2, lit=0.4, shade=0.26)
    s.poly("armBack", [(27, -15.6), (31.2, -16.4), (29.6, -8.6)], "$shellDark", "$outline", 0.8)
    for x0, y0, x1, y1 in ((-9, -29, -12, -15), (2, -30, -1, -16), (13, -26.5, 11, -17)):
        s.bar("armBack", x0, y0, x1, y1, 2.2, "$ridge", "$outline", 0.7)
        s.line("armBack", x0 - 0.6, y0, x1 - 0.6, y1, 0.8, "$shellLight")
    s.bar("armBack", -12, -13.4, 28, -16.2, 2.6, "$ridge", "$outline", 0.8)
    s.line("armBack", 17, -21.5, 24, -19.4, 1.4, "$shellDark")
    for x, y, r in ((-9, -21, 2.2), (-6.4, -18.4, 1.2), (7, -27, 1.8), (20, -22.4, 1.1)):
        barnacle(s, "armBack", x, y, r)
    s.line("armBack", 29, -15, 32.5, -11, 0.9, "$shell")
    s.line("armBack", 32.5, -11, 32, -6, 0.8, "$shell")
    s.solid("legRight", [(-16, -16), (-11, -18), (-9, -12), (-13, -8), (-17, -11)], *shell, width=0.9)

    rig.clips = gestures(
        ("sniff", "stretch"), ("body", "head", "headgear", "armBack", "armFront", "tail", "legLeft", "legRight"),
        head=("head", "headgear", "armBack", "armFront")) | snapper_clips()
    return rig


def snapper_clips():
    def frame(t, lift=0.0, dx=0.0, sx=1.0, sy=1.0, gape=0.0, fin=(0, 0, 0), flip=0.0, silt=0.0, ease=None):
        # `gape` opens the jaws, from 0 (shut) to 1 (as wide as they go).
        body = (dx, lift)
        return key(t, {
            "body": pose(body[0], body[1], 0, sx, sy),
            "headgear": pose(dx, lift - gape * 13, 0, sx, sy),
            "head": pose(dx, lift + gape * 1.6, 0, sx, sy),
            "armBack": pose(dx, lift - gape * 2.5, -36 * gape, sx, sy),
            "armFront": pose(dx, lift + gape * 1.0, 11 * gape, sx, sy),
            "legLeft": pose(dx, 0, flip, sx, sy),
            "legRight": pose(dx, 0, -flip, sx, sy),
            "tail": pose(dx + fin[0], lift + fin[1], fin[2]),
            "cape": pose(0, 0, 0, silt, silt),
        }, ease)

    idle = loop(2.6, [
        frame(0),
        frame(0.45, sy=1.03, gape=0.16, fin=(0, -0.6, 3), flip=3),
        frame(0.6, sy=1.03, gape=0.2, fin=(0, -0.6, -2), flip=3),
        frame(1),
    ])
    # It humps along on its flippers, chin to the ground.
    walk = loop(0.8, [
        frame(0, flip=16, fin=(0, 0, -5)),
        frame(0.25, lift=-3.0, dx=1, gape=0.14, fin=(0, -1, 2), flip=-4),
        frame(0.5, lift=0.4, sx=1.05, sy=0.94, flip=-18, fin=(0, 0, 6)),
        frame(0.75, lift=-2.2, gape=0.08, flip=2, fin=(0, -1, 0)),
        frame(1, flip=16, fin=(0, 0, -5)),
    ], stride=22)
    bite = once(0.7, [
        frame(0),
        frame(0.22, dx=-2, lift=0.5, sx=1.03, sy=0.96, gape=0.4, fin=(0, 0, -8), flip=10),
        frame(0.44, dx=-4, lift=-2, sy=1.04, gape=1.0, fin=(0, -1, -14), flip=18),
        frame(0.56, dx=8, lift=0.6, sx=1.08, sy=0.93, gape=0.0, fin=(-2, 0, 14), flip=-22, ease="out"),
        frame(0.72, dx=7, lift=0.4, sx=1.04, sy=0.96, gape=0.06, fin=(-1, 0, 8), flip=-14),
        frame(1),
    ], marks=(0.44, 0.56, 0.72))

    def buried(t, fin_rot=0.0, fin_dx=0.0, silt=1.0):
        frame_ = {name: pose(sx=0.0, sy=0.0) for name in SNAPPER_BODY}
        # The fin comes down to the ground: its root sits in the silt.
        frame_["tail"] = pose(fin_dx, 27.5, fin_rot)
        frame_["cape"] = pose(sx=silt, sy=silt)
        return key(t, frame_)

    # Nearly nothing shows: the fin, which stirs now and then, and a low bank of silt.
    hidden = loop(3.2, [
        buried(0),
        buried(0.3, 6, 0.6),
        buried(0.45, -5, -0.4),
        buried(0.6),
        buried(1),
    ])
    rise = buried(0)
    emerge = once(0.8, [
        rise,
        frame(0.2, lift=3, sx=0.8, sy=0.4, gape=0.2, fin=(0, 16, 0), silt=1.25),
        frame(0.45, lift=-9, sx=0.95, sy=1.12, gape=1.0, fin=(0, -2, -10), flip=24, silt=1.5, ease="out"),
        frame(0.65, lift=-4, gape=0.9, fin=(0, -1, -4), flip=12, silt=1.2),
        frame(0.82, lift=1, sx=1.08, sy=0.92, gape=0.1, fin=(0, 0, 6), flip=-8, silt=0.7),
        frame(1),
    ], blend=0.0)
    # A boulder does not topple: it slumps where it is, jaw slack and fin over.
    def slump(sign):
        return once(1.0, [
            frame(0),
            frame(0.32, lift=-1.5, gape=0.55, fin=(0, 0, sign * 12), flip=12, ease="in"),
            frame(0.66, lift=2.0, sx=1.06, sy=0.86, gape=0.2, fin=(0, 8, sign * 26), flip=30),
            frame(1, lift=2.6, sx=1.12, sy=0.76, gape=0.34, fin=(0, 12, sign * 38), flip=42),
        ])

    return {"idle": idle, "walk": walk, "attack": bite, "hidden": hidden, "emerge": emerge,
            "fallen_front": slump(-1), "fallen_back": slump(1)}


# The neck of the profile turns about its base; the head goes where the end of the neck goes.
NECK_BASE = (4.0, -36.0)
NECK_END = (8.0, -52.0)


def wader():
    rig = Rig(
        "pale_wader", build="person", designHeight=56.0, worldHeight=60.0, impactMaterial="flesh", arrival="leap",
        deathStyle="topple", headTopOffset=56.0, accentColor="#E2E8F0",
        # Front and back: the neck on `head`, the head on `headgear`, both wings on `aura`. Profile: the neck on
        # `armFront`, the head on `armBack`, the near wing on `cape`, so that a thrust goes forward there and down here.
        bonePivots=pivots(root=(0, 0), legLeft=(-4, -28), legRight=(4, -28), body=(0, -32), head=(0, -38),
                          headgear=(0, -50), armFront=NECK_BASE, armBack=NECK_END, cape=(3, -36), tail=(-6, -32),
                          aura=(0, -36)),
        sideBonePivots=pivots(legLeft=(-2, -28), legRight=(1, -28), tail=(-9, -34)),
        palette={
            "outline": "#232A40", "plume": "#D9DAE2", "plumeLight": "#FBFBF6", "plumeDark": "#9AA0BA",
            "quill": "#5D6788", "leg": "#A7A3B8", "legDark": "#6D6A86", "beak": "#D8C3A0", "beakLight": "#F2E6CC",
            "beakDark": "#9C7E66", "blood": "#8E2F3E", "skin": "#C9B9C4",
        },
        markers={"crown": {"x": 0, "y": -59}},
    )
    rig.shadow(11, 2.8)
    plume = ("$plume", "$plumeLight", "$plumeDark")

    def leg(view, bone, top, knee, foot, colour, toes):
        view.bar(bone, top[0], top[1], knee[0], knee[1], 2.4, colour, "$outline", 0.8)
        view.bar(bone, knee[0], knee[1], foot[0], foot[1], 1.8, colour, "$outline", 0.8)
        view.oval(bone, knee[0], knee[1], 1.6, 1.8, colour, "$outline", 0.7)
        for tx, ty in toes:
            view.bar(bone, foot[0], foot[1], foot[0] + tx, foot[1] + ty, 1.1, colour, "$outline", 0.6)

    def thigh(view, bone, x, y):
        view.solid(bone, [(x - 2.6, y - 4), (x + 2.6, y - 4), (x + 1.2, y + 4), (x - 1.2, y + 4)], *plume, width=0.8)

    # ---- front and back ----
    for view, behind in ((rig.front, False), (rig.back, True)):
        for s, bone in ((-1, "legLeft"), (1, "legRight")):
            leg(view, bone, (s * 4, -28), (s * 6.5, -15), (s * 4.5, -0.8), "$leg",
                ((s * 4.5, 0.6), (-s * 0.5, 1.4), (-s * 3, 0.4)))
            thigh(view, bone, s * 4.2, -27)
        # Trailing plumes behind.
        for x, y in ((-3.5, -17), (0, -13), (3.5, -18)):
            view.solid("tail", [(x - 1.8, -29), (x + 1.8, -29), (x * 1.4, y)], "$plumeDark", "$plume", width=0.7)
        view.solid("body", [(-6, -40), (6, -40), (8, -33), (5, -26), (0, -24), (-5, -26), (-8, -33)], *plume,
                   width=1.0)
        # Wings folded along the flanks, long and dark at the tips.
        for s in (-1, 1):
            view.solid("aura", hull([(s * 4, -40), (s * 10.5, -41), (s * 13, -31), (s * 11, -23), (s * 6, -29)]), *plume,
                       width=0.9)
            view.poly("aura", hull([(s * 12.6, -30), (s * 8.5, -27), (s * 13.5, -15)]), "$quill", "$outline", 0.7)
        if behind:
            view.line("body", 0, -39, 0, -26, 0.9, "$plumeDark")
            for y in (-35, -31):
                view.line("body", -4, y, 0, y + 2, 0.8, "$plumeDark")
                view.line("body", 4, y, 0, y + 2, 0.8, "$plumeDark")
            view.solid("head", [(-2, -51), (2, -51), (2.8, -38), (-2.8, -38)], *plume, width=0.9)
            for s in (-1, 1):
                view.solid("headgear", hull([(s * 2, -55), (s * 9, -60), (s * 4, -51)]), "$quill", width=0.7)
            view.solid("headgear", [(-4.6, -55), (0, -58), (4.6, -55), (5, -50), (0, -47), (-5, -50)], *plume,
                       width=0.9)
            view.solid("headgear", [(-1.4, -56), (1.4, -56), (0.4, -63)], "$quill", width=0.7)
        else:
            view.solid("body", [(-3.5, -38), (3.5, -38), (2, -29), (-2, -29)], "$plumeLight", outline=None)
            view.solid("head", [(-2, -51), (2, -51), (2.8, -38), (-2.8, -38)], *plume, width=0.9)
            for s in (-1, 1):
                view.solid("headgear", hull([(s * 2, -56), (s * 9.5, -61), (s * 4.6, -52)]), "$quill", width=0.7)
            view.solid("headgear", [(-4.6, -55.5), (0, -58.5), (4.6, -55.5), (5.6, -50.5), (2.6, -46), (-2.6, -46),
                                    (-5.6, -50.5)], *plume, width=0.9)
            # No eyes: two shallow hollows grown over.
            for s in (-1, 1):
                view.line("headgear", s * 1.2, -52.6, s * 3.6, -53.2, 1.1, "$skin")
            # The beak, seen down its length.
            view.solid("headgear", [(-2.9, -51), (2.9, -51), (0.9, -31), (-0.9, -31)], "$beak", "$beakLight",
                       "$beakDark", width=0.9)
            view.poly("headgear", [(-1.3, -36), (1.3, -36), (0, -27.5)], "$blood", "$outline", 0.6)

    # ---- profile, facing east ----
    s = rig.side
    leg(s, "legLeft", (-2, -28), (-7, -16), (-4, -0.8), "$legDark", ((5, 0.8), (3.4, 1.4), (-3, 0.6)))
    for x, y, x2, y2 in ((-9, -34, -19, -22), (-8, -31, -15, -16), (-10, -36, -20, -30)):
        s.solid("tail", [(x, y - 2), (x + 2, y + 2), (x2, y2)], "$plumeDark", "$plume", width=0.7)
    s.solid("body", [(-10, -35), (-4, -41), (5, -41), (9, -35), (6, -28), (-2, -26), (-9, -29)], *plume, width=1.0)
    leg(s, "legRight", (1, -28), (-3, -15), (2, -0.8), "$leg", ((6, 0.8), (4, 1.4), (-3, 0.6)))
    thigh(s, "legRight", 0.6, -27)
    # The near wing, folded to a long point.
    s.solid("cape", [(-6, -38.5), (2, -40), (6, -35), (1, -30), (-12, -30)], *plume, width=0.9)
    s.poly("cape", [(-6, -33), (-1, -30.5), (-17, -23)], "$quill", "$outline", 0.7)
    s.line("cape", -8, -34, 1, -35, 0.8, "$plumeDark")
    # The neck, an S in two lengths.
    s.bar("armFront", 4, -36.5, 10, -43, 4.6, "$plume", "$outline", 0.9)
    s.bar("armFront", 10, -43, 8, -50.6, 3.8, "$plume", "$outline", 0.9)
    s.oval("armFront", 10, -43, 2.1, 2.3, "$plume")
    s.line("armFront", 5, -39, 9, -43, 1.0, "$plumeLight")
    s.solid("armBack", [(8, -56), (-2, -61), (5, -53)], "$quill", width=0.7)
    s.solid("armBack", [(5, -55), (9, -57), (12.5, -54.5), (12, -50.5), (7, -49.5), (4.5, -52)], *plume, width=0.9)
    s.line("armBack", 8, -53.4, 11, -53.6, 1.1, "$skin")
    s.solid("armBack", [(11.5, -54.6), (28, -47), (27.5, -45.8), (11, -50.6)], "$beak", "$beakLight", "$beakDark",
            width=0.9)
    s.poly("armBack", [(24, -48.9), (31, -44.4), (23.4, -46.4)], "$blood", "$outline", 0.6)

    rig.clips = wader_clips() | gestures(
        ("look_round", "shift_weight"), ("body", "head", "headgear", "armBack", "armFront", "cape", "aura", "tail"),
        head=("headgear", "armBack"), legs=("legLeft", "legRight")) | wader_fall()
    return rig


def wader_fall():
    """The stilts fold under it, the body comes down on them and the long neck droops until the head lies in the silt."""
    # The head of the profile rides a limb's bone, which a fall may not slide forward: the neck swings right round under
    # its base, to the one angle that sets its end straight down, so the head only drops.
    end = (NECK_END[0] - NECK_BASE[0], NECK_END[1] - NECK_BASE[1])

    def fall(sign):
        def at(t, share, neck, ease=None):
            a = math.radians(neck)
            moved = (end[0] * math.cos(a) - end[1] * math.sin(a), end[0] * math.sin(a) + end[1] * math.cos(a))
            drop = 22 * share
            return key(t, {
                "body tail": pose(dy=drop, rot=sign * 5 * share),
                "cape": pose(dy=drop, rot=-14 * share),
                "aura": pose(dy=drop, sx=1 + 0.35 * share, sy=1 - 0.2 * share),
                "armFront": pose(dy=drop, rot=neck),
                "armBack": pose(min(0.0, moved[0] - end[0]), drop + moved[1] - end[1], -14 * min(1.0, share)),
                "head": pose(dy=drop + 3 * share, sy=1 - 0.6 * share),
                "headgear": pose(dx=sign * 7 * share, dy=drop + 15 * share, rot=sign * 62 * share),
                "legLeft": pose(dy=19 * share, rot=16 * share, sx=1 + 0.9 * share, sy=1 - 0.76 * share),
                "legRight": pose(dy=19 * share, rot=-16 * share, sx=1 + 0.9 * share, sy=1 - 0.76 * share),
            }, ease)

        return once(1.0, [at(0, 0, 0), at(0.34, 0.4, 24, "in"), at(0.66, 1.06, 152, "in"), at(0.82, 0.98, 146),
                          at(1, 1.0, 150)])

    return {"fallen_front": fall(-1), "fallen_back": fall(1)}


def wader_clips():
    def frame(t, body=(0, 0, 0), neck=0.0, stretch=1.0, nod=0.0, front=(0, 0, 1.0), flare=1.0, legs=(0, 0),
              lift=(0, 0), tail=0.0, ease=None):
        # `neck` turns the neck of the profile, `stretch` lengthens it and `nod` turns the head on its end; `front` is the
        # drop of neck and head and the growth of the beak as the front view sees a thrust.
        dx, dy, rot = body
        end = (NECK_END[0] - NECK_BASE[0], NECK_END[1] - NECK_BASE[1])
        a = math.radians(neck)
        moved = (end[0] * stretch * math.cos(a) - end[1] * stretch * math.sin(a),
                 end[0] * stretch * math.sin(a) + end[1] * stretch * math.cos(a))
        return key(t, {
            "body": pose(dx, dy, rot),
            "armFront": pose(dx, dy, neck, stretch, stretch),
            "armBack": pose(dx + moved[0] - end[0], dy + moved[1] - end[1], nod),
            "cape": pose(dx, dy, rot - (flare - 1) * 60, flare, 1),
            # The front neck stretches or shortens so that it always reaches the head.
            "head": pose(0, dy, 0, 1, max(0.15, 1 - front[1] / 12)),
            "headgear": pose(0, dy + front[1], 0, front[2] * 1.0, front[2]),
            "aura": pose(0, dy, 0, flare, 1),
            "tail": pose(dx, dy, tail),
            "legLeft": pose(0, lift[0], legs[0]),
            "legRight": pose(0, lift[1], legs[1]),
        }, ease)

    idle = loop(3.0, [
        frame(0),
        frame(0.35, body=(0, 0.5, 0), neck=4, nod=5, front=(0.5, 0.9, 1.0), tail=4),
        frame(0.55, body=(0, 0.6, 0), neck=8, nod=14, front=(1.2, 2.2, 1.02), tail=2),
        frame(0.75, body=(0, 0.2, 0), neck=-2, nod=-4, tail=-3),
        frame(1),
    ])
    # A slow high step, the head going out ahead of each.
    def step(t, swing, up_l, up_r, bob, neck):
        return frame(t, body=(0, bob, 0), neck=neck, nod=-neck * 0.6, front=(bob * 0.4, bob * 0.6, 1.0),
                     legs=(swing, -swing), lift=(up_l, up_r), tail=swing * 0.3)

    walk = loop(1.1, [
        step(0, 13, 0, 0, 0.8, 10),
        step(0.25, 1, 0, -5.5, -1.0, -4),
        step(0.5, -13, 0, 0, 0.8, 10),
        step(0.75, -1, -5.5, 0, -1.0, -4),
        step(1, 13, 0, 0, 0.8, 10),
    ], stride=36)
    # The neck coils, and the beak goes out like a spear.
    thrust = once(0.75, [
        frame(0),
        frame(0.24, body=(-1.5, 0.5, -3), neck=-18, stretch=0.92, nod=4, front=(-2, -4, 0.9), flare=1.12, tail=8),
        frame(0.46, body=(-3, 1, -7), neck=-34, stretch=0.86, nod=10, front=(-4, -8, 0.82), flare=1.3, legs=(8, -6),
              tail=16),
        # Between the coil and the thrust the head rides the arc of the neck, not the straight line under it.
        frame(0.515, body=(1, 2, 3.5), neck=20, stretch=1.1, nod=-4, front=(1, 3, 1.07), flare=1.2, legs=(-3, 5)),
        frame(0.57, body=(5, 3, 14), neck=72, stretch=1.35, nod=-18, front=(6, 14, 1.32), flare=1.1, legs=(-12, 14),
              tail=-14, ease="out"),
        frame(0.72, body=(4, 2.6, 12), neck=66, stretch=1.3, nod=-16, front=(5.4, 12.5, 1.28), flare=1.05,
              legs=(-9, 12), tail=-10),
        frame(0.86, body=(2, 1.3, 6), neck=33, stretch=1.15, nod=-8, front=(2.7, 6.2, 1.14), tail=-5),
        frame(1),
    ], marks=(0.46, 0.57, 0.72))
    return {"idle": idle, "walk": walk, "attack": thrust}


if __name__ == "__main__":
    snapper().write()
    wader().write()
