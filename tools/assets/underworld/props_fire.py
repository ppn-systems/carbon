"""Sea of Fire, props 62 to 66."""

import math

from .shapes import LUMPY, blob, capsule, dot, glow, gnarl, taper, line, oval, path, poly, prop, shadow

INK = "#050203"


def palettes():
    keys = ("rock", "rockShade", "rockHi", "lava", "hot", "ember", "halo", "smoke")
    rows = (("#2E2527", "#1A1315", "#5A4646", "#FF6A14", "#FFD46A", "#C2300C", "#FF5A1418", "#6A5A5A66"),
            ("#2B2628", "#171416", "#554A50", "#FF8C1A", "#FFEA94", "#C85006", "#FF861A18", "#68606466"),
            ("#332325", "#1D1012", "#623F42", "#F4401C", "#FF9A5A", "#A01408", "#FF381A18", "#6C545466"))
    return [dict(zip(keys, row)) for row in rows]


def crack(points, width=1.8):
    """A glowing split: red edge, orange in it, and a hot thread along the middle."""
    return path(points, width * 1.9, "$ember") + path(points, width, "$lava") + path(points, width * 0.36, "$hot")


def puff(x, y, r):
    return [oval(x, y, r, r * 0.8, "$smoke"), oval(x - r * 0.35, y - r * 0.2, r * 0.6, r * 0.5, "$smoke")]


def collar(cx, cy, rx, ry, ragged):
    """One course of the stack: a short ragged drum, its lip lit from above and to the left."""
    a, b, c, d = ragged
    top, foot = cy - ry, cy + ry
    body = [(cx - rx - a, foot - 2), (cx - rx * 0.86, top + b), (cx - rx * 0.4, top - c), (cx + rx * 0.3, top - d),
            (cx + rx * 0.88, top + c), (cx + rx + d, foot - 3), (cx + rx * 0.6, foot + 2.5), (cx - rx * 0.5, foot + 2.5)]
    return [
        poly(body, "$rock", INK, 1.4),
        poly([(cx + rx * 0.3, top - d + 1), (cx + rx * 0.88 - 0.8, top + c + 0.6), (cx + rx + d - 1.2, foot - 3),
              (cx + rx * 0.58, foot + 1.6), (cx + rx * 0.22, foot)], "$rockShade"),
        poly([(cx - rx * 0.86 + 0.6, top + b + 0.4), (cx - rx * 0.4, top - c + 1), (cx - rx * 0.36, foot - 1),
              (cx - rx - a + 1.6, foot - 2.4)], "$rockHi"),
        *path([(cx - rx * 0.86, top + b + 1), (cx - rx * 0.4, top - c + 1.4), (cx + rx * 0.3, top - d + 1.4),
               (cx + rx * 0.7, top + c + 1)], 1.2, "$rockHi"),
        line(cx - rx * 0.05, top + 1.5, cx + rx * 0.06, foot - 1.5, 1.0, INK),
    ]


