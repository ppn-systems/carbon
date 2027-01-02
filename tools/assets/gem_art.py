#!/usr/bin/env python3
"""Draws the gem icons from one source: `python3 -I tools/assets/gem_art.py` from anywhere.

Each kind has its own cut (a silhouette), palette and mark; the grade is the number of stones, and
grade III sits in a gold setting. Grades IV and V are one large stone with a light within, in a gold setting of four points;
V adds a second colour of light to it. The script writes resources/art/items/<kind>_<grade>.cvg.json.
The item ids come from resources/config/items.json; catalog.cvg.json is edited by hand.
"""

import json
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))

from art_shapes import OUTLINE, dot, extent, fitted, polygon, ring, stroke  # noqa: E402

ROOT = pathlib.Path(__file__).resolve().parents[2]
ITEMS = ROOT / "resources" / "art" / "items"
GOLD, GOLD_LIGHT = "#F59E0B", "#FDE68A"

# The clear space between two stones: more than their outlines take, so the grade is counted in black.
GAP = 2.5

def oval(rx, ry, corners=12):
    """A true oval: twelve corners, the most a polygon of the art may have."""
    return [(round(rx * math.sin(i * math.tau / corners), 2), round(-ry * math.cos(i * math.tau / corners), 2))
            for i in range(corners)]


# (cut, base, light, shadow, mark). A cut is a convex outline at full size; None is the jade disc with a hole.
KINDS = {
    "ruby": ([(-8.8, -5.4), (-5.2, -8.8), (5.2, -8.8), (8.8, -5.4), (8.4, 1.0), (0.0, 9.2), (-8.4, 1.0)],
             "#DC2626", "#F87171", "#7F1D1D", "#FEE2E2"),
    "sapphire": (oval(7.4, 9.0), "#2563EB", "#93C5FD", "#1E3A8A", "#DBEAFE"),
    "emerald": ([(-5.0, -8.8), (5.0, -8.8), (7.6, -6.0), (7.6, 6.0), (5.0, 8.8), (-5.0, 8.8), (-7.6, 6.0), (-7.6, -6.0)],
                "#16A34A", "#86EFAC", "#14532D", "#DCFCE7"),
    "topaz": ([(0.0, -9.0), (8.8, 0.0), (0.0, 9.0), (-8.8, 0.0)], "#EAB308", "#FDE68A", "#854D0E", "#FEFCE8"),
    "amethyst": ([(0.0, -9.2), (7.8, -4.6), (7.8, 4.6), (0.0, 9.2), (-7.8, 4.6), (-7.8, -4.6)],
                 "#9333EA", "#D8B4FE", "#581C87", "#F3E8FF"),
    "citrine": ([(-1.8, -8.8), (1.8, -8.8), (9.0, 5.0), (7.2, 8.2), (-7.2, 8.2), (-9.0, 5.0)],
                "#F97316", "#FDBA74", "#9A3412", "#FFF7ED"),
    "aquamarine": ([(-1.2, -9.0), (1.2, -9.0), (9.0, -2.8), (5.6, 8.6), (-5.6, 8.6), (-9.0, -2.8)],
                   "#22D3EE", "#CFFAFE", "#0E7490", "#FFFFFF"),
    "pearl": ([(-2.3, -8.6), (2.3, -8.6), (6.3, -6.3), (8.6, -2.3), (8.6, 2.3), (6.3, 6.3), (2.3, 8.6), (-2.3, 8.6),
               (-6.3, 6.3), (-8.6, 2.3), (-8.6, -2.3), (-6.3, -6.3)], "#E2E8F0", "#FFFFFF", "#94A3B8", "#A5B4FC"),
    "garnet": ([(-9.2, 0.0), (-6.2, -3.8), (-2.6, -5.8), (2.6, -5.8), (6.2, -3.8), (9.2, 0.0), (6.2, 3.8), (2.6, 5.8),
                (-2.6, 5.8), (-6.2, 3.8)], "#9F1239", "#E11D48", "#4C0519", "#FECDD3"),
    "turquoise": ([(-7.0, -6.2), (-1.0, -9.0), (6.4, -6.4), (9.0, 0.4), (6.0, 7.0), (-1.0, 9.0), (-7.6, 5.6), (-9.0, -0.8)],
                  "#0D9488", "#5EEAD4", "#115E59", "#042F2E"),
    "jade": (None, "#A7D9A0", "#E3F4DC", "#5E9461", "#4C7A52"),
    "onyx": ([(-9.2, -3.6), (-7.6, -5.2), (7.6, -5.2), (9.2, -3.6), (9.2, 3.6), (7.6, 5.2), (-7.6, 5.2), (-9.2, 3.6)],
             "#3F3F5E", "#9C9CC4", "#1C1C30", "#F8FAFC"),
}

