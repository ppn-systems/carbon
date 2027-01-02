"""Sunless Shore, props 52 to 56."""

import math

from .shapes import LUMPY, blob, capsule, dome, dot, glow, limb, line, oval, path, poly, prop, shadow

INK = "#0B0E14"


def stone_palettes():
    keys = ("stone", "stoneShade", "stoneHi", "wet", "bud", "shine", "halo")
    rows = (("#4B5260", "#2E333F", "#747E8E", "#9FB8CA", "#8FE6D6", "#E4FFF9", "#7FE6D418"),
            ("#554E50", "#353033", "#82787A", "#B4AEB8", "#F2E3A0", "#FFFBE6", "#F0DC8A18"),
            ("#43534F", "#29332F", "#697E77", "#9CBFB6", "#A8D8FF", "#EAF6FF", "#9CCEFF18"))
    return [dict(zip(keys, row)) for row in rows]


def bud(x, y, r):
    return [oval(x, y, r * 2.8, r * 2.6, "$halo"), oval(x, y, r, r * 1.25, "$bud", INK, 0.8),
            dot(x - r * 0.3, y - r * 0.4, max(0.6, r * 0.38), "$shine")]


def mass(*pieces):
    """One stone out of several convex pieces: every outline first, then the fills, so that no seam shows."""
    return ([poly(piece, "$stone", INK, 1.6) for piece in pieces]
            + [poly(piece, "$stone") for piece in pieces])


def water(w, h):
    return [oval(0, 3, w, h, "#0A111C66"), oval(0, 3, w * 0.74, h * 0.7, "#0A111C70")]


def ripples(spots):
    return [line(x, y, x + length, y + 0.4, 0.9, "#A9C4D870") for x, y, length in spots]


def drowned_pillar(form):
    """Stone the black water has eaten thin: it stands on a narrow waist, its head still broad."""
    out = [shadow(3, 6, 29, 9, "45"), *water(32, 12)]
    if form == 0:
        out += mass([(-19, 7), (-13, -7), (-7, -16), (8, -14), (16, -6), (21, 7), (2, 11)],
                    [(-8, -12), (-4, -26), (-9, -44), (5, -44), (4, -28), (9, -11)],
                    [(-10, -39), (-23, -45), (-27, -57), (-19, -69), (-6, -73), (9, -85), (20, -79), (26, -61),
                     (21, -48), (8, -41)])
        out += [poly([(11, -83), (19.5, -78), (25, -61), (20.5, -49.5), (9, -43), (15, -58), (13, -71)], "$stoneShade"),
                poly([(-23, -47), (-11, -41), (7, -43), (16, -49), (-4, -49)], "$stoneShade"),
                poly([(-25, -57), (-18, -67.5), (-8, -71), (-12, -64), (-21, -55)], "$stoneHi"),
                poly([(-4, -73), (8, -82.5), (13, -79), (4, -74), (-6, -68)], "$stoneHi"),
                poly([(0, -42), (4, -43), (3, -29), (7.5, -12), (2, -13)], "$stoneShade"),
                poly([(5, -13), (15, -5.5), (20, 6.5), (9, 9), (9, -1)], "$stoneShade"),
                poly([(-12, -6), (-7, -14), (-3, -12), (-10, 2), (-16, 4)], "$stoneHi"),
                line(-5, -40, -1.5, -27, 1.6, "$stoneHi"), line(-1.5, -27, -4.5, -15, 1.4, "$stoneHi"),
                *path([(-1, -76), (2, -68), (-3, -60), (1, -53)], 1.2, INK),
                *(oval(x, y, r, r * 0.7, INK) for x, y, r in ((-17, -57, 2.4), (9, -71, 1.7), (13, -55, 2.0)))]
        strata = ([(-24, -51), (-15, -49), (-6, -51)], [(6, -63), (15, -61), (23, -64)],
                  [(-4, -31), (0, -29.5), (3, -31)], [(-13, -4), (-2, -2.5), (13, -5)])
        buds = [(-19, -45, 2.0), (17, -45, 1.6), (9, -86, 1.8)]
        drips = [(-21, -44, 12), (-11, -38, 9), (17, -44, 10)]
    else:
        # Two thin legs under one lintel: the water has cut a window through.
        out += mass([(-23, 8), (-17, -6), (-16, -30), (-18, -50), (-6, -54), (-7, -28), (-6, -6), (-3, 8)],
                    [(7, 9), (10, -5), (9, -28), (7, -48), (16, -52), (18, -30), (20, -6), (25, 8)],
                    [(-22, -52), (-20, -70), (-6, -79), (12, -76), (22, -62), (20, -50), (4, -45), (-10, -47)])
        out += [poly([(12, -75), (21, -62), (19, -50.5), (5, -46), (12, -60)], "$stoneShade"),
                poly([(-10, -50), (-9, -28), (-8, -6), (-5, 6), (-11, 6), (-12, -28)], "$stoneShade"),
                poly([(15, -48), (17, -28), (19, -6), (23, 7), (17, 7), (14, -28)], "$stoneShade"),
                poly([(-19, -68), (-6, -77), (4, -75), (-8, -68), (-17, -60)], "$stoneHi"),
                line(-14, -46, -14, -12, 1.6, "$stoneHi"), line(10.5, -42, 12, -12, 1.4, "$stoneHi")]
        strata = ([(-19, -62), (-6, -59), (6, -63), (19, -58)], [(-19, -54), (-4, -52), (8, -55), (18, -53)],
                  [(-15, -22), (-11, -21), (-8, -23)], [(10, -20), (14, -18), (17, -21)])
        buds = [(-3, -45, 1.9), (3, -43, 1.5), (13, -79, 1.8)]
        drips = [(-7, -45, 14), (0, -45, 9), (6, -45, 17)]
    for run in strata:
        out += path(run, 1.3, INK) + path([(x, y - 1.4) for x, y in run[:-1]], 0.8, "$stoneHi")
    # The band the water stands at, dark and wet.
    out += [oval(1, 6, 21, 4.5, "#0A111C80"), *path([(-17, 3), (-6, 6), (8, 5), (19, 2)], 1.4, "$wet")]
    for x, y, length in drips:
        out += [line(x, y, x, y + length, 0.8, "#A9C4D890"), dot(x, y + length + 2.2, 0.9, "#CFE4F2")]
    for x, y, r in buds:
        out += bud(x, y, r)
    out += ripples([(-31, 11, 9), (-12, 15, 8), (12, 14, 11), (24, 5, 7)])
    return out


