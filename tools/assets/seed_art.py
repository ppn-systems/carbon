#!/usr/bin/env python3
"""Draws the six seed icons from one source: `python3 -I tools/assets/seed_art.py` from anywhere.

Every seed is the same tied cloth pouch, so that seed is told from produce at a glance; the emblem on its face says which
crop, and three seeds of that crop's own colour and shape spill at the lower right. The script replaces the shapes of
resources/art/items/<crop>_seed.cvg.json and leaves every other field of the file as it is.
"""

import json
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

from art_shapes import dot, fitted, oval, polygon, stroke  # noqa: E402

ITEMS = HERE.parents[1] / "resources" / "art" / "items"

CLOTH, CLOTH_LIGHT, CLOTH_SHADE, CLOTH_FOLD = "#C9A877", "#E6CD9F", "#8A6A4A", "#AC8A5E"
CORD = "#6B4226"
LEAF, LEAF_LIGHT = "#4D9A38", "#6CBF4B"

# The middle of the emblem on the face of the pouch.
FACE_X, FACE_Y = -2.0, 2.4


def pouch():
    """The sack, tied at the neck, lit from the upper left."""
    return [
        polygon([(-4.6, -4.4), (-6.6, -9.0), (-4.0, -9.8), (-1.6, -8.0), (-1.2, -4.4)], CLOTH, outline=True),
        polygon([(-2.6, -4.4), (-1.6, -8.0), (1.0, -9.8), (2.8, -8.4), (1.4, -4.4)], CLOTH_FOLD, outline=True),
        polygon([(-5.6, -4.6), (1.8, -4.6), (5.4, 0.0), (5.8, 5.6), (3.0, 9.0), (-7.0, 9.0), (-9.4, 5.6), (-9.0, 0.0)],
                CLOTH, outline=True),
        polygon([(5.2, 1.4), (5.4, 5.4), (2.8, 8.4), (2.2, 6.4), (3.4, 4.2)], CLOTH_SHADE),
        polygon([(2.8, 8.4), (-4.4, 8.4), (2.2, 6.4)], CLOTH_SHADE),
        polygon([(-5.4, -3.4), (-3.0, -3.4), (-6.8, 0.6), (-8.2, 0.2)], CLOTH_LIGHT),
        polygon([(-8.2, 0.2), (-6.8, 0.6), (-7.4, 5.0), (-8.6, 4.8)], CLOTH_LIGHT),
        stroke(-4.8, -4.9, 1.0, -4.9, 2.2, CORD, outline=True),
        stroke(1.2, -4.4, 2.4, -2.0, 1.1, CORD, outline=True),
    ]


def wheat():
    """An ear of wheat on its stalk."""
    gold, pale = "#F4C232", "#FDE68A"
    grains = [oval(FACE_X + side * 1.7, FACE_Y + y, 1.0, 1.9, gold, outline=True, turn=side * 36.0)
              for y in (1.2, -1.3) for side in (-1, 1)]
    return [stroke(FACE_X, FACE_Y + 4.6, FACE_X, FACE_Y - 1.0, 1.0, "#8A6414"), *grains,
            oval(FACE_X, FACE_Y - 3.2, 1.2, 2.0, gold, outline=True), dot(FACE_X - 0.4, FACE_Y - 3.8, 0.5, pale)]


def wheat_sprig():
    """A second ear, standing out of the neck."""
    gold = "#F4C232"
    return [stroke(2.2, -5.0, 4.8, -6.4, 1.0, "#8A6414", outline=True),
            oval(6.4, -7.4, 1.6, 2.8, gold, outline=True, turn=58.0),
            dot(5.9, -7.9, 0.6, "#FDE68A"),
            stroke(7.6, -8.4, 9.4, -9.6, 0.7, "#F4C232", outline=True),
            stroke(8.4, -6.8, 9.8, -6.6, 0.7, "#F4C232", outline=True)]


def wheat_spill():
    """Long gold grains, lying every which way."""
    return [oval(x, y, 1.0, 2.1, "#F4C232", outline=True, turn=turn)
            for x, y, turn in ((5.9, 7.9, 62.0), (8.2, 5.2, 18.0), (8.4, 8.3, -48.0))]


