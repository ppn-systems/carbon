"""The way down and the way up, structures 88 and 89, in tile space [0..32]."""

import math

from .shapes import capsule, dot, dump, line, oval, path, poly, shadow

INK = "#0C0D12"


def structure(folder, number, ident, name, shapes):
    dump(folder / f"{ident}.cvg.json", {
        "schemaVersion": 2, "structureType": number, "id": ident, "displayName": name, "palette": {},
        "shapes": shapes})


def ellipse_point(cx, cy, rx, ry, degrees):
    a = math.radians(degrees)
    return cx + rx * math.cos(a), cy + ry * math.sin(a)


def arc_band(cx, cy, outer, inner, start, end):
    """A piece of a ring between two ovals: four corners."""
    return [ellipse_point(cx, cy, *outer, start), ellipse_point(cx, cy, *outer, end),
            ellipse_point(cx, cy, *inner, end), ellipse_point(cx, cy, *inner, start)]


def deep_shaft():
    cx, cy = 16.0, 15.0
    outer, mouth = (28.0, 19.5), (21.0, 14.0)
    out = [shadow(cx + 1, cy + 5, 33, 21, "55"),
           oval(cx, cy, outer[0] + 1.4, outer[1] + 1.4, "#1B1C24", INK, 1.3),
           oval(cx, cy, mouth[0] + 0.5, mouth[1] + 0.5, "#03040A")]
    # The far wall of the well falls away from its lip into black.
    for i, (colour, inset) in enumerate((("#3A3E4E", 0), ("#262A38", 2.6), ("#161925", 5.2), ("#0B0D15", 7.8))):
        out.append(oval(cx, cy + inset * 0.75, mouth[0] - inset, mouth[1] - inset * 0.85, colour))
    out.append(oval(cx + 1, cy + 6.5, 9.5, 5, "#000000"))
    # Worn steps that wind down the wall, from the lip at the west round the back, each lower and dimmer.
    tones = (("#B9BECD", "#6A7084"), ("#A6ABBC", "#5B6175"), ("#9095A8", "#4C5164"), ("#868B9F", "#434859"),
             ("#676C80", "#323646"), ("#4A4E60", "#222533"), ("#303342", "#151722"))
    for i, (top, riser) in enumerate(tones):
        start = 170 + i * 30
        drop = i * 1.9
        wide = (mouth[0] - 0.3 - i * 1.0, mouth[1] - 0.4 - i * 0.85)
        narrow = (wide[0] - 8.6, wide[1] - 6.4)
        tread = arc_band(cx, cy + drop, wide, narrow, start, start + 25)
        out.append(poly([tread[3], tread[2], (tread[2][0], tread[2][1] + 4.2), (tread[3][0], tread[3][1] + 4.2)],
                        riser, "#05060B", 0.9))
        out.append(poly(tread, top, "#05060B", 1.1))
        out.append(line(*tread[3], *tread[2], 1.1, "#E4E8F4" if i < 2 else "#B4B9C9" if i < 4 else "#6C7284"))

    # The rim: a ring of cut stones, pale where light falls from the north west, deep at the front.
    face = ("#969CAC", "#828899", "#737989")
    for i in range(14):
        step = 360 / 14
        start, end = i * step + 1.6, i * step + step - 1.6
        front = math.sin(math.radians(start + step / 2)) > 0.2
        lift = 0.0 if i % 3 else 1.1
        stone = arc_band(cx, cy - lift, outer, mouth, start, end)
        if front:
            out.append(poly([stone[0], stone[1], (stone[1][0], stone[1][1] + 4), (stone[0][0], stone[0][1] + 4)],
                            "#3D414E", INK, 1.0))
        out.append(poly(stone, "#676C7C" if front else face[i % 3], INK, 1.1))
        lip = arc_band(cx, cy - lift, (outer[0] - 1.6, outer[1] - 1.3), (outer[0] - 3.8, outer[1] - 3.0),
                       start + 3, end - 3)
        out.append(poly(lip, "#868C9D" if front else "#C2C7D6"))
    out += [*path([(-9, 12), (-4, 10.5), (-6, 7)], 0.8, INK), *path([(34, 26), (38, 23.5)], 0.8, INK)]

    # A rope, knotted, from an iron pin on the rim down into the dark.
    rope, hi = "#C29A66", "#F0D29C"
    run = [(38.5, 8), (31, 6), (26, 8.5), (23.5, 15), (22, 24)]
    out += [oval(39.5, 10, 3.8, 1.8, "#1E2028"), capsule(39.5, 10, 39, 0.5, 3.4, "#454B5C", INK, 1.0),
            line(38.4, 2, 39, 8, 1.0, "#8A93A8"), dot(39, 0.4, 2.5, "#6B7388"), dot(38.3, -0.3, 0.9, "#C8D0E0")]
    out += [*path(run, 4.2, INK), *path(run, 2.4, rope), *path(run[:3], 0.8, hi),
            *path([(39, 7), (37, 10.5), (42, 13.5), (45.5, 11)], 3.0, INK),
            *path([(39, 7), (37, 10.5), (42, 13.5), (45.5, 11)], 1.5, rope)]
    out += [dot(x, y, 1.9, hi) for x, y in ((31.4, 6.2), (25.4, 9.6), (23.4, 16.5))]
    out += [line(22, 24, 21.6, 27, 1.4, "#7A6446")]

    # The cold breath of the deep: pale wisps that curl up from the black and thin away.
    for x, y, height, sway, phase, width in ((15, 23, 32, 2.8, 0.0, 1.5), (20, 22, 40, 2.6, 2.2, 1.2)):
        curl = [(x + math.sin(i * 0.62 + phase) * sway * (0.4 + i / 14), y - height * i / 12) for i in range(13)]
        out += path(curl[:10], width * 2.4, "#BFF4F014") + path(curl[:9], width, "#D8FBF830")
        out += path(curl[3:12], 0.8, "#F4FFFE58")
    out += [oval(15, 13, 10, 5.5, "#CFF3F01C"), oval(14, 2, 7, 4.5, "#CFF3F016"), oval(17, -10, 5, 3.6, "#CFF3F012")]
    out += [dot(x, y, r, "#EFFFFCC0") for x, y, r in ((6, -10, 0.9), (24, -14, 0.7), (11, -20, 0.6), (23, 2, 0.6))]
    return out