# Marks on the table of the large stone, as strokes (x, y, x2, y2, thickness) or dots (x, y, radius), in full-size units.
# A kind with a face of its own (FACES, below) has none: its cut says which stone it is.
MARKS = {
    "ruby": [(-2.6, -2.6, 0.0, 0.4, 1.3), (0.0, 0.4, 2.6, -2.6, 1.3)],
    "amethyst": [(0.0, -2.2, 1.0), (-2.1, 1.4, 1.0), (2.1, 1.4, 1.0)],
    "citrine": [(-2.2, 3.4, 0.0, -0.4, 1.2), (0.0, -0.4, 2.2, 3.4, 1.2), (-2.2, 3.4, 2.2, 3.4, 1.2)],
    "aquamarine": [(-3.0, 3.4, -1.0, 2.0, 1.2), (-1.0, 2.0, 1.0, 3.4, 1.2), (1.0, 3.4, 3.0, 2.0, 1.2)],
    "pearl": [(2.4, 2.4, 1.5)],
    "turquoise": [(-5.0, -2.4, -1.2, 0.4, 0.9), (-1.2, 0.4, 4.8, -1.2, 0.9), (-1.2, 0.4, 0.8, 5.2, 0.9)],
    "onyx": [(-7.6, 1.0, 7.6, -1.0, 1.2)],
}

ROMAN = {1: "I", 2: "II", 3: "III", 4: "IV", 5: "V"}


def placed(points, cx, cy, scale, grow=1.0, dx=0.0, dy=0.0):
    return [(cx + (x * grow + dx) * scale, cy + (y * grow + dy) * scale) for x, y in points]


def disc(cx, cy, scale, base, light, shadow):
    """The jade stone: a flat disc with a hole, so it is told from a pearl when filled black."""
    return [
        ring(cx, cy, 6.3 * scale, 5.4 * scale + 1.4, OUTLINE),
        ring(cx, cy, 6.3 * scale, 5.4 * scale, base),
        ring(cx, cy, 7.6 * scale, 1.7 * scale, light),
        ring(cx, cy, 4.6 * scale, 1.3 * scale, shadow),
        dot(cx - 4.4 * scale, cy - 4.4 * scale, 0.8 * max(scale, 0.6), "#FFFFFF"),
    ]


def large(kind, cx, cy, scale):
    cut, base, light, shadow, mark = KINDS[kind]
    if cut is None:
        notches = [stroke(cx + dx * scale, cy, cx + (dx + 2.2) * scale, cy, 1.1 * scale, mark) for dx in (-7.4, 5.2)]
        return disc(cx, cy, scale, base, light, shadow) + notches

    shapes = [
        polygon(placed(cut, cx, cy, scale), base, outline=True),
        polygon(placed(cut, cx, cy, scale, grow=0.82, dx=1.1, dy=1.1), shadow),
        polygon(placed(cut, cx, cy, scale, grow=0.82, dx=-0.8, dy=-0.8), light),
    ]
    face = FACES.get(kind, tabled)
    shapes += face(kind, cx, cy, scale)
    top = min(y for _, y in cut)
    left = min(x for x, _ in cut)
    shapes.append(dot(cx + left * 0.34 * scale, cy + top * 0.4 * scale, 0.9 * scale, "#FFFFFF"))
    return shapes


def line(cx, cy, scale, a, b, color, thickness=0.9):
    """A facet edge from one point of the stone to another, in full-size units."""
    return stroke(cx + a[0] * scale, cy + a[1] * scale, cx + b[0] * scale, cy + b[1] * scale, thickness * scale, color)


def tabled(kind, cx, cy, scale):
    """The plain face: a flat table with the mark of the kind on it."""
    cut, base, _, _, mark = KINDS[kind]
    shapes = [polygon(placed(cut, cx, cy, scale, grow=0.62), base, outline=True)]
    for entry in MARKS[kind]:
        if len(entry) == 3:
            x, y, radius = entry
            shapes.append(dot(cx + x * scale, cy + y * scale, radius * scale, mark))
        else:
            x, y, x2, y2, thickness = entry
            shapes.append(stroke(cx + x * scale, cy + y * scale, cx + x2 * scale, cy + y2 * scale, thickness * scale, mark))

    return shapes


