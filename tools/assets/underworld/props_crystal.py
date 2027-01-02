"""Crystal Forest, props 57 to 61."""

import math

from .shapes import LUMPY, blob, capsule, dome, dot, glow, limb, line, mirrored, oval, path, poly, prop, shadow

INK = "#170A2E"


def palettes():
    keys = ("body", "face", "dark", "shine", "stone", "stoneShade", "stoneHi", "halo")
    rows = (("#8B5CE6", "#C3A8FA", "#5A34A8", "#F6F0FF", "#453A5E", "#2C2440", "#65577F", "#A884FF18"),
            ("#C054B8", "#EBA3E0", "#82307E", "#FFF0FC", "#4A374F", "#2F2236", "#6C5270", "#F08AE218"),
            ("#5A74E0", "#A6BBFA", "#34449E", "#F0F5FF", "#39395C", "#242440", "#56577E", "#8AA6FF18"))
    return [dict(zip(keys, row)) for row in rows]


def prism(bx, by, tx, ty, width, point=1.6, edge=1.2):
    """A six-sided shaft from its foot to its tip: a lit face, a middle face and a dark one."""
    dx, dy = tx - bx, ty - by
    length = math.hypot(dx, dy)
    ux, uy = dx / length, dy / length
    # The normal that points to the right of the screen for an upright shaft.
    nx, ny = -uy, ux

    def at(along, across):
        return bx + ux * along + nx * across * width, by + uy * along + ny * across * width

    neck = length - width * point
    return [
        poly([at(0, -0.5), at(neck, -0.5), at(length, 0), at(neck, 0.5), at(0, 0.5)], "$body", INK, edge),
        poly([at(0.6, -0.42), at(neck - 0.2, -0.42), at(length - 1.4, -0.02), at(neck + width * 0.25, -0.08),
              at(0.6, -0.08)], "$face"),
        poly([at(0.6, 0.18), at(neck + width * 0.1, 0.18), at(length - 1.6, 0.02), at(neck - 0.3, 0.43),
              at(0.6, 0.43)], "$dark"),
        line(*at(length * 0.22, -0.26), *at(neck - width * 0.25, -0.26), max(0.7, width * 0.07), "$shine"),
        line(*at(neck + width * 0.25, -0.08), *at(length - 1.6, -0.01), 0.7, "$shine"),
    ]


def glint(x, y, r):
    return [line(x - r, y, x + r, y, 0.7, "$shine"), line(x, y - r * 1.5, x, y + r * 1.5, 0.7, "$shine"),
            dot(x, y, r * 0.32, "$shine")]


def rocks(w, h=7):
    return [blob(0, 2, w, h, LUMPY, "$stoneShade", INK, 1.2), blob(-w * 0.18, 0.4, w * 0.72, h * 0.66, LUMPY, "$stone"),
            oval(-w * 0.38, -h * 0.28, w * 0.3, h * 0.22, "$stoneHi")]


def spire(form):
    out = [shadow(3, 5, 27, 8.5, "50"), oval(0, -2, 30, 16, "$halo"), *rocks(23, 8)]
    if form == 0:
        out += (prism(9, 0, 22, -40, 10) + prism(-10, 0, -21, -30, 9)
                + prism(0, 2, -4, -90, 17, 1.5, 1.5)
                + prism(5, 3, 12, -52, 10) + prism(-8, 4, -14, -17, 7) + prism(13, 4, 22, -11, 6))
        glints = [(-8, -74, 4), (17, -34, 3), (-19, -27, 2.4)]
    elif form == 1:
        out += (prism(-9, 0, -20, -54, 11) + prism(3, 1, 7, -84, 16, 1.5, 1.5) + prism(10, 2, 23, -34, 9)
                + prism(-4, 4, -6, -30, 9) + prism(-13, 4, -24, -10, 6) + prism(11, 5, 17, -15, 6))
        glints = [(4, -68, 4), (-18, -42, 3), (20, -29, 2.4)]
    else:
        out += (prism(-6, 0, -13, -72, 13, 1.5, 1.5) + prism(7, 1, 12, -84, 13, 1.5, 1.5) + prism(13, 3, 24, -30, 8)
                + prism(-11, 3, -23, -24, 8) + prism(0, 5, 1, -34, 9) + prism(-3, 6, -9, -12, 5))
        glints = [(9, -70, 4), (-11, -58, 3), (2, -28, 2.4)]
    for x, y, r in glints:
        out += glint(x, y, r)
    out += [*prism(-20, 7, -25, 0, 4, 1.4, 0.9), *prism(19, 8, 24, 2, 3.5, 1.4, 0.9)]
    return out


