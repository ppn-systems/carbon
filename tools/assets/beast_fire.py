#!/usr/bin/env python3
"""Draws the two beasts of the Sea of Fire: magma_tortoise and kiln_hound.

Usage: python3 -I tools/assets/beast_fire.py
"""

import math
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

from rig_shapes import Rig, arc, gestures, hull, key, loop, mirrored, once, pivots, pose, shrunk, sprawl  # noqa: E402


def flame(view, bone, x, y, w, h, lean=0.0, tag=None):
    """A tongue of fire standing on (x, y): red outside, orange within, a white-gold heart."""
    for scale, colour, line in ((1.0, "$fire", "$fireDeep"), (0.66, "$fireLight", None), (0.34, "$fireCore", None)):
        ww, hh = w * scale, h * scale
        tongue = [(x - ww / 2, y - hh * 0.18), (x - ww * 0.28 + lean * scale, y - hh * 0.62),
                  (x + lean * scale * 1.6, y - hh), (x + ww * 0.42 + lean * scale * 0.5, y - hh * 0.5),
                  (x + ww / 2, y - hh * 0.16), (x + ww * 0.22, y), (x - ww * 0.22, y)]
        view.poly(bone, hull(tongue), colour, line, 0.6, tag=tag)


# ------------------------------------------------------------------------------------------------ magma tortoise