def step_cut(kind, cx, cy, scale):
    """Emerald: a rectangle inside a rectangle, and a facet line at each of the four corners."""
    cut, base, light, _, _ = KINDS[kind]
    corners = [(-5.9, -7.3), (5.9, -7.3), (5.9, 7.3), (-5.9, 7.3)]
    table = [(-4.2, -5.4), (4.2, -5.4), (4.2, 5.4), (-4.2, 5.4)]
    step = [(-2.3, -3.3), (2.3, -3.3), (2.3, 3.3), (-2.3, 3.3)]
    heart = [(-1.0, -2.0), (1.0, -2.0), (1.0, 2.0), (-1.0, 2.0)]
    return [polygon(placed(table, cx, cy, scale), base, outline=True),
            *[line(cx, cy, scale, a, (a[0] * 0.75, a[1] * 0.77), "#DCFCE7") for a in corners],
            polygon(placed(step, cx, cy, scale), light),
            polygon(placed(heart, cx, cy, scale), base)]


def brilliant(kind, cx, cy, scale):
    """Sapphire: an oval table with six facet edges running out from it."""
    cut, base, light, _, mark = KINDS[kind]
    spokes = [(math.sin(i * math.tau / 6), -math.cos(i * math.tau / 6)) for i in range(6)]
    edges = [line(cx, cy, scale, (x * 2.6, y * 3.2), (x * 5.9, y * 7.3), mark) for x, y in spokes]
    return [polygon(placed(cut, cx, cy, scale, grow=0.7), base), *edges,
            polygon(placed(oval(3.2, 4.0, 6), cx, cy, scale), light),
            polygon(placed(oval(2.2, 2.8, 6), cx, cy, scale, dx=0.5, dy=0.5), "#1D4ED8")]


def cross_facet(kind, cx, cy, scale):
    """Topaz: a square table set across the diamond, its corners carried out to the edges, so every edge runs aslant."""
    _, base, _, _, mark = KINDS[kind]
    corners = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
    square = [(x * 2.9, y * 2.9) for x, y in corners]
    return [*[line(cx, cy, scale, (x * 2.9, y * 2.9), (x * 4.3, y * 4.4), mark, 1.0) for x, y in corners],
            polygon(placed(square, cx, cy, scale), "#FDE68A", outline=True),
            polygon(placed(square, cx, cy, scale, grow=0.62, dx=0.5, dy=0.5), base)]


def cabochon(kind, cx, cy, scale):
    """Garnet: a smooth dome with no facet, told by the one crescent of light on it."""
    cut, base, light, _, mark = KINDS[kind]
    crescent = [(-5.8, 0.2), (-4.4, -2.4), (-1.8, -3.6), (0.8, -3.8)]
    return [polygon(placed(cut, cx, cy, scale, grow=0.66, dx=-0.6, dy=-0.4), base),
            *[line(cx, cy, scale, a, b, mark, 1.3) for a, b in zip(crescent, crescent[1:])]]


FACES = {"emerald": step_cut, "sapphire": brilliant, "topaz": cross_facet, "garnet": cabochon}


def small(kind, cx, cy, scale):
    cut, base, light, shadow, _ = KINDS[kind]
    if cut is None:
        return [ring(cx, cy, 6.0 * scale, 6.2 * scale + 1.4, OUTLINE), ring(cx, cy, 6.0 * scale, 6.2 * scale, base),
                ring(cx, cy, 7.4 * scale, 2.2 * scale, light)]

    return [
        polygon(placed(cut, cx, cy, scale), base, outline=True),
        polygon(placed(cut, cx, cy, scale, grow=0.56, dx=-1.2, dy=-1.2), light),
        dot(cx - 2.6 * scale, cy - 2.6 * scale, 0.55, "#FFFFFF"),
    ]


def cradled(kind, cx, cy, scale):
    """A pearl lies in a half shell, so its outline is not that of a coin or a token."""
    stone = large(kind, cx, cy, scale)
    if kind != "pearl":
        return stone

    shell = [(-10.4, 3.4), (10.4, 3.4), (5.0, 11.4), (-5.0, 11.4)]
    ribs = [stroke(cx + x * scale, cy + 6.0 * scale, cx + x * 0.45 * scale, cy + 10.4 * scale, 0.9 * scale, "#A78BFA")
            for x in (-5.5, 0.0, 5.5)]
    return [polygon(placed(shell, cx, cy, scale), "#C4B5FD", outline=True), *ribs, *stone]


