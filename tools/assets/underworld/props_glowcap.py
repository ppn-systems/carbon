"""Glowcap Forest, props 47 to 51."""

import math

from .shapes import LUMPY, blob, capsule, dome, gnarl, dot, glow, limb, line, mirrored, oval, path, poly, prop, shadow

INK = "#081A1F"


def palettes(*rows):
    keys = ("cap", "capHi", "capShade", "gill", "shine", "stem", "stemShade", "halo")
    stones = (("#3F5560", "#28373F", "#647F87"), ("#434F68", "#2A3244", "#6A7796"), ("#415A50", "#293A34", "#66857A"))
    return [dict(zip(keys + ("stone", "stoneShade", "stoneHi"), row + stone)) for row, stone in zip(rows, stones)]


TEAL = ("#1D8A8C", "#35B3AC", "#12595F", "#6FF0DC", "#DBFFF7", "#BBD3C6", "#7B9C93", "#4FF0D618")
BLUE = ("#2B6CA6", "#4A93C9", "#1B436C", "#7FD4FF", "#E2F6FF", "#BFCBDA", "#7E8FA6", "#6AC8FF18")
SEA = ("#23876A", "#3DB088", "#14574A", "#8CF7B8", "#E6FFEE", "#C6D2B8", "#8A9A7E", "#6CF5A618")


def cap(cx, cy, rx, up, down, tilt=0.0, spots=True, edge=1.4):
    """One umbrella: glowing gills under the brim, the dome over them, light from the upper left."""
    c, s = math.cos(tilt), math.sin(tilt)

    def at(x, y):
        return cx + x * c - y * s, cy + x * s + y * c

    out = [oval(*at(0, down * 0.4), rx * 1.08, down * 1.9, "$halo", turn=math.degrees(tilt)),
           oval(*at(0, down * 0.35), rx * 0.9, down * 1.05, "$capShade", INK, edge, turn=math.degrees(tilt)),
           oval(*at(0, down * 0.45), rx * 0.8, down * 0.75, "$gill", turn=math.degrees(tilt))]
    for k in (-0.62, -0.36, -0.12, 0.12, 0.36, 0.62):
        out.append(line(*at(rx * k * 0.35, down * 0.15), *at(rx * k * 1.08, down * (1.12 - abs(k) * 0.55)),
                        max(0.6, rx * 0.028), "$capShade"))
    out += [dome(cx, cy, rx, up, down * 0.45, "$cap", INK, edge, tilt),
            dome(*at(rx * 0.12, -up * 0.02), rx * 0.86, up * 0.34, down * 0.34, "$capShade", tilt=tilt),
            dome(*at(-rx * 0.06, -up * 0.14), rx * 0.86, up * 0.78, down * 0.14, "$cap", tilt=tilt),
            oval(*at(-rx * 0.28, -up * 0.56), rx * 0.4, up * 0.25, "$capHi", turn=math.degrees(tilt) - 16)]
    if spots:
        for x, y, r in ((-0.36, -0.62, 0.11), (0.08, -0.8, 0.075), (0.4, -0.48, 0.1), (-0.66, -0.24, 0.065),
                        (0.0, -0.36, 0.055), (0.68, -0.18, 0.055)):
            out.append(oval(*at(rx * x, up * y), rx * r, rx * r * 0.62, "$shine", turn=math.degrees(tilt)))
    return out


def stem(points, widths):
    out = limb(points, widths, "$stemShade", INK, 1.3)
    # The lit side: the same path, thinner and moved to the left.
    out += limb([(x - w * 0.18, y) for (x, y), w in zip(points, widths + widths[-1:])],
                [w * 0.52 for w in widths], "$stem")
    return out


def young(x, y, size, tilt=0.0):
    return stem([(x, y), (x + tilt * 6, y - size * 1.5)], [size * 0.55]) + cap(
        x + tilt * 7, y - size * 1.6, size, size * 0.85, size * 0.28, tilt, spots=False, edge=1.0)


