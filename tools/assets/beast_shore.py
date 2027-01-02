#!/usr/bin/env python3
"""Draws the two beasts of the Sunless Shore: `python3 -I tools/assets/beast_shore.py` from anywhere.

The gloom snapper is a pale, blind, shelled jaw the size of a boulder that lies in the silt with its fin showing. The
pale wader is a tall, thin bird with no eyes and a beak like a lance. The script writes
resources/art/monsters/gloom_snapper.cvg.json and pale_wader.cvg.json whole.
"""

import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

from rig_shapes import Rig, arc, hull, key, loop, once, pivots, pose  # noqa: E402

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

    rig.clips = snapper_clips()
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
    return {"idle": idle, "walk": walk, "attack": bite, "hidden": hidden, "emerge": emerge}


if __name__ == "__main__":
    snapper().write()