def reeds(form):
    stalk, dark = "$stalk", "$stalkDark"
    out = [shadow(1, 4, 15, 5, "38"), *water(16, 6)]
    blades = (((-7, 3), (-12, -10), (-19, -17)), ((5, 3), (11, -11), (19, -15)), ((-2, 4), (-6, -14), (-7, -24)),
              ((3, 4), (7, -15), (6, -27)))
    for foot, mid, tip in blades:
        out += limb([foot, mid, tip], [2.6, 1.3], dark, INK, 0.7)
    lamps = (((-6, 3), (-10, -20), (-13, -36), 2.5), ((0, 4), (2, -25), (-1, -48), 3.0),
             ((5, 3), (9, -18), (11, -31), 2.3), ((2, 5), (-3, -8), (-9, -14), 1.7),
             ((-3, 5), (2, -10), (7, -17), 1.6))
    if form:
        lamps = (((-6, 3), (-8, -22), (-5, -43), 2.8), ((0, 4), (4, -18), (9, -38), 2.6),
                 ((5, 3), (12, -14), (17, -24), 2.0), ((-4, 5), (-11, -10), (-16, -23), 2.1),
                 ((2, 5), (0, -12), (1, -27), 1.9))
    for foot, mid, tip, r in lamps:
        out += limb([foot, mid, tip], [1.7, 1.4], stalk, INK, 0.7)
        x, y = tip
        out += [oval(x, y - r, r * 2.6, r * 2.8, "$halo"), oval(x, y - r, r, r * 1.6, "$light", INK, 0.8),
                oval(x - r * 0.28, y - r * 1.4, r * 0.38, r * 0.55, "$shine")]
    out += ripples([(-14, 6, 6), (6, 7, 8)])
    return out


def reed_palettes():
    keys = ("stalk", "stalkDark", "light", "shine", "halo")
    rows = (("#5E8C80", "#33524F", "#C8F5A8", "#FBFFF0", "#C8F5A818"),
            ("#5C7896", "#324660", "#9FE8F0", "#F0FFFF", "#9FE8F018"),
            ("#8A8A6A", "#515140", "#F7E29A", "#FFFBEA", "#F7E29A18"))
    return [dict(zip(keys, row)) for row in rows]