def chimney(form):
    out = [shadow(3, 6, 28, 9, "55"), oval(0, 1, 31, 12, "$halo")]
    rough = ((2.0, 0.5, 1.5, 0.0), (0.0, 2.0, 0.0, 2.2), (1.5, 0.0, 2.5, 0.8), (0.5, 1.5, 0.0, 1.8))
    if form == 0:
        stack = ((1, -6, 19, 8), (-1, -19, 15.5, 7), (1.5, -31, 13.5, 6.5), (-0.5, -43, 11, 6.5), (1, -54, 10.5, 6),
                 (0, -65, 9.5, 6))
        mouth = (0, -72, 11)
    else:
        stack = ((2, -6, 18, 8), (-1, -19, 16, 7), (-4, -32, 12.5, 7), (-3, -44, 11, 6), (0, -56, 9, 7),
                 (0, -68, 9, 6))
        mouth = (0, -75, 10.5)
    courses = [collar(cx, cy, rx, ry, rough[(i + form) % 4]) for i, (cx, cy, rx, ry) in enumerate(stack)]
    # One silhouette: every outline first, then the rock over them, so no black seam cuts the stack into drums.
    out += [course[0] for course in courses]
    for course in courses:
        out.append({key: value for key, value in course[0].items() if not key.startswith("outline")})
        out += course[1:-1]
    mx, my, mr = mouth
    # The jagged lip, the glow inside it.
    out += [oval(mx, my - 3, mr * 2.1, mr * 1.5, "$halo"),
            *(poly([(mx + a - 3, my + 1), (mx + a, my - h), (mx + a + 3, my + 1)], "$rock", INK, 1.2)
              for a, h in ((-8, 6), (-1, 8), (7, 4))),
            oval(mx, my + 1, mr, mr * 0.42, "$rockHi", INK, 1.3), oval(mx, my + 1.2, mr * 0.74, mr * 0.28, "$lava"),
            oval(mx - 1, my + 1.2, mr * 0.4, mr * 0.16, "$hot"),
            *crack([(mx - 6, my + 4), (mx - 8.5, my + 13), (mx - 5, my + 22), (mx - 9, my + 34), (mx - 8, my + 42)], 2.2),
            dot(mx - 8, my + 44.5, 2.3, "$lava"), dot(mx - 8, my + 44.5, 1.0, "$hot"),
            *crack([(mx + 6, my + 3), (mx + 8, my + 11), (mx + 6, my + 15)], 1.6),
            oval(mx + 6, -31, 3.4, 2.6, "$ember", INK, 1.0), oval(mx + 6, -31, 1.8, 1.3, "$hot"),
            *crack([(9, -20), (4, -13), (10, -5), (7, 2)], 1.5), *crack([(-13, -8), (-8, -2), (-12, 4)], 1.4),
            *puff(mx + 3, my - 12, 6), *puff(mx + 10, my - 21, 8), *puff(mx + 5, my - 31, 5),
            *(dot(x, y, r, "$hot") for x, y, r in ((mx - 7, my - 11, 0.9), (mx + 13, my - 7, 0.8), (mx - 3, my - 22, 0.7))),
            *(blob(x, y, r, r * 0.62, LUMPY, "$rock", INK, 1.1) for x, y, r in ((-20, 4, 7), (19, 5, 6), (-9, 8, 4))),
            oval(-21, 2.2, 3, 1.3, "$rockHi"), oval(18, 3.4, 2.6, 1.1, "$rockHi")]
    return out


def blade(bx, by, tx, ty, width, bend):
    """One hooked tongue of black glass, thin at the tip, with a cold sheen down its outer edge."""
    # A curve from the foot to the tip that bows out by `bend`, cut into three pieces.
    cx, cy = (bx + tx) / 2 + bend, (by + ty) / 2 - 2

    def at(t):
        return ((1 - t) ** 2 * bx + 2 * (1 - t) * t * cx + t * t * tx,
                (1 - t) ** 2 * by + 2 * (1 - t) * t * cy + t * t * ty)

    ts = (0.0, 0.36, 0.7, 1.0)
    points = [at(t) for t in ts]
    widths = [width, width * 0.86, width * 0.56, 0.6]
    out = gnarl_blade(points, [w + 2.6 for w in widths], INK) + gnarl_blade(points, widths, "$glass")
    side = 1 if bend > 0 else -1
    for (x, y), (x2, y2), w, w2 in zip(points, points[1:], widths, widths[1:]):
        out.append(taper(x + side * w * 0.22, y, x2 + side * w2 * 0.22, y2, w * 0.34, max(0.4, w2 * 0.34), "$glassHi"))
        out.append(line(x + side * w * 0.36, y, x2 + side * w2 * 0.36, y2, 0.9, "$sheen"))
    return out


def gnarl_blade(points, widths, colour):
    return [taper(*a, *b, w, w2, colour) for a, b, w, w2 in zip(points, points[1:], widths, widths[1:])]


def glass_palettes():
    keys = ("glass", "glassHi", "glassShade", "sheen", "lava", "hot", "halo")
    rows = (("#1C1A2A", "#3A3A5C", "#0C0B14", "#A9C8FF", "#FF6A14", "#FFD46A", "#FF5A1418"),
            ("#241724", "#4E2E4C", "#120A12", "#F0B8FF", "#F4401C", "#FF9A5A", "#FF381A18"),
            ("#14221F", "#2A4A44", "#08110F", "#A8FFE4", "#FF8C1A", "#FFEA94", "#FF861A18"))
    return [dict(zip(keys, row)) for row in rows]