def tortoise():
    rig = Rig(
        "magma_tortoise", build="beast", designHeight=42.0, worldHeight=46.0, impactMaterial="stone", arrival="burn",
        deathStyle="collapse", windupTremble=0.3, headTopOffset=43.0, accentColor="#FB923C",
        bonePivots=pivots(root=(0, 0), legLeft=(-14, -12), legRight=(14, -12), body=(0, -12), armBack=(-19, -14),
                          armFront=(19, -14), head=(0, -14), headgear=(0, -30), cape=(0, -2), tail=(0, -14),
                          aura=(0, -34)),
        sideBonePivots=pivots(legLeft=(-17, -12), armBack=(-9, -13), armFront=(9, -13), legRight=(12, -12),
                              head=(15, -15), tail=(-25, -14), cape=(8, -2), headgear=(-3, -30), aura=(-3, -34)),
        palette={
            "outline": "#160E10", "basaltDark": "#2A2226", "basalt": "#453A40", "basaltLight": "#6E5F66",
            "hideDark": "#331F1E", "hide": "#54342E", "hideLight": "#7A4C3E", "claw": "#C9B7A4",
            "fireDeep": "#9A2A0E", "fire": "#EA580C", "fireLight": "#FB923C", "fireCore": "#FEF08A", "eye": "#FFF3B0",
            "socket": "#140806",
        },
        markers={"eyes": [{"x": -4.4, "y": -17}, {"x": 4.4, "y": -17}], "eyesSide": [{"x": 25.5, "y": -18}],
                 "crown": {"x": 0, "y": -46}, "eyeGlowColor": "#FDBA74"},
        lights=[{"offsetX": 0, "offsetY": -24, "radius": 92, "color": "#FB923C", "intensity": 0.7,
                 "breathSeconds": 3.6, "windupScale": 1.8}],
    )
    rig.shadow(27, 5.2)

    def leg(view, bone, x, top, width, far=False, claws=(-1, 0, 1)):
        base = "$hideDark" if far else "$hide"
        view.solid(bone, hull([(x - width * 0.42, top), (x + width * 0.42, top), (x + width * 0.72, -2.4),
                               (x + width * 0.56, 0.6), (x - width * 0.56, 0.6), (x - width * 0.72, -2.4)]),
                   base, None if far else "$hideLight", "$hideDark")
        # A knob of cooled rock on the knee, and the fire in the crease above the foot.
        view.poly(bone, [(x - width * 0.56, top + 3.4), (x - width * 0.1, top + 1.6), (x + width * 0.56, top + 3.0),
                         (x + width * 0.3, top + 7.0), (x - width * 0.4, top + 6.4)],
                  "$basaltDark" if far else "$basalt", "$outline", 0.6)
        view.line(bone, x - width * 0.4, -3.6, x + width * 0.4, -3.2, 0.9, "$fire")
        for c in claws:
            cx = x + c * width * 0.34
            view.poly(bone, [(cx - 1.2, -0.8), (cx + 1.2, -0.8), (cx + c * 0.5, 2.0)], "$claw", "$outline", 0.5)

    def dome(view, bone, outline_points, plates):
        """The shell: the fire under it first, then the crust in plates with the cracks left open between them."""
        view.poly(bone, outline_points, "$fire", "$outline", 1.3)
        view.poly(bone, shrunk(outline_points, 4.0), "$fireLight")
        view.poly(bone, shrunk(outline_points, 10.0), "$fireCore")
        for points, tone in plates:
            base, light, dark = (("$basalt", "$basaltLight", "$basaltDark") if tone
                                 else ("$basaltDark", "$basalt", "$outline"))
            view.solid(bone, hull(shrunk(hull(points), 0.9)), base, light, dark, outline="$fireDeep", width=0.7, lit=0.34, shade=0.3)

    def rim(view, bone, left, right, y):
        """The skirt of the shell: a row of blunt scutes hanging over the legs."""
        count = 5
        step = (right - left) / count
        for i in range(count):
            x = left + step * i
            drop = 1.6 if i in (1, 3) else 0.0
            view.solid(bone, [(x + 0.5, y - 4.6), (x + step - 0.5, y - 4.6), (x + step + 0.4, y + drop),
                              (x + step / 2, y + 2.4 + drop), (x - 0.4, y + drop)], "$basalt", "$basaltLight",
                       "$basaltDark", outline="$outline", width=0.9, lit=0.3, shade=0.34)

    def vent(view, bone, x, y, w, h, lean):
        """A broken chimney of basalt with its fire."""
        view.solid(bone, [(x - w / 2, y), (x - w * 0.26 + lean, y - h), (x + w * 0.26 + lean, y - h), (x + w / 2, y)],
                   "$basalt", "$basaltLight", "$basaltDark", width=1.0)
        view.oval(bone, x + lean, y - h, w * 0.24, 1.3, "$fireCore", "$fireDeep", 0.6)

    def burst(view, x, reach, side):
        # The ground it burns, drawn on `cape` and there only while it burns.
        spots = ((-reach, -1), (-reach * 0.55, 1.5), (reach * 0.55, 1.5), (reach, -1)) if not side else \
            ((-reach * 0.1, 1.5), (reach * 0.35, -1), (reach * 0.75, 1), (reach * 1.15, -0.5))
        for i, (dx, dy) in enumerate(spots):
            view.oval("cape", x + dx, dy, 4.6, 1.7, "$fire", "$fireDeep", 0.6)
            flame(view, "cape", x + dx, dy, 6.2, 9 + (i % 2) * 3.5, lean=(dx > 0) - (dx < 0))

    def motes(view, spots):
        for x, y, r in spots:
            view.poly("aura", [(x, y - r * 1.6), (x + r, y), (x, y + r), (x - r, y)], "$fireLight")

    # ---- front ----
    f = rig.front
    for s, hind in ((-1, "armBack"), (1, "armFront")):
        leg(f, hind, s * 20, -16, 8.0, far=True, claws=(s,))
    top = [(-24, -12), (-25, -22), (-18, -33), (-8, -38), (8, -38), (18, -33), (25, -22), (24, -12), (14, -8), (-14, -8)]
    dome(f, "body", top, [
        ([(-8, -37.5), (8, -37.5), (10, -28), (0, -25), (-10, -28)], True),
        ([(-18, -32.5), (-8.6, -37.4), (-10.4, -28), (-17, -23)], True),
        ([(8.6, -37.4), (18, -32.5), (17, -23), (10.4, -28)], False),
        ([(-24.6, -22), (-18.4, -32), (-17.4, -23), (-16, -13), (-23.6, -13)], False),
        ([(18.4, -32), (24.6, -22), (23.6, -13), (16, -13), (17.4, -23)], False),
        ([(-16.6, -22.4), (-10, -27), (0, -24), (-2, -18), (-14, -15)], False),
        ([(0, -24), (10, -27), (16.6, -22.4), (14, -15), (2, -18)], True),
    ])
    rim(f, "body", -24.5, 24.5, -11)
    vent(f, "headgear", -13, -32, 9, 10, -2.0)
    vent(f, "headgear", 9, -35, 10, 12, 1.5)
    vent(f, "headgear", 19, -26, 6, 7, 2.0)
    for s, fore in ((-1, "legLeft"), (1, "legRight")):
        leg(f, fore, s * 14.5, -14, 10.5)
    f.solid("head", [(-8, -21), (-4.6, -24), (4.6, -24), (8, -21), (8.6, -13), (4, -6.6), (-4, -6.6), (-8.6, -13)],
            "$hide", "$hideLight", "$hideDark", width=1.1)
    f.solid("head", [(-8.6, -20.4), (-4.6, -25), (4.6, -25), (8.6, -20.4), (0, -19)], "$basalt", "$basaltLight",
            "$basaltDark", width=0.9)
    for s in (-1, 1):
        f.oval("head", s * 4.4, -17, 2.4, 2.0, "$socket")
        f.oval("head", s * 4.4, -17, 1.4, 1.3, "$fireLight")
        f.oval("head", s * 4.4 - 0.4, -17.4, 0.6, 0.6, "$eye")
        f.poly("head", [(s * 7.6, -21.4), (s * 1.4, -18.2), (s * 1.6, -16.6), (s * 7.2, -18.6)], "$basaltDark",
               "$outline", 0.6)
    f.poly("head", [(-5.4, -12.4), (5.4, -12.4), (2.6, -8.4), (-2.6, -8.4)], "$hideDark", "$outline", 0.7)
    f.line("head", -4.4, -11.4, 4.4, -11.4, 1.0, "$fire")
    f.poly("head", [(-2.4, -12.8), (2.4, -12.8), (0, -8.8)], "$claw", "$outline", 0.6)
    burst(f, 0, 27, False)
    motes(f, ((-18, -43, 1.3), (3, -50, 1.0), (15, -46, 1.5), (-6, -45, 0.9)))

    # ---- back ----
    b = rig.back
    b.solid("head", [(-6, -24), (6, -24), (7, -16), (-7, -16)], "$hideDark", width=1.0)
    for s, fore in ((-1, "legLeft"), (1, "legRight")):
        leg(b, fore, s * 19, -16, 8.0, far=True, claws=(s,))
    dome(b, "body", top, [
        ([(-9, -37.5), (9, -37.5), (7, -26), (-7, -26)], False),
        ([(-18, -32.5), (-9.6, -37.4), (-7.6, -26), (-16, -21)], True),
        ([(9.6, -37.4), (18, -32.5), (16, -21), (7.6, -26)], True),
        ([(-24.6, -22), (-18.4, -31.4), (-16.4, -21), (-15, -13), (-23.6, -13)], True),
        ([(18.4, -31.4), (24.6, -22), (23.6, -13), (15, -13), (16.4, -21)], False),
        ([(-15.6, -20.4), (-7, -25), (-0.6, -25), (-0.6, -10), (-13, -10.5)], True),
        ([(0.6, -25), (7, -25), (15.6, -20.4), (13, -10.5), (0.6, -10)], False),
    ])
    rim(b, "body", -24.5, 24.5, -11)
    vent(b, "headgear", -9, -35, 10, 12, -1.5)
    vent(b, "headgear", 13, -32, 9, 10, 2.0)
    vent(b, "headgear", -19, -26, 6, 7, -2.0)
    for s, hind in ((-1, "armBack"), (1, "armFront")):
        leg(b, hind, s * 13, -13, 10.5)
    b.solid("tail", [(-3.4, -13), (3.4, -13), (0, -2)], "$hide", "$hideLight", "$hideDark")
    motes(b, ((18, -43, 1.3), (-3, -50, 1.0), (-15, -46, 1.5)))

    # ---- profile, facing east ----
    s = rig.side
    leg(s, "armBack", -9, -15, 7.5, far=True, claws=(1,))
    leg(s, "armFront", 10, -15, 7.5, far=True, claws=(1,))
    s.solid("tail", [(-23, -17), (-23, -10), (-33, -6)], "$hide", "$hideLight", "$hideDark")
    profile = [(-27, -12), (-27, -21), (-20, -32), (-9, -38), (3, -38), (13, -32), (19, -22), (19, -13), (9, -8), (-18, -8)]
    dome(s, "body", profile, [
        ([(-9, -37.5), (3, -37.5), (5, -28), (-4, -25), (-12, -29)], True),
        ([(-20, -31.5), (-9.6, -37.4), (-12.6, -29), (-20, -23)], True),
        ([(3.6, -37.4), (12.8, -31.6), (10, -24), (5.6, -28)], False),
        ([(-26.6, -21), (-20.4, -31), (-20.4, -23), (-18, -13), (-26, -13)], False),
        ([(13.4, -31), (18.6, -22), (18.4, -14), (11, -14), (10.6, -23)], True),
        ([(-19.6, -22.4), (-12, -28), (-4.4, -24), (-6, -15), (-16, -14)], False),
        ([(-3.6, -24), (5.4, -27.4), (10, -23), (9.6, -14), (-5, -15)], True),
    ])
    rim(s, "body", -27, 19, -11)
    vent(s, "headgear", -15, -33, 10, 11, -2.5)
    vent(s, "headgear", 1, -36, 9, 11, 0.5)
    s.solid("head", [(13, -19), (18, -23), (27, -22.5), (32, -17), (31, -11), (24, -8), (14, -9)], "$hide", "$hideLight",
            "$hideDark", width=1.1)
    s.solid("head", [(13.4, -20), (18.4, -24.4), (27, -23.6), (30, -19.4), (21, -19)], "$basalt", "$basaltLight",
            "$basaltDark", width=0.9)
    s.oval("head", 25.5, -18, 2.2, 1.8, "$socket")
    s.oval("head", 25.8, -18, 1.3, 1.2, "$fireLight")
    s.oval("head", 25.5, -18.4, 0.55, 0.55, "$eye")
    s.poly("head", [(22.4, -21.8), (29.4, -19.6), (28.8, -18), (22.6, -19.4)], "$basaltDark", "$outline", 0.6)
    s.poly("head", [(31.4, -15.8), (33, -13), (30.6, -11.4)], "$claw", "$outline", 0.6)
    s.line("head", 22, -11.6, 31, -12.8, 1.1, "$fire")
    leg(s, "legLeft", -18, -15, 10.0)
    leg(s, "legRight", 13, -15, 10.0)
    burst(s, 14, 22, True)
    motes(s, ((-19, -45, 1.4), (-6, -50, 1.0), (4, -48, 1.5), (-27, -35, 0.9)))

    legs = ("legLeft", "armBack", "armFront", "legRight")
    rig.clips = gestures(("sniff", "stretch"), ("body", "headgear", "head", "tail", "aura") + legs, head=("head",)) | \
        tortoise_fall() | tortoise_clips()
    return rig