def giant(kind):
    foot = [shadow(2, 4, 24, 7.5, "50"),
            oval(0, 3, 19, 6.5, "$halo"),
            *limb([(-3, -1), (-15, 5)], [6], "$stemShade", INK), *limb([(3, -1), (14, 5.5)], [5.5], "$stemShade", INK),
            *limb([(0, 0), (3, 7)], [5], "$stemShade", INK)]
    if kind == 0:
        body = stem([(0, 1), (2.5, -20), (0, -40), (-2, -62)], [15, 11.5, 10])
        skirt = [dome(0, -39, 11, 5, 4.5, "$stemShade", INK, 1.0), dome(-1, -40, 9.5, 4, 2, "$stem")]
        head = cap(-2, -62, 33, 26, 9, tilt=-0.06)
        motes = [(-24, -46, 1.3), (17, -36, 1.0), (24, -52, 1.2), (-14, -26, 0.9)]
        side = young(-16, 5, 8, -0.5) + young(15, 6, 5.5, 0.6)
    elif kind == 1:
        body = stem([(2, 1), (-7, -22), (-6, -44), (4, -58)], [15, 11, 9.5])
        skirt = [dome(-6.5, -34, 10, 4.5, 4, "$stemShade", INK, 1.0), dome(-7.2, -35, 8.5, 3.5, 1.8, "$stem")]
        head = cap(7, -59, 30, 25, 8.5, tilt=0.24)
        motes = [(-20, -54, 1.2), (28, -34, 1.1), (12, -26, 0.9), (-16, -18, 1.0)]
        side = young(-15, 6, 7, -0.6) + young(15, 5, 7.5, 0.4)
    else:
        body = (stem([(0, 1), (3, -24), (1, -48), (2, -68)], [14, 10.5, 8.5])
                + stem([(2, -20), (-14, -30), (-19, -41)], [6, 5]))
        skirt = []
        head = cap(2, -68, 24, 20, 7, tilt=0.05) + cap(-20, -42, 16, 12.5, 5, tilt=-0.2)
        motes = [(22, -54, 1.2), (-26, -62, 1.0), (16, -36, 0.9), (-10, -18, 1.0)]
        side = young(15, 6, 7.5, 0.5)
    return foot + body + skirt + head + side + [dot(x, y, r, "$shine") for x, y, r in motes]


def rock(points, facets=(), shades=()):
    out = [poly(points, "$stone", INK, 1.5)]
    out += [poly(face, "$stoneShade") for face in shades]
    return out + [poly(face, "$stoneHi") for face in facets]


def moss(cx, cy, rx, up, drips):
    """Moss that crept over a stone in cushions of several sizes, with ragged tongues hanging from their edge."""
    out = []
    for dx, length in drips:
        x = cx + dx
        out += [poly([(x - 2.8, cy), (x + 2.8, cy), (x + 1.0, cy + length), (x - 0.4, cy + length + 1.5)],
                     "$capShade", INK, 0.9), dot(x + 0.2, cy + length * 0.55, 1.1, "$cap")]
    cushions = ((-0.62, 0.18, 0.46, 0.6), (0.6, 0.24, 0.44, 0.55), (-0.08, -0.04, 0.66, 1.0), (0.26, 0.2, 0.4, 0.5))
    out += [dome(cx + rx * a, cy + up * b, rx * w, up * h, up * h * 0.42, "$capShade", INK, 1.1)
            for a, b, w, h in cushions]
    out += [dome(cx + rx * a - rx * w * 0.1, cy + up * b - up * h * 0.14, rx * w * 0.8, up * h * 0.76, up * h * 0.18,
                 "$cap") for a, b, w, h in cushions]
    out += [oval(cx - rx * 0.26, cy - up * 0.62, rx * 0.22, up * 0.17, "$capHi"),
            *(dot(cx + rx * a, cy + up * b, 0.8, "$capHi") for a, b in ((-0.7, -0.2), (0.34, -0.5), (0.66, -0.06), (0.06, -0.24)))]
    return out


def lichen(spots):
    return [shape for x, y, r in spots for shape in (dot(x, y, r * 2.4, "$halo"), dot(x, y, r, "$gill"))]