def corners(shape):
    """The outline of a part of the silhouette, as points; a ring is its outer circle."""
    if shape["kind"] == "polygon":
        return shape["points"]

    reach = shape["rx"] + shape.get("thickness", 0.0) / 2
    return [(shape["x"] + reach * math.cos(i * math.pi / 12), shape["y"] + reach * math.sin(i * math.pi / 12)) for i in range(24)]


def to_segment(p, a, b):
    ax, ay, bx, by = a[0], a[1], b[0], b[1]
    dx, dy = bx - ax, by - ay
    length = dx * dx + dy * dy
    t = 0.0 if length == 0 else max(0.0, min(1.0, ((p[0] - ax) * dx + (p[1] - ay) * dy) / length))
    return math.hypot(p[0] - ax - t * dx, p[1] - ay - t * dy)


def inside(p, outline):
    signs = [(b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]) for a, b in zip(outline, outline[1:] + outline[:1])]
    return all(v >= 0 for v in signs) or all(v <= 0 for v in signs)


def gap(first, second):
    """The distance between two sets of convex parts, nought when they touch."""
    best = math.inf
    for one in first:
        for other in second:
            a, b = [tuple(p) for p in corners(one)], [tuple(p) for p in corners(other)]
            if any(inside(p, b) for p in a) or any(inside(p, a) for p in b):
                return 0.0

            for points, outline in ((a, b), (b, a)):
                best = min(best, *(to_segment(p, q, r) for p in points for q, r in zip(outline, outline[1:] + outline[:1])))

    return best


def silhouette(shapes):
    return [shape for shape in shapes if shape["kind"] in ("polygon", "ring") or shape.get("outlineColor")]


def beside(kind, around, ux, uy, scale):
    """A small stone moved along a direction until it stands just clear of what is there."""
    length = math.hypot(ux, uy)
    distance = 2.0
    while True:
        stone = small(kind, ux / length * distance, uy / length * distance, scale)
        if gap(silhouette(around), silhouette(stone)) >= GAP:
            return stone

        distance += 0.1


def drawing(kind, grade):
    cut = KINDS[kind][0]
    bottom = 9.0 if cut is None else max(y for x, y in cut)
    if grade == 1:
        return cradled(kind, 0.0, 0.0, 1.0)

    if grade == 2:
        main = cradled(kind, 0.0, 0.0, 0.86)
        return main + beside(kind, main, 1.0, 0.95, 0.42)

    if grade >= 4:
        return crowned(kind, grade)

    # Grade III: the large stone in a gold bezel over two small ones.
    main = bezel(kind, 1.0) + large(kind, 0.0, 0.0, 1.0)
    return main + beside(kind, main, -0.62, 1.0, 0.39) + beside(kind, main, 0.62, 1.0, 0.39)


def ray(angle, reach, half, color, outline=True):
    """Two opposite gold points of the setting: a thin diamond across the middle."""
    ux, uy = math.sin(angle), -math.cos(angle)
    points = [(ux * reach, uy * reach), (-uy * half, ux * half), (-ux * reach, -uy * reach), (uy * half, -ux * half)]
    return polygon(points, color, outline=outline)


def glint(kind, reach, thickness):
    """The light within the stone: a white four-point star."""
    return [stroke(-reach, 0.0, reach, 0.0, thickness, "#FFFFFF"),
            stroke(0.0, -reach, 0.0, reach, thickness, "#FFFFFF")]


# How a kind's points differ where its cut would hide them: their turn in turns of a circle and their reach.
SETTING = {"emerald": (0.125, 13.0), "turquoise": (0.0625, 13.5), "topaz": (0.0625, 13.5)}
PLAIN = (0.0, 14.5)
# The second colour of light, which only grade V has.
SECOND, SECOND_BAND = "#A5F3FC", "#67E8F9"
STUD = 2.6


def point(kind, i, reach, half, color, turn=0.0):
    """A pair of opposite points: gold spikes, or for the jade ring gold beads, which leave its hole open."""
    angle = (i / 8 + turn) * math.tau
    if KINDS[kind][0] is not None:
        return [ray(angle, reach, half, color, outline=False)]

    ux, uy = math.sin(angle), -math.cos(angle)
    beads = []
    for side in (1.0, -1.0):
        at = (ux * (reach - 2.0) * side, uy * (reach - 2.0) * side)
        bead = [(at[0] + x, at[1] + y) for x, y in oval(half * 0.62, half * 0.62, 8)]
        beads.append(polygon(bead, color, outline=True))

    return beads