def tortoise_fall():
    """The shell comes down over legs that give way outwards, the head lolls out along the ground and the vents tip."""
    def fall(sign):
        def at(t, share, ease=None):
            return key(t, {
                "body tail": pose(dy=9.5 * share, rot=sign * 2 * share),
                "headgear": pose(dy=10.5 * share, rot=sign * 9 * share),
                "head": pose(dx=3.5 * share, dy=11 * share, rot=13 * share),
                "legLeft armBack": pose(dy=6.5 * share, rot=24 * share, sx=1 + 0.2 * share, sy=1 - 0.5 * share),
                "legRight armFront": pose(dy=6.5 * share, rot=-24 * share, sx=1 + 0.2 * share, sy=1 - 0.5 * share),
                "aura cape": pose(sx=1 - share, sy=1 - share),
            }, ease)

        return once(1.2, [at(0, 0), at(0.3, 0.25, "in"), at(0.62, 1.08, "in"), at(0.8, 0.96), at(1, 1.0)])

    return {"fallen_front": fall(-1), "fallen_back": fall(1)}


def tortoise_clips():
    def frame(t, lift=0.0, dx=0.0, tilt=0.0, head=(0, 0, 0), fore=(0, 0), hind=(0, 0), left=None, right=None,
              embers=(0, 1.0), fire=0.0, ease=None):
        # `fore` and `hind` are (turn, lift). In profile the front legs of the beast are `legRight` and `armFront`, the
        # hind ones `legLeft` and `armBack`; seen head on the front pair is `legLeft` and `legRight`.
        return key(t, {
            "body": pose(dx, lift, tilt),
            "headgear": pose(dx, lift, tilt),
            "tail": pose(dx, lift),
            "head": pose(dx + head[0], lift + head[1], head[2]),
            "legRight": pose(dx * 0.5, fore[1], fore[0]),
            "armFront": pose(dx * 0.5, fore[1] * 0.8, fore[0] * 0.8),
            "legLeft": pose(dx * 0.3, hind[1] if left is None else left, hind[0]),
            "armBack": pose(dx * 0.3, hind[1] * 0.8, hind[0] * 0.8),
            "aura": pose(0, lift + embers[0], 0, embers[1], embers[1]),
            "cape": pose(0, 0, 0, fire, fire),
        }, ease)

    idle = loop(3.2, [
        frame(0),
        frame(0.25, lift=0.4, embers=(-1.5, 1.06)),
        frame(0.5, lift=0.8, head=(0.4, 0.9, 0), embers=(-3, 0.9)),
        frame(0.75, lift=0.4, embers=(-1, 1.1)),
        frame(1),
    ])
    walk = loop(1.2, [
        frame(0, tilt=-1.6, left=-4.5, fore=(6, 0), hind=(-6, 0)),
        frame(0.25, lift=1.6, head=(1.2, 1.0, 4), fore=(-14, -1.5), hind=(14, 0), embers=(-2, 1.05)),
        frame(0.5, tilt=1.6, fore=(-6, -4.5), hind=(6, 0)),
        frame(0.75, lift=1.6, head=(1.2, 1.0, -3), fore=(14, 0), hind=(-14, -1.5), embers=(-1, 0.95)),
        frame(1, tilt=-1.6, left=-4.5, fore=(6, 0), hind=(-6, 0)),
    ], stride=22)
    bite = once(0.75, [
        frame(0),
        frame(0.25, dx=-1.5, head=(-5, -1, -4)),
        frame(0.46, dx=-2.5, lift=0.6, head=(-8, -2, -8), embers=(0, 1.3)),
        frame(0.6, dx=3.5, head=(8, 2.5, 10), ease="out"),
        frame(0.76, dx=3, head=(6.5, 2, 7)),
        frame(1),
    ], marks=(0.46, 0.6, 0.76))
    # It heaves its front up, and brings it down so that the ground catches.
    stamp = once(1.3, [
        frame(0),
        frame(0.24, lift=-3, tilt=-6, head=(-1, -4, -8), fore=(-18, -5), embers=(-2, 1.2)),
        frame(0.48, lift=-7, dx=-1.5, tilt=-11, head=(-2, -8, -14), fore=(-32, -11), hind=(6, 1), embers=(-5, 1.5)),
        frame(0.6, lift=2.6, dx=1.5, tilt=4, head=(2, 3, 8), fore=(6, 1.5), embers=(1, 1.7), fire=1.0, ease="in"),
        frame(0.72, lift=1.8, dx=1, tilt=2, head=(1.4, 2.4, 5), fore=(3, 1), embers=(-4, 1.9), fire=1.25, ease="out"),
        frame(0.86, lift=0.6, head=(0.4, 0.8, 1), embers=(-6, 1.4), fire=0.9),
        frame(1),
    ], marks=(0.48, 0.6, 0.86))
    return {"idle": idle, "walk": walk, "attack": bite, "attack_slam": stamp}