def boulder(form):
    """One great weathered stone, capped with moss, with a smaller one leaning at its foot."""
    out = [shadow(3, 5, 29, 10, "55"), oval(0, 2, 27, 11, "$halo")]
    if form == 0:
        out += rock([(-24, 1), (-22, -16), (-11, -29), (6, -32), (19, -22), (23, -6), (18, 6), (2, 10), (-17, 8)],
                    facets=([(-20, -14), (-10, -26), (-2, -15), (-15, -5)],),
                    shades=([(6, -31), (18, -21.5), (22, -6), (17, 5), (8, 7), (10, -12)],))
        out += moss(-3, -27, 17, 9, ((-12, 11), (-4, 7), (9, 9)))
        out += path([(2, -18), (5, -9), (2, -2), (5, 8)], 1.2, INK)
        spots = ((-16, -7, 1.3), (13, -13, 1.6), (9, -4, 1.0))
    else:
        out += rock([(-19, 4), (-21, -12), (-9, -36), (3, -41), (14, -30), (17, -8), (13, 6), (-3, 10)],
                    facets=([(-18, -12), (-8, -33), (-3, -18), (-13, -4)],),
                    shades=([(3, -40), (13, -29), (16, -8), (12, 5), (4, 7), (6, -18)],))
        out += moss(-2, -35, 12, 8, ((-8, 13), (5, 9)))
        out += path([(-6, -20), (-1, -12), (-4, -3), (0, 9)], 1.2, INK)
        spots = ((-14, -7, 1.5), (9, -17, 1.2), (6, -2, 1.0))
    out += rock([(9, 9), (11, -3), (19, -8), (28, -2), (27, 7), (18, 11)],
                facets=([(12, -2), (19, -6.5), (22, -2), (14, 2)],))
    out += moss(20, -6, 7, 3.5, ((2, 5),))
    out += [blob(-22, 7, 6, 3.6, LUMPY, "$stoneShade", INK, 1.1), oval(-23, 5.8, 2.8, 1.2, "$stone")]
    return out + lichen(spots)


def drip(x, y, height, width):
    """One stalagmite grown drop by drop: a rounded cone like a guttered candle, with runs down its sides."""
    def half(share):
        return width * (0.5 - 0.2 * share if share <= 0.6 else 0.38 - 0.5 * (share - 0.6))

    top = half(1)
    out = [oval(x, y - height, top, top * 1.1, "$stone", INK, 1.2),
           poly([(x - half(0), y), (x - half(0.6), y - height * 0.6), (x - top, y - height),
                 (x + top, y - height), (x + half(0.6), y - height * 0.6), (x + half(0), y)], "$stone", INK, 1.3),
           oval(x, y - height, max(0.6, top - 0.7), top, "$stone"),
           poly([(x + half(0) * 0.25, y - 1), (x + top * 0.3, y - height), (x + top * 0.85, y - height),
                 (x + half(0.6) * 0.85, y - height * 0.6), (x + half(0) * 0.85, y - 1)], "$stoneShade"),
           line(x - half(0.15) * 0.6, y - height * 0.12, x - half(0.85) * 0.5, y - height * 0.86, 1.5, "$stoneHi"),
           dot(x - top * 0.25, y - height - top * 0.4, top * 0.45, "$stoneHi")]
    # Runs that stopped part way down, each ending in the bead it froze as.
    for across, start, stop in ((-0.62, 0.72, 0.4), (0.12, 0.9, 0.58), (0.5, 0.5, 0.2)):
        x0, x1 = x + half(start) * across, x + half(stop) * across
        y0, y1 = y - height * start, y - height * stop
        out += [capsule(x0, y0, x1, y1, 2.4, "$stoneShade" if across > 0 else "$stone"),
                dot(x1, y1, 1.6, "$stoneShade" if across > 0 else "$stone"),
                line(x0 - 1.1, y0, x1 - 1.3, y1, 0.8, "$stoneHi"),
                line(x1 - 1.4, y1 + 1.7, x1 + 1.4, y1 + 1.7, 0.9, INK)]
    return out