def carrot():
    """A carrot, its leaves up."""
    return [
        stroke(FACE_X, FACE_Y - 1.8, FACE_X - 2.4, FACE_Y - 4.2, 1.3, "#4D9A38", outline=True),
        stroke(FACE_X, FACE_Y - 1.8, FACE_X + 2.2, FACE_Y - 4.4, 1.3, "#6CBF4B", outline=True),
        polygon([(FACE_X - 2.3, FACE_Y - 1.8), (FACE_X + 2.3, FACE_Y - 1.8), (FACE_X - 0.2, FACE_Y + 5.0)], "#F07D1D",
                outline=True),
        polygon([(FACE_X - 1.5, FACE_Y - 1.2), (FACE_X - 0.2, FACE_Y - 1.2), (FACE_X - 0.6, FACE_Y + 1.8)], "#FFA94D"),
        stroke(FACE_X + 0.2, FACE_Y + 0.2, FACE_X + 1.4, FACE_Y + 0.2, 0.6, "#B45309"),
    ]


def carrot_sprig():
    """The feathered fronds of a carrot."""
    return [stroke(2.2, -5.4, x, y, 1.3, color, outline=True)
            for x, y, color in ((4.2, -9.6, LEAF), (8.4, -8.6, LEAF_LIGHT), (9.4, -4.0, LEAF))]


def carrot_spill():
    """Thin brown slivers."""
    return [stroke(x, y, x + dx, y + dy, 1.2, "#B98A52", outline=True)
            for x, y, dx, dy in ((4.8, 8.8, 2.0, -0.9), (7.6, 4.6, 1.3, 1.8), (8.2, 8.2, 0.9, 1.0))]


def potato():
    """A potato with its eyes."""
    return [
        oval(FACE_X, FACE_Y + 0.4, 4.2, 3.3, "#B07A43", outline=True, turn=-18.0),
        oval(FACE_X - 1.3, FACE_Y - 0.8, 1.8, 1.1, "#D4A268", turn=-18.0),
        dot(FACE_X - 1.6, FACE_Y + 1.4, 0.7, "#5A3A1C"),
        dot(FACE_X + 1.0, FACE_Y - 0.6, 0.7, "#5A3A1C"),
        dot(FACE_X + 2.2, FACE_Y + 1.2, 0.6, "#5A3A1C"),
    ]


def potato_sprig():
    """A pale shoot with two round leaves."""
    return [stroke(2.4, -5.0, 5.2, -6.6, 1.1, "#B7D77A", outline=True),
            oval(5.4, -8.6, 1.5, 1.4, LEAF_LIGHT, outline=True),
            oval(7.6, -6.0, 1.8, 1.5, LEAF, outline=True)]


def potato_spill():
    """Cut pieces of a tuber, each with an eye to sprout from."""
    pieces = [
        polygon([(3.6, 6.8), (6.4, 5.6), (7.8, 7.8), (6.4, 9.3), (4.2, 9.0)], "#E3C27E", outline=True),
        polygon([(6.6, 2.0), (9.4, 3.0), (9.2, 6.0), (6.9, 5.2)], "#E3C27E", outline=True),
    ]
    return [*pieces, dot(5.7, 7.4, 0.7, "#7A4A20"), dot(8.2, 4.0, 0.7, "#7A4A20")]


def tomato():
    """A tomato with its green star."""
    return [
        oval(FACE_X, FACE_Y + 0.8, 3.9, 3.5, "#DC2F2A", outline=True),
        oval(FACE_X - 1.5, FACE_Y - 0.4, 1.2, 1.0, "#FF7A6B"),
        polygon([(FACE_X - 3.0, FACE_Y - 2.9), (FACE_X, FACE_Y - 2.4), (FACE_X - 1.4, FACE_Y - 0.8)], "#4D9A38"),
        polygon([(FACE_X + 3.0, FACE_Y - 2.9), (FACE_X, FACE_Y - 2.4), (FACE_X + 1.4, FACE_Y - 0.8)], "#4D9A38"),
        stroke(FACE_X, FACE_Y - 2.4, FACE_X + 0.4, FACE_Y - 4.2, 1.1, "#3F7D2C", outline=True),
    ]


def tomato_sprig():
    """Two broad leaves of the vine."""
    return [stroke(2.2, -5.2, 4.6, -6.0, 1.0, LEAF, outline=True),
            polygon([(3.4, -6.0), (3.8, -9.2), (5.6, -10.0), (6.6, -7.8), (5.4, -6.2)], LEAF_LIGHT, outline=True),
            polygon([(4.8, -5.4), (7.6, -7.0), (9.8, -5.8), (8.6, -3.6), (6.2, -3.4)], LEAF, outline=True),
            stroke(5.6, -4.8, 8.4, -5.4, 0.5, LEAF_LIGHT)]


def tomato_spill():
    """Small round yellow seeds."""
    return [oval(x, y, 1.25, 1.25, "#F5D67A", outline=True) for x, y in ((4.8, 8.5), (8.4, 6.0), (8.0, 8.8))]