def deep_ascent():
    out = [shadow(17, 27, 27, 10, "50"), oval(16, 26, 24, 9, "#2A2B33", INK, 1.0)]
    # The way the stair climbs into: a dark throat behind the top step.
    out += [poly([(5, -12), (10, -18), (22, -18), (27, -12), (28, 2), (4, 2)], "#23252F", INK, 1.3)]
    # Steps from the top down, each wider and lower than the one above.
    steps = 6
    for i in range(steps):
        k = i / (steps - 1)
        top = -8 + i * 6.6
        back, front = 8 + k * 7.0, 9.2 + k * 7.0
        tread, riser = top + 4.2, top + 7.4
        light = ("#E6DFC6", "#D6D0BC", "#C0BCAE", "#A9A79F", "#94948F", "#83858A")[i]
        dark = ("#8F8872", "#7F7A6C", "#6E6B64", "#5E5D5C", "#505157", "#454750")[i]
        out += [poly([(16 - back, top), (16 + back, top), (16 + front, tread), (16 - front, tread)], light, INK, 0.9),
                poly([(16 - front, tread), (16 + front, tread), (16 + front, riser), (16 - front, riser)], dark, INK,
                     0.9),
                line(16 - back + 1, top + 0.9, 16 + back - 1, top + 0.9, 0.8, "#FFF6D8" if i < 3 else "#B9B9B2"),
                line(16 - back * 0.45 + i, top + 2, 16 - back * 0.25 + i, tread - 0.3, 0.7, dark)]
    # Kerb stones that hold the stair, and two old pillars at its head.
    for side in (-1, 1):
        def at(x, y):
            return (16 + side * x, y)

        def block(points, colour):
            points = [at(*p) for p in points]
            return poly(points if side > 0 else points[::-1], colour, INK, 1.1)

        out += [block([(8.5, -8), (13, -8), (20, 22), (15.5, 22)], "#5C6070"),
                block([(9.6, -7), (11.4, -7), (18, 21), (16.4, 21)], "#7E8394"),
                block([(15, 22), (22.5, 20), (23.5, 30), (16, 33)], "#6A6F80"),
                block([(15.6, 22.4), (21.8, 20.8), (22.2, 24), (16.2, 25.8)], "#969BAC"),
                block([(10, -22), (16, -22), (16.5, 0), (10.5, 0)], "#6A6F80"),
                block([(11, -21), (12.8, -21), (13.2, -1), (11.4, -1)], "#A3A8B8"),
                block([(9, -26), (17, -26), (17.6, -21.5), (8.4, -21.5)], "#868B9C"),
                block([(8.5, 0), (18, 0), (18.6, 4.5), (9.2, 4.5)], "#565A69"),
                line(*at(13, -14), *at(15.5, -11), 0.8, INK), line(*at(17, 27), *at(20, 26), 0.8, INK)]
    # Light falls from above: a wide faint beam, a bright core, a pool on the top steps.
    out += [poly([(9, -48), (23, -48), (33, 16), (-1, 16)], "#FFEFBE1E"),
            poly([(11.5, -48), (20.5, -48), (27, 12), (5, 12)], "#FFF2C62A"),
            poly([(14, -48), (18, -48), (21, 6), (11, 6)], "#FFF7DA32"),
            oval(16, -2, 10, 4, "#FFF4CC48"), oval(16, -3.5, 6, 2.2, "#FFFBEA66")]
    out += [dot(x, y, r, "#FFF8DCD0") for x, y, r in
            ((13, -30, 0.9), (20, -20, 0.7), (11, -12, 0.6), (19, -38, 0.6), (23, -6, 0.8), (15, -17, 0.5))]
    # Fallen bits of the old work.
    out += [poly([(-9, 27), (-6, 23), (-2, 25), (-3, 29)], "#6A6F80", INK, 0.9),
            poly([(34, 28), (37, 25), (41, 27), (38, 31)], "#565A69", INK, 0.9)]
    return out


def write(folder):
    structure(folder, 88, "deep_shaft", "Deep Shaft", deep_shaft())
    structure(folder, 89, "deep_ascent", "Deep Ascent", deep_ascent())