def blades(form):
    out = [shadow(2, 6, 26, 7, "55"), oval(0, 3, 28, 10, "$halo")]
    if form == 0:
        group = ((-9, 2, -27, -33, 11, -9), (9, 2, 27, -29, 10, 9), (0, 2, 13, -50, 13, -9), (-4, 5, -17, -14, 8, -4),
                 (11, 5, 23, -9, 7, 3), (2, 6, -2, -20, 7, -3))
    else:
        group = ((5, 2, 25, -41, 12, 8), (-4, 2, -22, -44, 12, -10), (-10, 4, -30, -17, 8, -5), (10, 5, 28, -15, 8, 4),
                 (0, 6, -8, -27, 9, 5))
    for spec in group:
        out += blade(*spec)
    out += [blob(0, 5, 17, 4.8, LUMPY, "$glassShade", INK, 1.1), blob(-4, 3.8, 10, 2.8, LUMPY, "$glass"),
            *path([(-12, 5), (-4, 6.5), (2, 4.5), (10, 6)], 1.5, "$lava"), *path([(-4, 6.5), (2, 4.5)], 0.7, "$hot"),
            *(poly([(x, y), (x + 3, y - 3), (x + 6, y + 0.6)], "$glassHi", INK, 0.8) for x, y in ((-27, 8), (20, 9)))]
    return out


def flow(form):
    """Stone that poured from a vent at the back and stopped: one lobed sheet, its skin folded in waves."""
    side = 1 if form == 0 else -1
    vx, vy = -10 * side, -12
    lobes = (((-23, 1, 11, 7), (-9, 5, 11, 7), (8, 6, 13, 8), (23, -1, 10, 6.5), (13, -8, 12, 6))
             if form == 0 else
             ((25, -2, 10, 6.5), (13, 5, 13, 7.5), (-6, 7, 11, 7), (-19, 2, 12, 7), (-14, -6, 11, 6)))
    fan = [(vx - 7, vy - 2), (vx + 7, vy - 4), (22, -9), (28, -1), (10, 7), (-12, 7), (-27, 1)]
    if side < 0:
        fan = [(vx - 7, vy - 4), (vx + 7, vy - 2), (27, -2), (14, 6), (-10, 7), (-26, 0), (-20, -9)]
    out = [shadow(1, 4, 33, 13, "50"), oval(0, 1, 35, 17, "$halo")]
    # The front still burns under the sheet.
    out += [oval(x, y + 3.2, rx, ry, "$ember") for x, y, rx, ry in lobes]
    out += [oval(x, y + 1.9, rx * 0.95, ry * 0.95, "$lava") for x, y, rx, ry in lobes]
    # One silhouette: every outline first, then the rock over them.
    out += [oval(x, y, rx, ry, "$rock", INK, 1.3) for x, y, rx, ry in lobes] + [poly(fan, "$rock", INK, 1.3)]
    out += [oval(x, y, rx, ry, "$rock") for x, y, rx, ry in lobes] + [poly(fan, "$rock")]
    out += [oval(x - rx * 0.18, y - ry * 0.22, rx * 0.6, ry * 0.52, "$rockHi") for x, y, rx, ry in lobes]
    out += [oval(x - rx * 0.1, y - ry * 0.06, rx * 0.6, ry * 0.52, "$rock") for x, y, rx, ry in lobes]
    # Ropes: waves that spread from the vent, broken where one lobe ran over another.
    for radius, spans in ((10, ((20, 70), (88, 150))), (17, ((12, 44), (60, 112), (126, 166))),
                          (24, ((46, 74), (96, 126)))):
        for start, end in spans:
            if side < 0:
                start, end = 180 - end, 180 - start
            arc = [(vx + math.cos(math.radians(a)) * radius * 1.35, vy + math.sin(math.radians(a)) * radius * 0.72)
                   for a in (start + (end - start) * k / 4 for k in range(5))]
            out += path(arc, 2.0, "$rockShade")
            out += path([(x, y - 1.3) for x, y in arc[1:-1]], 0.9, "$rockHi")
    out += [blob(vx, vy, 10, 6, LUMPY, "$rock", INK, 1.2),
            oval(vx, vy - 1.6, 6, 3.2, "$ember", INK, 1.0), oval(vx, vy - 1.6, 4, 2.0, "$lava"),
            dot(vx - 1, vy - 2, 1.2, "$hot"),
            *crack([(vx + 5 * side, vy + 1), (vx + 10 * side, vy + 4), (vx + 11 * side, vy + 9),
                    (vx + 18 * side, vy + 12), (vx + 19 * side, vy + 17)], 1.6),
            oval(29 * side, 8, 4.2, 2.0, "$ember", INK, 0.9), oval(29 * side, 8, 2.4, 1.1, "$lava"),
            dot(33 * side, 2, 1.1, "$lava"), dot(29 * side, 7.7, 0.8, "$hot")]
    return out


