#!/usr/bin/env python3
"""Draws the bag icons from one source: `python3 -I tools/assets/bag_art.py` from anywhere.

A tower bag is richer the higher its floors: a patch, a tassel, a gold band, coins, wings of ribbon and a
clasp, a crown. A gem bag stands open, with as many stones at its mouth as its grade. The script writes
resources/art/items/<code>.cvg.json. The item ids come from resources/config/items.json; catalog.cvg.json is
edited by hand.
"""

import json
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))

from art_shapes import dot, fitted, oval, polygon, stroke  # noqa: E402

ROOT = pathlib.Path(__file__).resolve().parents[2]
ITEMS = ROOT / "resources" / "art" / "items"
GOLD, GOLD_LIGHT, GOLD_SHADE = "#F59E0B", "#FDE68A", "#B45309"
WHITE = "#FFFFFF"

# (cloth, light, shadow, cord), one for each height of the tower.
TOWER = [
    ("#A16207", "#CA8A04", "#713F12", "#E7D3A8"),
    ("#15803D", "#22C55E", "#14532D", "#FDE68A"),
    ("#1D4ED8", "#3B82F6", "#1E3A8A", "#FBBF24"),
    ("#7E22CE", "#A855F7", "#581C87", "#FBBF24"),
    ("#BE123C", "#F43F5E", "#881337", "#FDE68A"),
    ("#312E81", "#4F46E5", "#1E1B4B", "#FDE68A"),
]

GEM_BAGS = [("#0E7490", "#22D3EE", "#155E75"), ("#6D28D9", "#A78BFA", "#4C1D95"), ("#9F1239", "#FB7185", "#4C0519")]
STONES = [("#DC2626", "#FCA5A5"), ("#16A34A", "#BBF7D0"), ("#2563EB", "#BFDBFE")]


def sack(cloth, light, shadow, cord, width):
    """A tied sack: the belly, its shade and shine, the gathered neck with its ruffle, and the cord."""
    w = width
    belly = [(-3.0, -3.0), (3.0, -3.0), (6.6 * w, -0.4), (8.4 * w, 3.4), (7.4 * w, 7.2), (4.0 * w, 9.0),
             (-4.0 * w, 9.0), (-7.4 * w, 7.2), (-8.4 * w, 3.4), (-6.6 * w, -0.4)]
    return [
        polygon([(-3.2, -4.0), (-5.6, -8.6), (-1.6, -7.0), (0.0, -4.0)], light, outline=True),
        polygon([(0.0, -4.0), (1.6, -7.0), (5.6, -8.6), (3.2, -4.0)], light, outline=True),
        polygon([(-2.4, -4.2), (-1.6, -7.0), (0.0, -9.0), (1.6, -7.0), (2.4, -4.2)], cloth, outline=True),
        polygon(belly, cloth, outline=True),
        oval(1.4 * w, 5.6, 5.8 * w, 2.7, shadow),
        oval(-4.0 * w, 2.0, 1.5, 2.9, light, turn=28.0),
        stroke(-3.4, -3.4, 3.4, -3.4, 2.0, cord, outline=True),
    ]


def tassel(x, y, cord):
    return [stroke(x * 0.45, -3.4, x, y, 0.9, cord, outline=True),
            polygon([(x - 0.2, y - 0.6), (x + 1.4, y + 3.0), (x - 1.4, y + 3.0)], cord, outline=True)]


def coin(x, y, radius):
    return [oval(x, y, radius, radius, GOLD, outline=True), oval(x, y, radius * 0.5, radius * 0.5, GOLD_LIGHT)]


def sparkle(x, y, reach):
    return [polygon([(x, y - reach), (x + reach * 0.3, y), (x, y + reach), (x - reach * 0.3, y)], WHITE),
            polygon([(x - reach, y), (x, y - reach * 0.3), (x + reach, y), (x, y + reach * 0.3)], WHITE)]


def gem(x, y, size, colour, light):
    return [polygon([(x - size, y - size * 0.3), (x - size * 0.5, y - size), (x + size * 0.5, y - size),
                     (x + size, y - size * 0.3), (x, y + size)], colour, outline=True),
            polygon([(x - size * 0.5, y - size * 0.6), (x + size * 0.1, y - size * 0.6), (x - size * 0.2, y + size * 0.1)], light)]