# ------------------------------------------------------------------------------------------------ kiln hound


def hound():
    rig = Rig(
        "kiln_hound", build="beast", designHeight=36.0, worldHeight=38.0, impactMaterial="ember", arrival="leap",
        deathStyle="collapse", windupTremble=0.5, headTopOffset=37.0, accentColor="#F97316",
        bonePivots=pivots(root=(0, 0), legLeft=(-6, -15), legRight=(6, -15), body=(0, -18), armBack=(-5, -15),
                          armFront=(5, -15), head=(0, -24), headgear=(0, -24), cape=(0, -18), tail=(0, -22),
                          aura=(0, -28)),
        sideBonePivots=pivots(legLeft=(-11, -17), armBack=(-8, -17), armFront=(6, -17), legRight=(9, -17),
                              head=(9, -23), tail=(-14, -23), cape=(0, -18), aura=(-2, -30)),
        palette={
            "outline": "#0E0A0C", "sootDark": "#1D171B", "soot": "#342A30", "sootLight": "#5A4A52",
            "ash": "#8C7B80", "fireDeep": "#9A2A0E", "fire": "#EA580C", "fireLight": "#FB923C", "fireCore": "#FEF08A",
            "eye": "#FFF3B0", "fang": "#F5E9D8",
        },
        markers={"eyes": [{"x": -3.4, "y": -30.7}, {"x": 3.4, "y": -30.7}], "eyesSide": [{"x": 16.6, "y": -29}],
                 "crown": {"x": 0, "y": -40}, "eyeGlowColor": "#FDBA74"},
        lights=[{"offsetX": 0, "offsetY": -18, "radius": 64, "color": "#F97316", "intensity": 0.6,
                 "breathSeconds": 1.6, "windupScale": 1.8}],
    )
    rig.shadow(13, 3.2)
    coat = ("$soot", "$sootLight", "$sootDark")

    def leg(view, bone, hip, knee, hock, foot, thick=5.4, far=False):
        tones = ("$sootDark", None, None) if far else coat
        view.limb(bone, hip, knee, thick, 3.0, *tones)
        view.limb(bone, knee, hock, 3.2, 2.0, *tones)
        view.limb(bone, hock, foot, 2.2, 1.8, *tones)
        x, y = foot
        view.solid(bone, [(x - 1.6, y - 1.4), (x + 1.4, y - 1.8), (x + 3, y + 0.6), (x - 1.6, y + 0.8)], tones[0])
        if not far:
            # The paws still glow from the ground it came out of.
            view.line(bone, x - 1.0, y + 0.4, x + 2.2, y + 0.2, 0.9, "$fire")

    def ears(view, bone, pairs):
        for points, inner in pairs:
            view.solid(bone, points, "$soot", "$sootLight", None)
            view.poly(bone, inner, "$fire")

    def embers(view, spots):
        for x, y, r in spots:
            view.poly("aura", [(x, y - r * 1.7), (x + r, y), (x, y + r), (x - r, y)], "$fireLight")

    # ---- front ----
    f = rig.front
    for sx, hind in ((-1, "armBack"), (1, "armFront")):
        leg(f, hind, (sx * 5, -18), (sx * 10, -12), (sx * 9.6, -6), (sx * 10, -2.4), thick=4.4, far=True)
    flame(f, "tail", 0, -24, 8, 16, lean=3)
    chest = [(-9.6, -24), (-5, -28), (5, -28), (9.6, -24), (8, -14), (3, -10), (-3, -10), (-8, -14)]
    f.poly("body", chest, "$fire", "$outline", 1.2)
    f.poly("body", shrunk(chest, 2.6), "$fireLight")
    f.poly("body", shrunk(chest, 6.0), "$fireCore")
    # Ribs of soot over the fire, closing from both flanks on a breastbone.
    for sx in (-1, 1):
        for i, y in enumerate((-23.4, -19.2, -15.0)):
            reach = 9.0 - i * 0.9
            f.limb("body", (sx * reach, y - 1.2), (sx * 0.7, y + 2.0), 3.0, 1.8, *coat, width=0.7)
    f.limb("body", (0, -24), (0, -11), 2.2, 1.6, "$soot", width=0.7)
    for sx, fore in ((-1, "legLeft"), (1, "legRight")):
        f.solid(fore, hull([(sx * 6.6, -22), (sx * 10.6, -21), (sx * 10, -15), (sx * 7, -14)]), *coat)
        leg(f, fore, (sx * 8.4, -17), (sx * 8.8, -10), (sx * 7.4, -6), (sx * 7.6, -1), thick=4.6)
    ears(f, "headgear", (
        ([(-7.4, -32.4), (-9.6, -44.4), (-2.6, -35.4)], [(-6.6, -34.4), (-8.2, -41), (-4.2, -35.4)]),
        ([(2.6, -35.4), (9.6, -44.4), (7.4, -32.4)], [(4.2, -35.4), (8.2, -41), (6.6, -34.4)]),
    ))
    f.solid("head", [(-7.6, -34.4), (-3.6, -37.4), (3.6, -37.4), (7.6, -34.4), (6, -27.4), (2.8, -22.4), (-2.8, -22.4), (-6, -27.4)],
            *coat, width=1.1)
    for sx in (-1, 1):
        f.poly("head", [(sx * 5.4, -32.2), (sx * 1.4, -30), (sx * 4.4, -29.4)], "$fireLight", "$fireDeep", 0.5)
        f.oval("head", sx * 3.4, -30.7, 0.8, 0.8, "$eye")
        f.poly("head", [(sx * 2.6, -24), (sx * 0.9, -23.8), (sx * 1.9, -20.8)], "$fang", "$outline", 0.4)
    f.solid("head", [(-2.2, -27.4), (2.2, -27.4), (2.8, -23.4), (0, -21.8), (-2.8, -23.4)], "$sootLight", None, None)
    f.oval("head", 0, -25, 1.5, 1.1, "$outline")
    embers(f, ((-13, -32, 1.1), (12, -36, 0.9), (14, -20, 0.8)))

    # ---- back ----
    b = rig.back
    ears(b, "headgear", (
        ([(-7, -29), (-9.4, -40), (-2.4, -32)], [(-6.4, -32), (-7.8, -36), (-5, -32.4)]),
        ([(2.4, -32), (9.4, -40), (7, -29)], [(5, -32.4), (7.8, -36), (6.4, -32)]),
    ))
    b.solid("head", hull([(-7, -31), (-3, -34), (3, -34), (7, -31), (5, -24), (-5, -24)]), *coat, width=1.1)
    for sx, fore in ((-1, "legLeft"), (1, "legRight")):
        leg(b, fore, (sx * 6, -19), (sx * 10, -13), (sx * 9.6, -7), (sx * 10, -2.6), thick=4.4, far=True)
    rump = [(-9, -25), (-4, -28), (4, -28), (9, -25), (9, -16), (4, -12), (-4, -12), (-9, -16)]
    b.solid("body", rump, *coat, width=1.2)
    for y, w in ((-24.6, 2.2), (-20.6, 2.8), (-16.4, 2.4)):
        b.poly("body", [(-w, y), (0, y - 2.4), (w, y), (0, y + 1.2)], "$fire", "$fireDeep", 0.6)
    for sx, hind in ((-1, "armBack"), (1, "armFront")):
        leg(b, hind, (sx * 6.6, -17), (sx * 8, -10), (sx * 6, -6), (sx * 6.4, -1))
    flame(b, "tail", 0, -22, 9.5, 20, lean=-3)
    embers(b, ((13, -32, 1.1), (-12, -36, 0.9), (-14, -20, 0.8)))

    # ---- profile, facing east ----
    s = rig.side
    leg(s, "armBack", (-8, -19), (-4, -11), (-10, -7), (-8, -1.6), far=True)
    leg(s, "armFront", (7, -18), (9, -10), (11, -6), (13, -1.6), thick=4.4, far=True)
    # The tail: a thin root of soot and the fire it carries, curled up over the back.
    s.limb("tail", (-14, -23), (-21, -27), 3.0, 2.0, *coat)
    flame(s, "tail", -21.6, -25.4, 7.6, 15, lean=-4)
    # The fire in its belly first; the barrel of soot is the back and the brisket over it, with ribs between.
    barrel = [(-13, -25), (-4, -27), (6, -28), (13, -23), (11, -15), (5, -14), (-5, -19), (-14, -19)]
    s.poly("body", hull(barrel), "$fire", "$outline", 1.2)
    s.poly("body", hull(shrunk(hull(barrel), 2.8)), "$fireLight")
    s.poly("body", [(-3, -22), (4, -23), (6, -18), (0, -18)], "$fireCore")
    s.solid("body", hull([(-15, -23), (-12, -26.6), (-3, -28), (7, -29.6), (13, -25), (6, -23.6), (-5, -23.4)]), *coat)
    for x, lean in ((-4.6, -2.0), (0.2, -2.2), (5.2, -2.4)):
        s.limb("body", (x + 1.6, -25), (x + lean, -15.6), 2.8, 1.7, *coat, width=0.7)
    s.solid("body", hull([(-5, -19.6), (2, -17), (10, -17.6), (11.4, -14), (4, -13.4)]), *coat, width=0.8)
    s.solid("body", hull([(7, -27), (13, -25), (14, -18), (10, -14.6), (7.4, -20)]), *coat)
    s.solid("body", hull([(-16, -24), (-10, -27), (-5, -22), (-8, -16), (-14, -17)]), *coat)
    # A hackle of small flames along the spine.
    for x, y, h in ((-7, -26.6, 5.2), (-1, -27.6, 6.6), (5, -28.8, 5.6)):
        flame(s, "body", x, y, 4.4, h, lean=-2.2)
    ears(s, "head", (
        ([(9.4, -32), (6.6, -42), (13.6, -34)], [(10, -33.4), (8.4, -38.6), (12.4, -34)]),
    ))
    s.solid("head", hull([(7, -23), (8, -31), (13, -34.6), (17, -32), (17, -26), (12, -20)]), *coat, width=1.1)
    s.solid("head", hull([(15, -31.6), (19, -30), (25, -27), (25, -24.4), (16, -24)]), *coat, width=1.0)
    s.solid("head", [(14, -23), (22, -22.4), (23, -20.6), (16, -19.6)], "$sootDark")
    s.line("head", 15.6, -23.4, 23.4, -23.6, 1.3, "$fire")
    for x in (18.4, 22.4):
        s.poly("head", [(x - 0.8, -24.6), (x + 0.8, -24.4), (x + 0.2, -21.6)], "$fang", "$outline", 0.4)
    s.oval("head", 25, -26, 1.4, 1.5, "$outline")
    s.poly("head", [(13.4, -30.6), (18.6, -29), (15.4, -27.4)], "$fireLight", "$fireDeep", 0.5)
    s.oval("head", 16.2, -29, 0.8, 0.8, "$eye")
    leg(s, "legLeft", (-11, -20), (-7.6, -11), (-15, -7.4), (-13, -1))
    leg(s, "legRight", (10, -18), (11.4, -10), (15, -5.8), (18.6, -1), thick=4.8)
    embers(s, ((-26, -40, 1.2), (-9, -36, 0.9), (-18, -14, 0.8), (3, -38, 0.7)))

    legs = ("legLeft", "armBack", "armFront", "legRight")
    rig.clips = gestures(("sniff", "stretch"), ("body", "headgear", "head", "tail", "aura") + legs,
                         head=("head", "headgear")) | \
        sprawl(("body", "tail"), "head", legs, drop=9.5, bow=24, extra=("aura",)) | hound_clips()
    for name in ("fallen_front", "fallen_back"):
        for frame in rig.clips[name]["tracks"]:
            frame["bones"]["headgear"] = {"dy": frame["bones"]["head"].get("dy", 0)}
    return rig