def half_geode(cx, cy, rx, ry, turn, teeth=True):
    """One half of a split stone, its broken face toward us: rough rind, burning bands, a hollow full of points."""
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))

    def at(x, y):
        return cx + x * c - y * s, cy + x * s + y * c

    def ragged(share, shares):
        return [at(math.cos(k * math.tau / len(shares) + 0.2) * rx * share * wide,
                   math.sin(k * math.tau / len(shares) + 0.2) * ry * share * wide) for k, wide in enumerate(shares)]

    skin = (1.06, 0.94, 1.1, 0.96, 1.04, 0.92, 1.08, 0.95, 1.05, 0.93)
    back = ragged(1.24, skin)
    out = [poly(back, "$rockShade", INK, 1.5),
           poly([back[4], back[5], back[6], at(-rx * 0.8, -ry * 0.35)], "$rockHi"),
           poly(ragged(1.04, (1.0, 0.95, 1.03, 0.97, 1.02, 0.94, 1.0, 0.96, 1.03, 0.95)), "$rockHi", INK, 1.1),
           poly(ragged(0.9, (1.0, 0.93, 1.04, 0.95, 1.0, 0.96, 1.02, 0.92, 1.0, 0.97)), "$ember"),
           poly(ragged(0.75, (0.96, 1.05, 0.9, 1.04, 0.95, 1.06, 0.92, 1.02, 0.95, 1.04)), "$lava"),
           poly(ragged(0.6, (1.05, 0.88, 1.08, 0.92, 1.0, 0.9, 1.06, 0.94, 1.04, 0.9)), "#2A0904", "$hot", 1.0)]
    if teeth:
        # Crystals standing up from the floor of the hollow and hanging from its roof, no two alike.
        for x, foot, tip, w in ((-0.3, 0.46, -0.14, 0.17), (0.04, 0.54, -0.3, 0.22), (0.33, 0.42, 0.0, 0.16),
                                (-0.14, 0.52, 0.14, 0.13), (0.2, -0.5, -0.24, 0.1), (-0.24, -0.46, -0.28, 0.09)):
            out += [poly([at(rx * (x - w), ry * foot), at(rx * x, ry * tip), at(rx * (x + w), ry * foot)], "$lava",
                         "$ember", 0.6),
                    poly([at(rx * (x - w * 0.6), ry * foot), at(rx * x, ry * tip), at(rx * x, ry * foot)], "$hot")]
    out.append(line(*at(-rx * 0.66, -ry * 0.3), *at(-rx * 0.34, -ry * 0.68), 1.2, "#FFF4D8"))
    return out


def ember_geode(form):
    """A black stone cracked in two, fallen open: each half shows the fire banded inside it."""
    out = [shadow(2, 7, 30, 9, "55"), oval(0, -8, 30, 22, "$halo"), oval(0, 7, 20, 6, "$halo")]
    if form == 0:
        out += half_geode(-14, -10, 11.5, 17, -20) + half_geode(13, -8, 11, 15.5, 24)
        loose = ((0, 5, 4.0), (-4, 10, 2.4), (6, 9, 2.0))
    else:
        out += half_geode(-7, -15, 14, 20, -6) + half_geode(17, 1, 13, 8, 10, teeth=False)
        loose = ((4, 8, 3.4), (-19, 7, 2.6), (-12, 10, 2.0))
    for x, y, r in loose:
        out.append(poly([(x - r, y), (x - r * 0.2, y - r * 1.3), (x + r, y - r * 0.2), (x + r * 0.3, y + r * 0.5)],
                        "$lava", INK, 0.9))
        out.append(dot(x, y - r * 0.4, r * 0.3, "$hot"))
    out += [blob(-23, 7, 6, 3.4, LUMPY, "$rock", INK, 1.0), blob(25, 8, 4.5, 2.8, LUMPY, "$rockShade", INK, 1.0),
            *(dot(x, y, r, "$hot") for x, y, r in ((-2, -24, 0.9), (3, -31, 0.7), (-6, -36, 0.6)))]
    return out


