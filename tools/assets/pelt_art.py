#!/usr/bin/env python3
"""Draws the two spread skins from one source: `python3 -I tools/assets/pelt_art.py` from anywhere.

A hide is a skin pegged out flat, seen from above: a notched neck, four leg flaps, no face. What the beast was shows
at its edge: smoke tatters under a shade's pelt, a ridge of scutes down a lurker's hide. The script replaces the shapes
of resources/art/items/shade_pelt.cvg.json and lurker_hide.cvg.json and leaves every other field of the file as it is.
"""

import json
import pathlib
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

from art_shapes import fitted, polygon, stroke  # noqa: E402

ITEMS = HERE.parents[1] / "resources" / "art" / "items"


def mirrored(points):
    return [(-x, y) for x, y in reversed(points)]


def skin(base, light, shadow):
    """Neck, four legs and body, the joints painted over so that the skin is one piece."""
    fore = [(-4.0, -7.0), (-9.2, -8.8), (-9.8, -5.2), (-4.8, -2.0)]
    hind = [(-4.8, 2.2), (-9.6, 6.0), (-7.6, 9.2), (-3.4, 6.8)]
    neck = [(-3.6, -6.6), (-2.8, -9.8), (-0.3, -8.2), (-0.3, -6.6)]
    body = [(-4.4, -7.2), (4.4, -7.2), (5.4, -2.0), (5.4, 4.2), (3.8, 7.4), (-3.8, 7.4), (-5.4, 4.2), (-5.4, -2.0)]
    flaps = [polygon(side, base, outline=True) for part in (fore, hind, neck) for side in (part, mirrored(part))]
    joints = [polygon(side, base) for part in ([(-6.2, -6.4), (-3.0, -6.6), (-3.0, -2.6), (-5.6, -2.4)],
                                                 [(-6.0, 3.0), (-3.0, 2.8), (-3.0, 6.4), (-4.8, 6.4)])
              for side in (part, mirrored(part))]
    return [
        *flaps,
        polygon(body, base, outline=True),
        *joints,
        polygon([(-4.2, -6.4), (-0.6, -6.4), (-2.4, -2.4), (-3.6, 0.6), (-4.6, 3.6), (-4.2, -1.0)], light),
        polygon([(4.4, -5.6), (3.4, -1.0), (4.6, 4.0), (3.2, 6.6), (-2.2, 6.6), (2.2, 3.6)], shadow),
    ]


def shade_pelt():
    """A purple skin that has not stopped smoking."""
    base, light, shadow, wisp = "#6A46B0", "#9473D6", "#41287A", "#C4B5FD"
    tatters = [polygon(points, color, outline=True) for points, color in (
        ([(-4.0, 6.6), (-0.8, 6.6), (-3.6, 10.8)], base),
        ([(-0.6, 6.6), (2.0, 6.6), (0.4, 9.6)], shadow),
        ([(1.8, 6.6), (4.2, 6.6), (4.8, 10.4)], base),
    )]
    curls = [stroke(x, y, x2, y2, 1.2, "#9473D6", outline=True) for x, y, x2, y2 in (
        (6.6, -2.4, 8.6, -0.8), (8.6, -0.8, 7.8, 1.6), (-6.6, 0.0, -8.6, 1.4), (-8.6, 1.4, -8.0, 3.4))]
    smoke = [stroke(x, y, x2, y2, 0.9, wisp) for x, y, x2, y2 in (
        (-1.6, -3.6, -2.6, -1.8), (-2.6, -1.8, -1.4, 0.4), (1.8, -0.4, 0.8, 1.4), (0.8, 1.4, 2.0, 3.4))]
    return [*tatters, *curls, *skin(base, light, shadow), *smoke]


def lurker_hide():
    """An olive skin with a ridge of horny scutes down its back and a spine out of each flank."""
    base, light, shadow, horn, shine = "#748F3A", "#9DBB55", "#4B6127", "#3A4A1D", "#C7DE82"
    scutes = []
    for y, reach in ((-4.8, 2.4), (-0.6, 2.6), (3.6, 2.4)):
        scutes += [polygon([(0.0, y - reach), (reach, y + 0.4), (0.0, y + 1.6), (-reach, y + 0.4)], horn, outline=True),
                   polygon([(-0.1, y - reach + 0.8), (-0.1, y + 0.4), (-reach + 0.7, y + 0.3)], shine)]
    spines = [polygon(side, shadow, outline=True) for part in ([(-4.8, -2.8), (-10.0, 0.4), (-4.8, 1.8)],
                                                                [(-3.8, 6.6), (-2.4, 10.8), (-0.6, 6.8)])
              for side in (part, mirrored(part))]
    return [*spines, *skin(base, light, shadow), *scutes]


def main():
    for name, drawing in (("shade_pelt", shade_pelt), ("lurker_hide", lurker_hide)):
        file = ITEMS / f"{name}.cvg.json"
        document = json.loads(file.read_text(encoding="utf-8"))
        document["shapes"] = fitted(drawing())
        file.write_text(json.dumps(document, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