def dripstone():
    out = [shadow(2, 5, 27, 9, "50"), oval(0, 1, 27, 12, "$halo"),
           blob(0, 3, 23, 8, LUMPY, "$stoneShade", INK, 1.3), blob(-3, 1.5, 17, 5, LUMPY, "$stone")]
    out += drip(-7, -2, 27, 12) + drip(6, 0, 37, 14) + drip(16, 3, 18, 10) + drip(-16, 4, 15, 10)
    out += drip(-2, 7, 11, 9) + drip(10, 8, 8, 7)
    # Water still stands at the foot, and a drop falls to it.
    out += [oval(-12, 9, 6.5, 2.2, "$capShade", INK, 0.9), oval(-13, 8.6, 3, 0.9, "$shine"),
            line(6, -50, 6, -46, 1.0, "$gill"), dot(6, -44.6, 1.3, "$shine")]
    return out + lichen(((-10, -11, 1.1), (11, -8, 1.3), (17, -6, 0.9), (2, -20, 0.8)))


def pods():
    """Three swollen seed sacs on bowed stalks, each cupped in leaves; one has burst and let its spores go."""
    def sac(x, y, r, lean):
        tip = (x + lean * r * 0.5, y - r * 1.75)
        out = [oval(x, y, r * 1.5, r * 1.5, "$halo"),
               poly([(x - r * 0.6, y - r * 0.6), tip, (x + r * 0.6, y - r * 0.6)], "$capShade", INK, 1.2),
               oval(x, y, r, r * 1.08, "$capShade", INK, 1.3),
               oval(x - r * 0.12, y - r * 0.1, r * 0.8, r * 0.88, "$cap"),
               oval(x - r * 0.34, y - r * 0.44, r * 0.26, r * 0.34, "$capHi", turn=30),
               dot(x - r * 0.42, y - r * 0.52, r * 0.12, "$shine")]
        # Freckles that glow through the skin.
        out += [dot(x + dx * r, y + dy * r, r * s, "$gill") for dx, dy, s in
                ((0.3, -0.25, 0.14), (0.05, 0.25, 0.18), (-0.45, 0.2, 0.11), (0.5, 0.3, 0.1), (-0.1, -0.6, 0.08))]
        # The cup of leaves that holds it.
        for dx, dy in ((-1.15, -0.05), (1.15, -0.05), (0.0, 0.75)):
            out.append(poly([(x - r * 0.45, y + r * 1.05), (x + dx * r, y + dy * r), (x + r * 0.45, y + r * 1.05)],
                            "$stemShade", INK, 1.0))
        return out

    out = [shadow(1, 5, 20, 6.5)]
    for x2, y2 in ((-21, 3), (22, 2), (-10, 10), (12, 9)):
        out += gnarl([(0, 2), (x2 * 0.6, y2 * 0.4 - 3), (x2, y2)], [6, 5, 1.2], "$capShade", INK, 0.9)
        out.append(line(0, 2, x2 * 0.6, y2 * 0.4 - 3, 0.9, "$cap"))
    out += gnarl([(-2, 3), (-10, -4), (-12, -14)], [4.4, 3.4, 3], "$stemShade", INK, 1.0)
    out += gnarl([(0, 3), (4, -11), (1, -22)], [4.8, 3.8, 3.2], "$stemShade", INK, 1.0)
    out += gnarl([(2, 3), (11, 0), (14, -7)], [4, 3.2, 2.8], "$stemShade", INK, 1.0)
    out += sac(1, -31, 9, 0.5) + sac(-13, -20, 7, -0.8)
    out += [oval(15, -12, 10, 9, "$halo"),
            poly([(9, -10), (4, -21), (11, -17), (14, -11)], "$cap", INK, 1.2),
            poly([(16, -11), (23, -22), (24, -12), (20, -7)], "$capShade", INK, 1.2),
            poly([(13, -11), (14, -20), (18, -11)], "$capShade", INK, 1.0),
            oval(15, -9, 6.6, 5, "$capShade", INK, 1.2), oval(15, -11, 4.8, 2.6, "$gill"), oval(15, -11.6, 2.4, 1.4, "$shine")]
    out += [dot(x, y, r, "$shine") for x, y, r in
            ((15, -20, 1.2), (20, -26, 1.0), (11, -27, 0.9), (23, -33, 0.8), (17, -38, 0.7), (-19, -36, 0.7))]
    return out