def heart(form):
    """A mound of slag split down the middle: the molten heart shows whole between the halves."""
    top = -29 if form == 0 else -26
    return [
        shadow(2, 6, 25, 8, "55"), oval(0, -10, 27, 24, "$halo"),
        oval(0, 3, 16, 5.5, "$ember"), oval(0, 3, 11, 3.6, "$lava"),
        poly([(-22, 4), (-21, -8), (-16, -19), (-8, -24), (-6, -17), (-9, -9), (-5, 5)], "$rock", INK, 1.5),
        poly([(22, 4), (20, -10), (14, -18), (7, -21), (8, -14), (10, -7), (5, 6)], "$rockShade", INK, 1.5),
        poly([(-19, -8), (-15, -17), (-9, -21), (-9, -17), (-16, -9)], "$rockHi"),
        poly([(9, -18), (14, -16), (19, -9), (15, -10)], "$rockHi"),
        *crack([(-16, 1), (-13, -7), (-17, -12)], 1.3), *crack([(16, 0), (13, -6), (15, -11)], 1.3),
        # The heart: a faceted ember, brightest in the middle.
        oval(0, -11, 14, 15, "$halo"),
        poly([(-6, -20), (0, top), (6.5, -19), (8.5, -9), (4, 1), (-4, 1), (-8.5, -10)], "$ember", INK, 1.4),
        poly([(-4.6, -18.5), (0, top + 4), (5, -17.5), (6.4, -9), (3, -1), (-3, -1), (-6.4, -10)], "$lava"),
        poly([(-2.6, -16), (0.4, top + 10), (3.4, -14), (3, -7), (0, -3.6), (-3.4, -9)], "$hot"),
        line(-1, -14, -1, -8, 1.2, "#FFFFF0"),
        *path([(-6, -13), (-1, -11), (7, -14)], 0.9, "$ember"),
        blob(-13, 6, 7, 3.6, LUMPY, "$rock", INK, 1.1), blob(12, 7, 6, 3.2, LUMPY, "$rockShade", INK, 1.1),
        *(dot(x, y, r, "$hot") for x, y, r in ((-4, top - 3, 0.9), (6, top - 6, 0.7), (-11, -29, 0.6))),
    ]


def spent_heart():
    return [oval(1, 4, 22, 6.5, "#00000018"),
            blob(-10, 2, 10, 3.8, LUMPY, "$rock", INK, 0.8), blob(10, 2.6, 10, 3.6, LUMPY, "$rockShade", INK, 0.8),
            oval(0, 3, 6, 2.6, "#0A0506", INK, 0.6), path([(-2.6, 3.4), (2.4, 3)], 1.0, "$ember")[0],
            oval(-13, 0.8, 3.4, 1.0, "$rockHi"), oval(6, 6.4, 1.6, 0.8, "$rock", INK, 0.5)]


def write(folder):
    colours = palettes()
    prop(folder, 62, "cinder_chimney", "Cinder Chimney", chimney(0), colours, 26, glow(-68, 140, "$lava", 0.74),
         forms=(chimney(1),))
    prop(folder, 63, "obsidian_blades", "Obsidian Blades", blades(0), glass_palettes(), 20, glow(2, 50, "$lava", 0.4),
         forms=(blades(1),))
    prop(folder, 64, "cooled_flow", "Cooled Flow", flow(0), colours, 24, glow(0, 70, "$lava", 0.5), forms=(flow(1),))
    prop(folder, 65, "ember_geode", "Ember Geode", ember_geode(0), colours, 22, glow(-10, 80, "$lava", 0.6),
         forms=(ember_geode(1),))
    prop(folder, 66, "slagheart_vein", "Slagheart Vein", heart(0), colours, 22, glow(-12, 96, "$lava", 0.72),
         forms=(heart(1),), remnant=spent_heart())