def petal(angle, length, spread, colour):
    """One flat leaf of the fan: a kite from the root, broad near its end."""
    def at(turn, share):
        a = math.radians(turn)
        return math.sin(a) * length * share, -2 - math.cos(a) * length * share

    return [poly([(0, -2), at(angle - spread, 0.74), at(angle, 1.0), at(angle + spread, 0.74)], colour, INK, 1.0),
            poly([(0, -2), at(angle - spread * 0.72, 0.74), at(angle, 0.93)], "$face"),
            line(*at(angle, 0.2), *at(angle, 0.86), 0.8, "$shine")]


def crystal_fan(form):
    """A sea fan of violet glass: flat leaves side by side in a half wheel, webbed near the root."""
    out = [shadow(1, 5, 23, 6.5), oval(0, -16, 29, 24, "$halo")]
    angles = (-84, -56, -28, 0, 28, 56, 84) if form == 0 else (-75, -45, -15, 15, 45, 75)
    lengths = (24, 31, 36, 39, 36, 31, 24) if form == 0 else (27, 35, 40, 40, 35, 27)
    web = [(0, 0)] + [(math.sin(math.radians(a)) * n_ * 0.68, -2 - math.cos(math.radians(a)) * n_ * 0.68)
                      for a, n_ in zip(angles, lengths)]
    out.append(poly(web, "$dark", INK, 1.2))
    # The outer leaves first, so the middle one lies on top.
    for angle, length in sorted(zip(angles, lengths), key=lambda pair: -abs(pair[0])):
        out += petal(angle, length, 10 if form == 0 else 11, "$body")
    for angle in angles:
        a = math.radians(angle)
        out.append(dot(math.sin(a) * 19, -2 - math.cos(a) * 19, 1.4, "$shine"))
    out += [*rocks(14, 6), *prism(-7, 4, -15, -6, 4.4, 1.6, 0.9), *prism(7, 5, 13, -8, 4.8, 1.6, 0.9),
            *glint(-20, -30, 2.6), *glint(23, -24, 2.2)]
    return out