def button(x, y, r):
    return [capsule(x, y + r * 0.9, x, y, r * 0.65, "$stemShade", INK, 0.8),
            dome(x, y, r, r * 0.95, r * 0.4, "$cap", INK, 0.9),
            oval(x, y + r * 0.22, r * 0.72, r * 0.18, "$gill"),
            oval(x - r * 0.34, y - r * 0.5, r * 0.3, r * 0.2, "$shine")]


def log():
    wood, lit = "#2C3B3A", "#46594F"
    return [
        capsule(-17, -3, 15, 1, 12, wood, INK, 1.3),
        line(-16, -6.5, 13, -3, 2.4, lit),
        *path([(-13, 0), (-2, 0.5)], 1.0, "#18262A"), *path([(1, 4), (11, 4.5)], 1.0, "#18262A"),
        oval(16.5, 1.2, 4.6, 6, "$stemShade", INK, 1.2, 6), oval(16.8, 1.2, 2.8, 4, "$stem", turn=6),
        oval(17, 1.3, 1.2, 1.9, wood, turn=6),
        oval(-9, -7.5, 8, 2.6, "$capShade"), oval(5, -5.5, 7, 2.2, "$capShade"),
    ]


def bed():
    """A fallen stalk crowded with small button caps: what a hand can gather."""
    out = [shadow(1, 5, 25, 7, "50"), oval(0, 0, 25, 13, "$halo"), *log()]
    for x, y, r in ((-14, -13, 4.4), (-6, -16.5, 5.6), (3, -13, 4.6), (10, -10, 3.8), (-19, -7, 3.2),
                    (-9, -8.5, 3.6), (0, -6.5, 3.0), (-15, 2, 3.4), (-7, 5.5, 2.6), (7, -1.5, 3.2), (13, -4.5, 2.4)):
        out += button(x, y, r)
    out += [dot(x, y, r, "$shine") for x, y, r in ((-12, -23, 0.8), (1, -22, 0.7), (9, -18, 0.6))]
    return out


def picked():
    """The stalk once picked: flat, cut stubs where the caps were."""
    out = [oval(1, 4, 23, 6.5, "#00000018"),
           oval(-8, 1, 11, 2.5, "#2C3B3A", INK, 0.8, 3), oval(6, 2.4, 12, 2.6, "#2C3B3A", INK, 0.8, 5),
           oval(-7, 0.3, 7, 1.0, "#46594F", turn=3), oval(16, 2.8, 2.6, 2.4, "$stemShade", INK, 0.8)]
    out += [oval(x, y, 1.9, 0.9, "$stem", INK, 0.6) for x, y in ((-13, 0), (-6, 1.5), (0, 0.5), (7, 2), (11, 1))]
    return out


def write(folder):
    glow_ = palettes(TEAL, BLUE, SEA)
    prop(folder, 47, "giant_glowcap", "Giant Glowcap", giant(0), glow_, 24, glow(-52, 150, "$gill", 0.72),
         forms=(giant(1), giant(2)))
    prop(folder, 48, "mossy_boulder", "Mossy Boulder", boulder(0), glow_, 22, glow(-14, 50, "$gill", 0.32),
         forms=(boulder(1),))
    prop(folder, 49, "spore_pods", "Spore Pods", pods(), glow_, 18, glow(-22, 76, "$gill", 0.62))
    prop(folder, 50, "dripstone_cluster", "Dripstone Cluster", dripstone(), glow_, 20, glow(-10, 50, "$gill", 0.32),
         forms=(mirrored(dripstone()),))
    prop(folder, 51, "glowcap_bed", "Glowcap Bed", bed(), glow_, 22, glow(-10, 84, "$gill", 0.66),
         remnant=picked())