def hound_clips():
    def frame(t, lift=0.0, dx=0.0, tilt=0.0, head=(0, 0, 0), fore=(0, 0), hind=(0, 0), pair=0.0, tail=(0, 1.0),
              embers=(0, 0, 1.0), air=False, ease=None):
        # `pair` swings the far leg of each pair against the near one, as a trot does.
        # The ears are `headgear` seen head on; the profile carries them on the head.
        # Off the ground the legs go with the body, hips and all; on it the feet stay where they stand.
        step = dx if air else dx * 0.6
        fore_y, hind_y = fore[1], hind[1]
        if air:
            fore_y += lift + math.sin(math.radians(tilt)) * 10
            hind_y += lift - math.sin(math.radians(tilt)) * 10
        return key(t, {
            "body": pose(dx, lift, tilt),
            "head": pose(dx + head[0], lift + head[1], head[2]),
            "headgear": pose(dx + head[0], lift + head[1] * 1.15, 0),
            "tail": pose(dx, lift, tail[0], tail[1], tail[1]),
            "legRight": pose(step, fore_y + min(0, -pair) * 0.18, fore[0] + pair),
            "armFront": pose(step, fore_y + min(0, pair) * 0.18, fore[0] - pair),
            "legLeft": pose(step, hind_y + min(0, pair) * 0.18, hind[0] - pair),
            "armBack": pose(step, hind_y + min(0, -pair) * 0.18, hind[0] + pair),
            "aura": pose(embers[0], lift + embers[1], 0, embers[2], embers[2]),
        }, ease)

    idle = loop(1.8, [
        frame(0),
        frame(0.25, lift=0.4, tail=(5, 1.08), embers=(0.5, -2, 1.05)),
        frame(0.5, lift=0.7, head=(0, 0.7, 2), tail=(-2, 0.94), embers=(0, -3.5, 0.9)),
        frame(0.75, lift=0.3, tail=(-6, 1.06), embers=(-0.5, -1.5, 1.1)),
        frame(1),
    ])
    walk = loop(0.5, [
        frame(0, pair=22, tail=(-6, 1.0)),
        frame(0.25, lift=-1.6, head=(0.5, 0.4, 2), tail=(4, 1.08), embers=(-2, -1, 1.05)),
        frame(0.5, pair=-22, tail=(-6, 0.96)),
        frame(0.75, lift=-1.6, head=(0.5, 0.4, -2), tail=(4, 1.08), embers=(-2, -1, 0.95)),
        frame(1, pair=22, tail=(-6, 1.0)),
    ], stride=30)
    bite = once(0.6, [
        frame(0),
        frame(0.24, dx=-1.5, head=(-3, -1.5, -10), hind=(-6, 0)),
        frame(0.44, dx=-3, lift=1.0, head=(-5, -2, -16), hind=(-10, 0.5), tail=(12, 1.2), embers=(0, 0, 1.3)),
        frame(0.56, dx=6, lift=0.4, tilt=4, head=(5, 2, 14), hind=(14, 0), fore=(-8, 0), tail=(-10, 1.1), ease="out"),
        frame(0.74, dx=5, head=(3.5, 1.5, 8), hind=(10, 0), fore=(-5, 0)),
        frame(1),
    ], marks=(0.44, 0.56, 0.74))
    # Flat to the ground, then off it in one bound with every leg stretched.
    leap = once(1.0, [
        frame(0),
        frame(0.24, lift=3.4, dx=-2, tilt=-3, head=(-1, 1.5, 6), fore=(-18, 1), hind=(20, 1), tail=(14, 1.15)),
        frame(0.44, lift=5, dx=-4, tilt=-5, head=(-2, 2.5, 10), fore=(-28, 1.5), hind=(32, 1.5), tail=(20, 1.35),
              embers=(1, 2, 1.4)),
        frame(0.58, lift=-12, dx=8, tilt=-10, head=(2, -1, -8), fore=(-48, 0), hind=(44, 0), tail=(-24, 1.3),
              embers=(-9, -6, 1.5), air=True, ease="out"),
        frame(0.72, lift=-6, dx=12, tilt=10, head=(2, 1.5, 12), fore=(-26, 0), hind=(30, -1), tail=(-12, 1.1),
              embers=(-12, -2, 1.2), air=True),
        frame(0.85, lift=2.4, dx=9, head=(1, 1.4, 6), fore=(-10, 0.5), hind=(-8, 0.5), embers=(-4, 0, 1.0)),
        frame(1),
    ], marks=(0.44, 0.72, 0.85))
    return {"idle": idle, "walk": walk, "attack": bite, "attack_leap": leap}


if __name__ == "__main__":
    tortoise().write()
    hound().write()
