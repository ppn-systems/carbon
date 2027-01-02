"""Sunless Shore, props 52 to 56."""

import math

from .shapes import LUMPY, blob, capsule, dome, dot, glow, gnarl, limb, taper, line, mirrored, oval, path, poly, prop, shadow

INK = "#0B0E14"


def root_palettes():
    keys = ("wood", "woodHi", "wet", "bud", "shine", "halo")
    rows = (("#2B2E36", "#4A505C", "#93ABC0", "#8FE6D6", "#E4FFF9", "#7FE6D418"),
            ("#322D2E", "#554B4A", "#A9A6B4", "#F2E3A0", "#FFFBE6", "#F0DC8A18"),
            ("#26312F", "#43534E", "#8FB4AC", "#A8D8FF", "#EAF6FF", "#9CCEFF18"))
    return [dict(zip(keys, row)) for row in rows]


def wood(points, widths):
    """A drowned limb: dark and crooked, a lit flank and a wet gleam down its left side."""
    out = gnarl(points, widths, "$wood", INK, 1.2)
    for (x, y), (x2, y2), w, w2 in zip(points, points[1:], widths, widths[1:]):
        if w2 >= 2.4:
            out.append(taper(x - w * 0.22, y, x2 - w2 * 0.22, y2, w * 0.34, w2 * 0.34, "$woodHi"))
        if w2 >= 4:
            out.append(line(x - w * 0.34, y - 0.5, x + (x2 - x) * 0.6 - w * 0.3, y + (y2 - y) * 0.6, 0.9, "$wet"))
            out.append(line(x + w * 0.12, y + (y2 - y) * 0.2, x2 + w2 * 0.16, y + (y2 - y) * 0.75, 1.0, INK))
    return out


def bud(x, y, r):
    return [oval(x, y, r * 2.8, r * 2.6, "$halo"), oval(x, y, r, r * 1.25, "$bud", INK, 0.8),
            dot(x - r * 0.3, y - r * 0.4, max(0.6, r * 0.38), "$shine")]


def water(w, h):
    return [oval(0, 3, w, h, "#0A111C66"), oval(0, 3, w * 0.74, h * 0.7, "#0A111C70")]


def ripples(spots):
    return [line(x, y, x + length, y + 0.4, 0.9, "#A9C4D870") for x, y, length in spots]