def wave_rock(form):
    """A rock the water has been at: smooth, notched at the waterline and, in one, bored right through."""
    out = [shadow(2, 6, 28, 9, "45"), *water(30, 11)]
    if form == 0:
        hole = [(-7, -12), (-2, -17), (5, -17), (10, -12), (11, -5), (6, 0), (-2, 1), (-7, -4)]
        out += mass([(-25, 7), (-25, -9), (-19, -21), (-7, -12), (-7, -4), (-9, 9)],
                    [(-19, -21), (-8, -27), (-2, -17), (-7, -12)],
                    [(-8, -27), (3, -31), (5, -17), (-2, -17)],
                    [(3, -31), (13, -26), (10, -12), (5, -17)],
                    [(13, -26), (21, -18), (11, -5), (10, -12)],
                    [(21, -18), (26, -6), (24, 6), (13, 9), (6, 0), (11, -5)],
                    [(-7, -4), (-2, 1), (6, 0), (13, 9), (-9, 9)])
        out += [poly([(-24, -9), (-18.5, -19.5), (-11, -22), (-16, -14), (-22, -3)], "$stoneHi"),
                poly([(-7, -26), (2, -29.5), (11, -26), (3, -24), (-8, -22)], "$stoneHi"),
                poly([(20, -16), (24.5, -6), (23, 4), (15, 7.5), (17, -6)], "$stoneShade"),
                *path(hole + hole[:1], 1.6, INK), *path([(-5.5, -4), (-2, -0.5), (5, -1.5), (9.5, -6)], 1.2, "$stoneHi"),
                *path([(-5.5, -11.5), (-1.5, -15.5), (4.5, -15.5), (8.5, -12)], 2.0, "$stoneShade")]
        pits = ((-18, -4, 2.2), (-14, 2, 1.3), (18, -8, 1.9), (2, -23, 1.4))
        buds = [(-18, -23, 1.6), (22, -18, 1.4)]
    else:
        # Slabs the waves have undercut, one lying on another.
        out += mass([(-26, 6), (-24, -1), (-12, -5), (14, -5), (25, 0), (23, 7), (2, 11)])
        out += mass([(-15, -4), (-11, -12), (9, -12), (14, -4)])
        out += mass([(-23, -15), (-19, -22), (-4, -26), (13, -23), (21, -17), (14, -11), (-12, -10)])
        out += [poly([(-20, -16), (-17, -20.5), (-4, -24), (8, -22), (-6, -19)], "$stoneHi"),
                poly([(-22, -1), (-12, -3.5), (6, -3.5), (-8, 0), (-19, 1)], "$stoneHi"),
                poly([(-10, -11), (9, -11), (12.5, -5), (-13, -5)], "$stoneShade"),
                poly([(13, -22), (20, -17), (14, -12), (6, -12)], "$stoneShade"),
                poly([(14, -4), (24, 0), (22, 6), (8, 8)], "$stoneShade")]
        pits = ((-12, -17, 2.0), (4, -18, 1.4), (-14, 4, 1.8), (10, 2, 1.2))
        buds = [(-23, -18, 1.5), (18, -6, 1.4)]
    for x, y, r in pits:
        out += [oval(x, y, r, r * 0.8, INK), oval(x, y + r * 0.45, r * 0.8, r * 0.3, "$stoneHi")]
    out += [*path([(-20, 6), (-8, 8), (8, 8), (20, 5)], 1.4, "$wet"),
            blob(-25, 9, 5, 3, LUMPY, "$stoneShade", INK, 1.0), blob(24, 10, 4, 2.6, LUMPY, "$stoneShade", INK, 1.0),
            dot(-26, 8, 1.1, "$stoneHi")]
    for x, y, r in buds:
        out += bud(x, y, r)
    out += ripples([(-31, 12, 8), (-8, 13, 9), (14, 13, 10)])
    return out