def crowned(kind, grade):
    """Grades IV and V: one stone, as large as the box allows, in a gold setting with four points and a light within.
    V adds a second colour: a band round the stone, a stud on each point and a light of eight rays.
    Nothing of V reaches past the square of IV's box, so its stone is drawn no smaller."""
    turn, reach = SETTING.get(kind, PLAIN)
    rays = point(kind, 1, reach, 5.5, GOLD, turn) + point(kind, 3, reach, 5.5, GOLD, turn)

    # The light within takes the place of the large stone's one glint. A pearl keeps its half shell.
    stone = cradled(kind, 0.0, 0.0, 1.0)
    if KINDS[kind][0] is not None:
        stone = stone[:-1]

    four = rays + bezel(kind, 1.0) + stone + glint(kind, 4.6, 1.1)
    if grade == 4:
        return four

    # The icon is scaled by the long side of its box, so V may fill the square of that side and no more: a stud of the
    # second colour stands on each point, out in the corners that IV leaves empty.
    left, top, right, bottom = extent(four)
    half = max(right - left, bottom - top) / 2
    cx, cy = (left + right) / 2, (top + bottom) / 2

    light = glint(kind, 6.4, 1.4) + [stroke(-2.6, -2.6, 2.6, 2.6, 0.8, "#FFFFFF"), stroke(-2.6, 2.6, 2.6, -2.6, 0.8, "#FFFFFF")]
    # The jade ring has round beads on its points already: its V trades the four for eight studs round the ring.
    ring_stone = KINDS[kind][0] is None
    studs = []
    for i in range(8) if ring_stone else (1, 3, 5, 7):
        angle = (i / 8 + turn) * math.tau
        ux, uy = math.sin(angle), -math.cos(angle)
        out = half - STUD - 0.5 if ring_stone else (half - STUD - 0.5) / max(abs(ux), abs(uy))
        studs.append(polygon([(cx + ux * out + dx, cy + uy * out + dy) for dx, dy in oval(STUD, STUD, 8)], SECOND, outline=True))

    if ring_stone:
        rays = []

    return rays + bezel(kind, 1.0, SECOND_BAND) + studs + stone + light


def bezel(kind, scale, band=None):
    cut = KINDS[kind][0]
    if cut is None:
        around = [ring(0.0, 0.0, 9.6 * scale, 2.4 * scale + 1.8, OUTLINE), ring(0.0, 0.0, 9.6 * scale, 2.4 * scale, GOLD)]
        return around if band is None else around + [ring(0.0, 0.0, 9.1 * scale, 1.2 * scale, band)]

    return [polygon(placed(cut, 0.0, 0.0, scale, grow=1.22), GOLD, outline=True),
            polygon(placed(cut, 0.0, 0.0, scale, grow=1.12, dx=-0.5, dy=-0.5), band or GOLD_LIGHT)]


def main():
    items = json.loads((ROOT / "resources" / "config" / "items.json").read_text(encoding="utf-8"))
    ids = {item["code"]: item["id"] for item in find_items(items)}
    for kind, (_, base, *_) in KINDS.items():
        for grade in (1, 2, 3, 4, 5):
            name = f"{kind}_{grade}"
            document = {
                "schemaVersion": 1,
                "itemId": ids[name],
                "id": name,
                "displayName": f"{kind.capitalize()} {ROMAN[grade]}",
                "tier": min(2 + grade, 6),
                "categoryLabel": "Gem",
                "accentColor": base,
                "gripX": 0.0,
                "gripY": 0.0,
                "restAngleDeg": 0.0,
                "worldScale": 0.72,
                "palette": {},
                "heldVisible": False,
                "shapes": fitted(drawing(kind, grade)),
            }
            (ITEMS / f"{name}.cvg.json").write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")


def find_items(node):
    """Yields every object of the item file that has both a code and a number, whatever the file groups them by."""
    if isinstance(node, dict):
        if "code" in node and "id" in node:
            yield node
        for value in node.values():
            yield from find_items(value)
    elif isinstance(node, list):
        for value in node:
            yield from find_items(value)


if __name__ == "__main__":
    main()