def drowned_root(form):
    out = [shadow(3, 6, 29, 8.5, "45"), *water(33, 12)]
    if form == 0:
        # One great bent trunk that arches over and comes down again, its crown clawing up.
        out += wood([(18, 8), (20, -8), (16, -22), (17, -34), (8, -44), (-2, -47)], [10, 7.5, 6.5, 6, 5, 4.5])
        out += wood([(-17, 7), (-19, -8), (-14, -20), (-17, -33), (-9, -45), (1, -49)], [15, 11, 9.5, 9, 7.5, 6])
        out += wood([(-9, -45), (-13, -57), (-9, -66), (-16, -75), (-14, -86)], [6.5, 4.6, 3.6, 2.4, 0.8])
        out += wood([(-13, -57), (-24, -62), (-25, -72)], [3.6, 2.2, 0.7])
        out += wood([(1, -48), (8, -58), (5, -67), (11, -79)], [5, 3.4, 2.4, 0.7])
        out += wood([(5, -67), (-1, -76)], [2.2, 0.6])
        out += wood([(16, -31), (26, -39), (24, -48), (30, -57)], [4, 2.8, 2, 0.7])
        out += wood([(-17, -33), (-28, -37), (-31, -47)], [4, 2.4, 0.8])
        out += wood([(-16, 3), (-25, 5), (-34, 11)], [7, 4, 1])
        out += wood([(-16, 4), (-11, 10), (-2, 13)], [6, 3, 0.8])
        out += wood([(19, 3), (27, 5), (33, 10)], [5.5, 3, 0.8])
        buds = [(-14, -87, 2.2), (11, -80, 2.0), (-31, -48, 1.7), (30, -58, 1.7)]
        drips = [(-4, -45, 11), (10, -40, 7), (-26, -36, 6)]
        weed = [(-12, -44), (22, -36)]
    else:
        # A trunk wrung about itself, forked high up.
        out += wood([(-3, 8), (3, -8), (-6, -22), (2, -36), (-3, -50)], [18, 12.5, 10.5, 9, 7.5])
        out += wood([(-3, -50), (-13, -59), (-11, -70), (-20, -78), (-19, -88)], [6, 4.2, 3.2, 2, 0.7])
        out += wood([(-3, -50), (8, -58), (7, -68), (16, -74), (15, -86)], [6, 4.2, 3, 2, 0.7])
        out += wood([(-6, -22), (-18, -30), (-26, -29), (-29, -40)], [5, 3.4, 2.4, 0.8])
        out += wood([(3, -34), (15, -38), (19, -50), (27, -54)], [4.6, 3, 2, 0.7])
        out += wood([(-3, 2), (-16, 5), (-27, 11)], [8, 4.5, 1])
        out += wood([(1, 3), (14, 4), (25, 11)], [7, 4, 1])
        out += wood([(0, 5), (3, 11), (-5, 15)], [6, 3, 0.8])
        buds = [(-19, -89, 2.2), (15, -87, 2.2), (-29, -41, 1.8), (27, -55, 1.7)]
        drips = [(-9, -57, 9), (-22, -28, 8), (13, -37, 7)]
        weed = [(-15, -28), (10, -36)]
    for x, y in weed:
        out += path([(x, y), (x + 2, y + 6), (x - 0.5, y + 11), (x + 1, y + 17)], 1.5, "#3E6A58")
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


def drift_palettes():
    keys = ("wood", "woodShade", "woodHi", "weed")
    rows = (("#A9A494", "#6E6A63", "#D6D1BF", "#3E6A58"), ("#B4A290", "#786658", "#DECFBC", "#54663A"),
            ("#9AA3A8", "#636B74", "#CBD3D6", "#33606A"))
    return [dict(zip(keys, row)) for row in rows]


def pale(points, widths):
    """Wood the water has bleached and worn: crooked, grained along its length."""
    out = gnarl(points, widths, "$woodShade", INK, 1.1)
    for (x, y), (x2, y2), w, w2 in zip(points, points[1:], widths, widths[1:]):
        out.append(taper(x, y - w * 0.17, x2, y2 - w2 * 0.17, w * 0.62, w2 * 0.62, "$wood"))
        if w >= 5:
            out.append(line(x, y - w * 0.3, x2, y2 - w2 * 0.3, 0.9, "$woodHi"))
            out.append(line(x + (x2 - x) * 0.2, y + (y2 - y) * 0.2 + w * 0.08,
                            x + (x2 - x) * 0.8, y + (y2 - y) * 0.8 + w2 * 0.1, 0.8, "$woodShade"))
    return out


def end_grain(x, y, rx, ry, turn):
    return [oval(x, y, rx, ry, "$woodHi", INK, 1.1, turn), oval(x, y, rx * 0.62, ry * 0.64, "$woodShade", turn=turn),
            oval(x, y, rx * 0.36, ry * 0.38, "$woodHi", turn=turn), dot(x, y, 0.9, "$woodShade")]


def log(x, y, x2, y2, w, w2):
    """A bleached trunk lying on the silt: round, split along its grain."""
    out = [taper(x, y, x2, y2, w + 2.4, w2 + 2.4, INK), taper(x, y, x2, y2, w, w2, "$woodShade"),
           taper(x, y - w * 0.14, x2, y2 - w2 * 0.14, w * 0.68, w2 * 0.68, "$wood"),
           taper(x, y - w * 0.3, x2, y2 - w2 * 0.3, w * 0.2, w2 * 0.2, "$woodHi")]
    for a, b, drop in ((0.08, 0.46, 0.02), (0.54, 0.9, -0.1), (0.3, 0.72, 0.22)):
        out.append(line(x + (x2 - x) * a, y + (y2 - y) * a + w * drop, x + (x2 - x) * b,
                        y + (y2 - y) * b + w * (drop + 0.05), 0.9, "$woodShade"))
    return out


