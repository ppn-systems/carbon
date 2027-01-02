#!/usr/bin/env python3
"""Draws the land below from one source: `python3 -I tools/assets/underworld_art.py` from anywhere.

ADR-227: four regions under the mines and the way down and up. The script writes their biomes
(resources/art/biomes), their twenty props (resources/art/props) and the two structures
(resources/art/structures). catalog.cvg.json is edited by hand.

A prop stands on the origin, y up is negative, one unit is one world pixel (the hero is about 35 tall).
"""

import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))

from underworld import biomes, props_crystal, props_fire, props_glowcap, props_shore, structures  # noqa: E402

ROOT = pathlib.Path(__file__).resolve().parents[2]

if __name__ == "__main__":
    biomes.write(ROOT / "resources" / "art" / "biomes")
    for region in (props_glowcap, props_shore, props_crystal, props_fire):
        region.write(ROOT / "resources" / "art" / "props")
    structures.write(ROOT / "resources" / "art" / "structures")