def tower(grade):
    cloth, light, shadow, cord = TOWER[grade - 1]
    width = [0.82, 0.92, 1.0, 1.04, 1.06, 1.1][grade - 1]
    back = []
    if grade >= 5:
        # Wings of ribbon behind the neck.
        # One broad wing a side, wide enough to keep its colour inside the outline.
        for side in (-1, 1):
            back.append(polygon([(side * 2.0, -1.0), (side * 3.0, -5.6), (side * 11.6, -10.0), (side * 11.0, -3.6)],
                                GOLD if grade == 6 else cord, outline=True))
    shapes = back + sack(cloth, light, shadow, cord, width)

    if grade == 1:
        shapes += [polygon([(1.2, 0.8), (5.0, 1.2), (4.6, 4.8), (0.8, 4.4)], light, outline=True),
                   stroke(1.8, 2.8, 4.0, 2.9, 0.5, cord)]
    if grade == 2:
        shapes += tassel(8.6, 1.0, cord)
        shapes.append(polygon([(0.0, 0.6), (2.4, 3.2), (0.0, 5.8), (-2.4, 3.2)], cord, outline=True))
    if grade >= 3:
        shapes.append(stroke(-7.0 * width, 2.8, 7.0 * width, 2.8, 2.0, GOLD, outline=True))
    if grade == 3:
        shapes += tassel(-9.4, 0.4, cord) + tassel(9.4, 0.4, cord)
        shapes.append(oval(0.0, 2.8, 2.2, 2.2, GOLD_LIGHT, outline=True))
    if grade == 4:
        shapes += coin(-8.0, 7.6, 2.8) + coin(8.6, 8.0, 2.4)
        shapes += gem(0.0, 2.8, 2.6, "#22D3EE", "#CFFAFE")
    if grade >= 5:
        shapes += coin(-8.6, 7.8, 2.8) + coin(8.6, 7.8, 2.8)
        shapes += gem(0.0, 3.0, 3.2, "#22D3EE" if grade == 5 else "#F43F5E", "#CFFAFE" if grade == 5 else "#FECDD3")
    if grade == 5:
        shapes += sparkle(-8.0, 0.0, 1.8)
    if grade == 6:
        for x, high in ((-3.8, -15.6), (0.0, -17.4), (3.8, -15.6)):
            shapes.append(polygon([(x - 2.6, -11.0), (x, high), (x + 2.6, -11.0)], GOLD, outline=True))
        shapes.append(polygon([(-6.4, -11.8), (6.4, -11.8), (5.8, -8.8), (-5.8, -8.8)], GOLD_LIGHT, outline=True))
        shapes.append(dot(0.0, -10.3, 1.1, "#F43F5E"))
    return shapes


def gem_bag(grade):
    cloth, light, shadow = GEM_BAGS[grade - 1]
    wide = [0.86, 0.96, 1.06][grade - 1]
    belly = [(-6.6 * wide, -1.0), (6.6 * wide, -1.0), (9.0 * wide, 3.6), (7.6 * wide, 7.6), (4.0 * wide, 9.2),
             (-4.0 * wide, 9.2), (-7.6 * wide, 7.6), (-9.0 * wide, 3.6)]
    mouth = [oval(0.0, -1.2, 7.4 * wide, 2.4, shadow, outline=True)]
    places = {1: [(0.0, -4.4, 4.4)], 2: [(-3.4, -3.8, 3.6), (3.4, -4.4, 3.9)],
              3: [(-4.8, -3.2, 3.2), (4.8, -3.2, 3.2), (0.0, -5.8, 4.0)]}[grade]
    stones = []
    for (x, y, size), (colour, shine) in zip(places, STONES):
        stones += gem(x, y, size, colour, shine)
    shapes = mouth + stones + [
        polygon(belly, cloth, outline=True),
        oval(1.4, 6.0, 5.8 * wide, 2.6, shadow),
        oval(-4.8 * wide, 2.8, 1.4, 2.8, light, turn=28.0),
        stroke(-7.2 * wide, -0.6, 7.2 * wide, -0.6, 1.8, GOLD if grade > 1 else "#E7D3A8", outline=True),
    ]
    if grade >= 2:
        shapes += [stroke(6.0, 0.4, 9.6, 5.6, 0.9, GOLD, outline=True)] + coin(9.6, 6.8, 1.8)
    if grade == 3:
        shapes += sparkle(-8.6, -6.6, 2.2) + sparkle(8.4, -8.0, 1.6)
    return shapes


def main():
    ids = {item["code"]: item for item in json.loads((ROOT / "resources/config/items.json").read_text())["items"]}
    bags = [(f"tower_bag_{g}", tower(g), TOWER[g - 1][1], min(5, g)) for g in range(1, 7)]
    bags += [(f"gem_bag_{g}", gem_bag(g), GEM_BAGS[g - 1][1], g + 2) for g in range(1, 4)]
    numerals = ["I", "II", "III", "IV", "V", "VI"]
    for code, shapes, accent, tier in bags:
        grade = int(code[-1])
        name = ("Tower bag " if code.startswith("tower") else "Gem bag ") + numerals[grade - 1]
        art = {"schemaVersion": 1, "itemId": ids[code]["id"], "id": code, "displayName": name, "tier": tier,
               "categoryLabel": "Consumable", "accentColor": accent, "gripX": 0.0, "gripY": 0.0, "restAngleDeg": 0.0,
               "worldScale": 0.72, "palette": {}, "heldVisible": False, "shapes": fitted(shapes)}
        (ITEMS / f"{code}.cvg.json").write_text(json.dumps(art, indent=2) + "\n")


if __name__ == "__main__":
    main()