def driftwood(form):
    out = [shadow(1, 7, 28, 7.5, "48")]
    if form == 0:
        out += pale([(-6, -4), (-7, -12), (-12, -16)], [5, 3.4, 2.2])
        out += log(-21, -1, 19, 3, 14, 12)
        out += pale([(10, -1), (15, -7)], [4.4, 3])
        out += end_grain(20, 3.1, 3.8, 6.2, 5) + [oval(-7, 0, 3, 2.2, "$woodShade"), oval(-7, 0, 1.4, 1, INK)]
        # The broken root end: short splinters.
        for tri in ([(-20, -8), (-29, -9), (-21, -3)], [(-21, -3), (-31, 0), (-21, 2)], [(-21, 2), (-27, 7), (-19, 5.5)]):
            out.append(poly(tri, "$wood", INK, 1.1))
        weeds = ((-13, -3, 10), (8, 0, 8))
    else:
        # Two lengths, one come to rest over the other.
        out += log(-24, 4, 6, -1, 11, 10) + end_grain(-24.4, 4.1, 3.2, 5.2, -9)
        out += pale([(-14, 0), (-17, -7), (-23, -9)], [4.6, 3, 2])
        out += log(-7, -6, 24, 4, 12, 9.5) + end_grain(-7.4, -6.1, 3.4, 5.6, 18)
        for tri in ([(23, 0), (31, 2), (24, 4)], [(24, 4), (29, 9), (22, 8)]):
            out.append(poly(tri, "$wood", INK, 1.1))
        out += pale([(9, -4), (12, -12)], [4.4, 3])
        weeds = ((-17, 1, 8), (10, -3, 10))
    for wx, wy, length in weeds:
        out += path([(wx, wy), (wx + 2, wy + length * 0.6), (wx, wy + length)], 1.5, "$weed")
        out += path([(wx + 2, wy), (wx + 4.5, wy + length * 0.5)], 1.1, "$weed")
    out += [dot(17, 11, 1.4, "$woodHi"), dot(-9, 11, 1.1, "$woodHi"), dot(-27, 10, 0.9, "$woodHi")]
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
            oval(0, 1.6, 18, 5.6, "$shellShade", INK, 0.9), oval(0, 0.9, 15.5, 4.4, "$lip"),
            oval(0, 1.2, 12, 3.2, "$fleshShade"),
            *(line(x * 0.4, 1.2, x, 3.6 if abs(x) < 9 else 1.6, 0.7, "$shellShade") for x in (-13, -7, 0, 7, 13)),
            oval(-19, 5, 2.6, 1.2, "$shell", INK, 0.6)]


def write(folder):
    prop(folder, 52, "drowned_root", "Drowned Root", drowned_root(0), root_palettes(), 26,
         glow(-62, 96, "$bud", 0.46), forms=(drowned_root(1),))
    prop(folder, 53, "light_reeds", "Light Reeds", reeds(0), reed_palettes(), 14, glow(-32, 104, "$light", 0.7),
         forms=(reeds(1),))
    prop(folder, 54, "pale_driftwood", "Pale Driftwood", driftwood(0), drift_palettes(), 22, forms=(driftwood(1),))
    prop(folder, 55, "shell_heap", "Shell Heap", shells(0), shell_palettes(), 20, forms=(shells(1),))
    prop(folder, 56, "pearl_clam", "Pearl Clam", clam(0), clam_palettes(), 20, glow(-7, 74, "$pearl", 0.6),
         forms=(clam(1),), remnant=empty_shell())