def geode(form):
    """A round stone broken open at the top: upright teeth of crystal stand in the bowl, its lid lying beside it."""
    side = 1 if form == 0 else -1

    def flip(points):
        return [(x * side, y) for x, y in points][::side]

    out = [shadow(2, 5, 27, 8.5, "50"), oval(0, -15, 25, 23, "$halo")]
    # The far wall of the shell, broken to a jagged crest that curves in as a ball does.
    for tri in ([(-20, -14), (-18, -25), (-11, -23)], [(-15, -20), (-9, -31), (-2, -22)], [(-4, -22), (5, -28), (9, -21)],
                [(6, -22), (15, -29), (17, -17)], [(13, -19), (20, -21), (20, -12)]):
        out.append(poly(flip(tri), "$stoneShade", INK, 1.3))
    out += [oval(0, -15, 20, 10, "$stoneShade", INK, 1.4), oval(0, -14.5, 16.5, 7.8, "#0E0620")]
    for x, y, tx, ty, w in ((-8, -15, -13, -29, 6.5), (8, -16, 11, -27, 6), (-1, -15, 0, -35, 8.5), (4, -12, 8, -24, 6.5),
                            (-11, -11, -16, -21, 4.8), (12, -11, 16, -19, 4.6), (-5, -10, -7, -23, 5.6)):
        out += prism(x * side, y, tx * side, ty, w, 1.5, 1.0)
    # The near half of the ball: rough stone outside, a pale rind along the break.
    rim = [(-20, -15), (-14, -10), (-9, -11), (-2, -6.5), (5, -9), (10, -7), (15, -12), (20, -14)]
    out += [poly(flip([(-20, -15), (-9, -11), (5, -9), (20, -14), (19, -5), (13, 3), (4, 7), (-7, 7), (-15, 2),
                       (-20, -6)]), "$stone", INK, 1.5),
            poly(flip([(20, -14), (19, -5), (13, 3), (4, 7), (7, -2), (13, -7)]), "$stoneShade"),
            poly(flip([(-18, -10), (-13, -7), (-11, -2), (-14, 0), (-18, -5)]), "$stoneHi"),
            *path(flip(rim)[::side], 3.8, INK), *path(flip(rim)[::side], 2.2, "$stoneHi"),
            *path(flip([(-9, -1), (-4, 2), (2, 0), (5, 3)])[::side], 0.9, "$stoneShade"),
            *path(flip([(9, -2), (13, 0)])[::side], 0.9, "$stoneShade")]
    out += prism(-3 * side, -7, -5 * side, -15, 4.2, 1.5, 0.9) + prism(8 * side, -7, 12 * side, -14, 3.6, 1.5, 0.9)
    out += [*glint(-2 * side, -28, 3), dot(9 * side, -18, 0.9, "$shine"), dot(-10, -17, 0.8, "$shine")]
    lx = side * 25
    out += [dome(lx, 4, 8.5, 5, 5.5, "$stoneShade", INK, 1.2), oval(lx, 2.8, 7, 3.6, "$stoneHi"),
            oval(lx, 2.8, 5.4, 2.6, "$dark"),
            *(poly([(lx + d - 1.4, 3.6), (lx + d, 0.2), (lx + d + 1.4, 3.6)], "$face", INK, 0.6) for d in (-3, 0, 3)),
            *prism(-side * 19, 7, -side * 26, -2, 4.5, 1.6, 0.9), *prism(-side * 14, 9, -side * 15, 2, 3.5, 1.6, 0.9)]
    return out


def shards(form):
    """Thin needles standing apart, two of them forked; slivers hang in the air over them, still ringing."""
    out = [shadow(0, 5, 24, 7), oval(0, -18, 26, 26, "$halo")]
    for x in (-18, -6, 8, 18):
        out += [oval(x, 4, 6, 2.8, "$stoneShade", INK, 0.9), oval(x - 1, 3.2, 3.6, 1.4, "$stone")]
    forks = ((-18, 20), (8, 30)) if form == 0 else ((-6, 31), (18, 22))
    needles = ((-6, 26), (18, 17)) if form == 0 else ((-18, 27), (8, 18))
    for x, height in forks:
        out += [*prism(x, 3, x, -6, 4.6, 0.8, 1.0),
                *prism(x - 1, -4, x - 4.5, -height, 3.6, 3.0, 1.0), *prism(x + 1, -4, x + 4.5, -height, 3.6, 3.0, 1.0)]
    for x, height in needles:
        out += prism(x, 4, x + (1.5 if x > 0 else -1.5), -height, 4.6, 3.2, 1.0)
    chips = ((-12, -36, 1), (1, -42, -1), (19, -34, 1), (-24, -30, -1))
    for x, y, lean in chips:
        out.append(poly([(x, y - 4.5), (x + 1.8, y), (x + lean, y + 4.5), (x - 1.8, y)], "$face", INK, 0.9))
        out.append(dot(x - 0.4, y - 1.2, 0.7, "$shine"))
    for x, y, r in ((9, -36, 1), (-14, -26, 1)):
        out += [line(x - 5, y - 2, x - 6.5, y - 6, 0.8, "#D8C8FF80"), line(x + 5, y - 2, x + 6.5, y - 6, 0.8, "#D8C8FF80")]
    return out


def vein_palettes():
    keys = ("body", "face", "dark", "shine", "stone", "stoneShade", "stoneHi", "halo")
    rows = (("#5FC8E8", "#C4F2FF", "#2A7CA8", "#FFFFFF", "#453A5E", "#2C2440", "#65577F", "#8AE6FF18"),
            ("#E8C45F", "#FFF0BE", "#A87E2A", "#FFFFFF", "#4A374F", "#2F2236", "#6C5270", "#FFE08A18"),
            ("#6FE8A8", "#CFFFE4", "#2A9E6A", "#FFFFFF", "#39395C", "#242440", "#56577E", "#8AFFC418"))
    return [dict(zip(keys, row)) for row in rows]