def pumpkin():
    """A ribbed pumpkin."""
    return [
        stroke(FACE_X, FACE_Y - 1.8, FACE_X + 1.2, FACE_Y - 3.8, 1.4, "#3F7D2C", outline=True),
        oval(FACE_X - 2.0, FACE_Y + 0.8, 2.4, 3.0, "#EA7A1E", outline=True),
        oval(FACE_X + 2.0, FACE_Y + 0.8, 2.4, 3.0, "#C9600F", outline=True),
        oval(FACE_X, FACE_Y + 1.0, 2.2, 3.4, "#F68B26", outline=True),
        oval(FACE_X - 0.7, FACE_Y - 0.4, 0.7, 1.2, "#FDB45C"),
    ]


def pumpkin_sprig():
    """A broad leaf and the curl of a tendril."""
    return [polygon([(2.4, -5.2), (3.0, -8.8), (5.8, -9.8), (8.2, -8.0), (7.0, -5.4), (4.6, -4.4)], LEAF, outline=True),
            polygon([(3.6, -8.2), (5.6, -9.0), (6.8, -8.2), (4.6, -6.4)], LEAF_LIGHT),
            stroke(6.6, -4.6, 8.8, -4.2, 0.8, LEAF_LIGHT, outline=True),
            stroke(8.8, -4.2, 9.0, -6.2, 0.8, LEAF_LIGHT, outline=True)]


def pumpkin_spill():
    """Flat cream seeds, pointed at one end."""
    shapes = []
    for cx, cy, ux, uy in ((5.6, 8.0, 1.0, -0.35), (8.2, 4.6, 0.15, 1.0), (8.0, 8.4, -0.7, -0.7)):
        length = (ux * ux + uy * uy) ** 0.5
        ux, uy = ux / length, uy / length
        outline = ((2.6, 0.0), (0.7, 1.5), (-1.1, 1.4), (-1.9, 0.0), (-1.1, -1.4), (0.7, -1.5))
        shapes.append(polygon([(cx + ux * a - uy * b, cy + uy * a + ux * b) for a, b in outline], "#F6E7BB", outline=True))
    return shapes


def moonflower():
    """The pale blossom of a moonflower."""
    petals = [(0.0, -2.6, 0.0), (2.5, -0.8, 72.0), (1.5, 2.1, 144.0), (-1.5, 2.1, 216.0), (-2.5, -0.8, 288.0)]
    return [*[oval(FACE_X + x, FACE_Y + 0.6 + y, 1.5, 2.1, "#EDE9FE", outline=True, turn=turn) for x, y, turn in petals],
            oval(FACE_X, FACE_Y + 0.6, 1.5, 1.5, "#FACC15")]


def moonflower_sprig():
    """A bud still shut, on a climbing stem."""
    return [stroke(2.2, -5.2, 4.2, -8.4, 0.9, LEAF, outline=True),
            stroke(4.2, -8.4, 6.8, -7.8, 0.9, LEAF, outline=True),
            polygon([(5.8, -7.4), (7.4, -9.0), (9.4, -6.2), (8.8, -3.2), (6.8, -5.0)], "#EDE9FE", outline=True),
            polygon([(7.4, -7.4), (8.8, -5.8), (8.6, -4.0), (7.6, -5.4)], "#B4A7F0")]


def moonflower_spill():
    """Dark blue seeds with a pale fleck, curved like little moons."""
    shapes = []
    for x, y, turn in ((5.4, 8.4, 40.0), (8.3, 5.6, -30.0), (8.3, 8.7, 0.0)):
        shapes.append(oval(x, y, 1.7, 1.2, "#4F46A5", outline=True, turn=turn))
    return [*shapes, dot(5.0, 8.1, 0.5, "#C7D2FE"), dot(7.9, 5.3, 0.5, "#C7D2FE")]


# The emblem on the face, what grows out of the neck (so that black alone tells them apart) and the seeds that spill.
CROPS = {
    "wheat": (wheat, wheat_sprig, wheat_spill),
    "carrot": (carrot, carrot_sprig, carrot_spill),
    "potato": (potato, potato_sprig, potato_spill),
    "tomato": (tomato, tomato_sprig, tomato_spill),
    "pumpkin": (pumpkin, pumpkin_sprig, pumpkin_spill),
    "moonflower": (moonflower, moonflower_sprig, moonflower_spill),
}


def main():
    for crop, (emblem, sprig, spill) in CROPS.items():
        file = ITEMS / f"{crop}_seed.cvg.json"
        document = json.loads(file.read_text(encoding="utf-8"))
        document["shapes"] = fitted(pouch() + emblem() + sprig() + spill())
        file.write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