def shell_palettes():
    keys = ("shell", "shellShade", "shellHi", "rose", "roseShade", "glint")
    rows = (("#D9C6B2", "#9C8577", "#F5ECE0", "#C88E86", "#8C5A5C", "#F2FBFF"),
            ("#C4C8D6", "#838AA2", "#EEF0F8", "#9C93C0", "#665C8C", "#FFFFFF"),
            ("#DCD2A8", "#9E9470", "#F8F2D6", "#CFA070", "#8E6444", "#FFFBEF"))
    return [dict(zip(keys, row)) for row in rows]


def fan(x, y, r, fill, shade, turn=0.0):
    """A ribbed scallop lying on the heap, its hinge at (x, y)."""
    def at(angle, share):
        a = math.radians(angle + turn)
        return x + r * share * math.sin(a), y - r * share * math.cos(a)

    out = [poly([(x - r * 0.24, y + 0.6), at(-68, 0.82), at(-44, 0.98), at(-15, 1.0), at(15, 1.0), at(44, 0.98),
                 at(68, 0.82), (x + r * 0.24, y + 0.6)], fill, INK, 1.0)]
    out += [line(*at(k * 0.4, 0.22), *at(k, 0.9), 0.8, shade) for k in (-46, -23, 0, 23, 46)]
    return out


def whorl(x, y, r, fill, shade, hi, lean):
    """A spiral shell lying on its side, tip up and away."""
    out = []
    for i, (share, dx, dy) in enumerate(((1.0, 0.0, 0.0), (0.74, 0.72, -0.58), (0.52, 1.22, -1.06),
                                         (0.34, 1.56, -1.44))):
        cx, cy = x + dx * r * lean, y + dy * r
        out += [oval(cx, cy, r * share, r * share * 0.84, fill, INK, 1.0),
                oval(cx - r * share * 0.22, cy - r * share * 0.26, r * share * 0.46, r * share * 0.3, hi)]
    out += [oval(x - r * 0.3 * lean, y + r * 0.18, r * 0.52, r * 0.46, shade, INK, 0.8),
            oval(x - r * 0.36 * lean, y + r * 0.22, r * 0.28, r * 0.26, INK)]
    return out


def shells(form):
    out = [shadow(1, 5, 23, 7, "45"), blob(0, 1, 20, 7, LUMPY, "$shellShade", INK, 1.0)]
    if form == 0:
        out += (fan(-9, -2, 10, "$shell", "$shellShade", -22) + fan(8, -3, 12, "$rose", "$roseShade", 16)
                + whorl(-3, -8, 7.5, "$shell", "$roseShade", "$shellHi", 1)
                + fan(-15, 4, 7, "$rose", "$roseShade", -40) + whorl(11, 2, 5, "$shell", "$roseShade", "$shellHi", -1)
                + fan(1, 6, 8, "$shellHi", "$shellShade", 4) + fan(18, 5, 5, "$shell", "$shellShade", 48))
    else:
        out += (whorl(4, -7, 9, "$rose", "$roseShade", "$shellHi", -1) + fan(12, 0, 9, "$shell", "$shellShade", 30)
                + fan(-10, -1, 12, "$shell", "$shellShade", -12) + fan(1, 3, 9, "$rose", "$roseShade", -2)
                + whorl(-14, 4, 4.5, "$shellHi", "$roseShade", "$shellHi", 1)
                + whorl(12, 5, 4, "$shell", "$roseShade", "$shellHi", 1) + fan(-4, 7, 5.5, "$shellHi", "$shellShade", 20))
    out += [dot(x, y, r, "$glint") for x, y, r in ((-7, -8, 0.9), (7, -11, 0.8), (3, 1, 0.6))]
    out += [oval(x, 7.5, 2.4, 1.2, "$shell", INK, 0.6) for x in (-19, 21)]
    return out


def clam_palettes():
    keys = ("shell", "shellShade", "shellHi", "lip", "flesh", "fleshShade", "pearl", "shine", "halo")
    rows = (("#6F6488", "#463C5E", "#9A90B4", "#CFC3E2", "#C98BA0", "#8A4F6C", "#EAF4FF", "#FFFFFF", "#CFE8FF18"),
            ("#5F7480", "#394A58", "#8CA4AE", "#C6DAE0", "#B98CB0", "#7A527A", "#FFF0F4", "#FFFFFF", "#FFD4E418"),
            ("#7C6C5E", "#4E4038", "#A8978A", "#E2D4C4", "#C48A78", "#8A564C", "#FFF6D8", "#FFFFFF", "#FFEBAA18"))
    return [dict(zip(keys, row)) for row in rows]