def vein(form):
    """Two jaws of violet stone holding one eight-sided crystal that hums between them, its colour in their seams."""
    top = -31 if form == 0 else -28
    mid = -15
    out = [shadow(2, 5, 23, 7.5, "50"), oval(0, mid, 24, 22, "$halo"),
           blob(0, 2, 20, 6.5, LUMPY, "$stoneShade", INK, 1.2),
           # Left jaw and right jaw, each bending in over the crystal.
           poly([(-20, 4), (-20, -10), (-15, -22), (-8, -27), (-9, -20), (-11, -12), (-7, 3)], "$stone", INK, 1.4),
           poly([(20, 4), (20, -8), (16, -19), (9, -24), (10, -17), (11, -9), (7, 4)], "$stoneShade", INK, 1.4),
           poly([(-18, -10), (-14, -21), (-9, -25), (-11, -19), (-15, -11)], "$stoneHi"),
           poly([(12, -19), (15.5, -17), (18, -9), (15, -11)], "$stoneHi"),
           *path([(-16, 2), (-13, -5), (-16, -11), (-13, -17)], 1.6, "$body"),
           *path([(16, 2), (13, -4), (16, -10)], 1.6, "$body"), *path([(-13, -5), (-10, -7)], 1.1, "$face"),
           oval(0, mid, 13, 15, "$halo"),
           poly([(0, top), (9, mid), (0, 2), (-9, mid)], "$body", INK, 1.4),
           poly([(0, top + 1.6), (-7.6, mid), (0, mid + 2)], "$face"),
           poly([(0, mid + 2), (7.6, mid), (0, 0.4)], "$dark"),
           line(0, top + 2, 0, 0, 0.8, "$shine"), line(-8, mid, 0, mid + 2, 0.8, "$shine"),
           line(0, mid + 2, 8, mid, 0.8, "$shine"),
           *glint(-3, mid - 6, 3), *glint(8, top + 1, 2), dot(-12, top - 1, 0.8, "$shine"),
           *prism(-14, 7, -19, 1, 3.6, 1.5, 0.9), *prism(13, 8, 17, 2, 3.2, 1.5, 0.9)]
    return out


def spent_vein():
    return [oval(1, 4, 20, 6, "#00000018"),
            blob(-10, 2, 9, 3.4, LUMPY, "$stone", INK, 0.8), blob(11, 2.5, 8, 3.2, LUMPY, "$stoneShade", INK, 0.8),
            oval(0, 3, 6, 2.4, "#0E0620"), *path([(-14, 2), (-10, 1), (-7, 3)], 0.8, "$dark"),
            poly([(-2, 3.6), (0, 2), (2.4, 3.4), (0.4, 4.6)], "$body", INK, 0.6),
            oval(6, 6, 1.6, 0.8, "$face"), oval(-5, 6.4, 1.2, 0.6, "$face")]


def write(folder):
    colours = palettes()
    prop(folder, 57, "crystal_spire", "Crystal Spire", spire(0), colours, 26, glow(-44, 140, "$face", 0.66),
         forms=(spire(1), spire(2)))
    prop(folder, 58, "crystal_fan", "Crystal Fan", crystal_fan(0), colours, 20, glow(-18, 84, "$face", 0.55),
         forms=(crystal_fan(1),))
    prop(folder, 59, "geode_boulder", "Geode Boulder", geode(0), colours, 22, glow(-12, 66, "$face", 0.5),
         forms=(geode(1),))
    prop(folder, 60, "singing_shards", "Singing Shards", shards(0), colours, 20, glow(-22, 72, "$face", 0.5),
         forms=(shards(1),))
    prop(folder, 61, "resonant_vein", "Resonant Vein", vein(0), vein_palettes(), 20, glow(-15, 88, "$body", 0.7),
         forms=(vein(1),), remnant=spent_vein())