def ribbed(cy, rx, up, down, hinge_y, ink=INK):
    """A scalloped half shell: lobes round the rim, ribs running to the hinge."""
    out = []
    for i in range(7):
        a = math.pi + (i + 0.5) * math.pi / 7
        out.append(oval(math.cos(a) * rx * 0.9, cy + math.sin(a) * up * 0.88, rx * 0.22, up * 0.24, "$shell", ink, 1.2))
    out.append(dome(0, cy, rx * 0.94, up * 0.92, down, "$shell"))
    for i in range(1, 7):
        a = math.pi + i * math.pi / 7
        out.append(line(0, hinge_y, math.cos(a) * rx * 0.86, cy + math.sin(a) * up * 0.86, 1.1, "$shellShade"))
    for i in (1, 2, 3):
        a = math.pi + (i + 0.5) * math.pi / 7
        out.append(line(math.cos(a) * rx * 0.4, cy + math.sin(a) * up * 0.4, math.cos(a) * rx * 0.82,
                        cy + math.sin(a) * up * 0.82, 1.6, "$shellHi"))
    return out


def clam(form):
    up = 25 if form == 0 else 22
    return [
        shadow(1, 6, 22, 7, "50"), oval(0, -6, 26, 22, "$halo"),
        *ribbed(-6, 20, up, 6, -2),
        # The mouth and what lies in it.
        oval(0, -4.5, 16.5, 7.5, "$lip", INK, 1.0), oval(0, -4, 14.5, 6.2, "$fleshShade"),
        oval(0, -2.8, 11, 4, "$flesh"),
        oval(0, -8.5, 12, 11, "$halo"), oval(0, -6.5, 6, 5.8, "$pearl", INK, 1.0),
        oval(-2, -8.6, 2.4, 2, "$shine"), dot(2.4, -4.4, 0.9, "$shine"),
        # The lower half, its rim toward the walker.
        dome(0, 0, 19.5, 2.5, 8, "$shellShade", INK, 1.3), dome(0, 0, 17.5, 1.6, 6, "$shell"),
        *(oval(x, y, 3.2, 1.7, "$lip", INK, 0.8) for x, y in
          ((-15, -0.6), (-9.5, 0.9), (-3.2, 1.6), (3.2, 1.6), (9.5, 0.9), (15, -0.6))),
        *(line(x, 2.5, x * 0.7, 5.6, 1.0, "$shellShade") for x in (-13, -6.5, 0, 6.5, 13)),
        dot(-11, -23, 0.8, "$shine"), dot(13, -17, 0.7, "$shine"),
    ]


def empty_shell():
    return [oval(1, 4, 20, 6.5, "#00000018"),
            oval(0, 1.9, 18, 4.4, "$shellShade", INK, 0.9), oval(0, 1.4, 15.5, 3.4, "$lip"),
            oval(0, 1.6, 12, 2.4, "$fleshShade"),
            *(line(x * 0.4, 1.2, x, 3.6 if abs(x) < 9 else 1.6, 0.7, "$shellShade") for x in (-13, -7, 0, 7, 13)),
            oval(-19, 5, 2.6, 1.2, "$shell", INK, 0.6)]


def write(folder):
    stones = stone_palettes()
    prop(folder, 52, "drowned_pillar", "Drowned Pillar", drowned_pillar(0), stones, 26,
         glow(-46, 96, "$bud", 0.46), forms=(drowned_pillar(1),))
    prop(folder, 53, "light_reeds", "Light Reeds", reeds(0), reed_palettes(), 14, glow(-32, 104, "$light", 0.7),
         forms=(reeds(1),))
    prop(folder, 54, "wave_worn_rock", "Wave Worn Rock", wave_rock(0), stones, 22, glow(-18, 48, "$bud", 0.3),
         forms=(wave_rock(1),))
    prop(folder, 55, "shell_heap", "Shell Heap", shells(0), shell_palettes(), 20, forms=(shells(1),))
    prop(folder, 56, "pearl_clam", "Pearl Clam", clam(0), clam_palettes(), 20, glow(-7, 74, "$pearl", 0.6),
         forms=(clam(1),), remnant=empty_shell())
