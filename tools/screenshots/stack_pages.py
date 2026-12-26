#!/usr/bin/env python3
"""Stacks the pages a sheet saved as <name>_1.png, <name>_2.png, ... into <out>/<name>.png.

A page whose name ends in _ink is inverted: black figures and zones on white.

    python3 -I tools/screenshots/stack_pages.py <pages_dir> <out_dir> <name>...
"""
import os
import sys

from PIL import Image, ImageOps


def stack(pages_dir, out_dir, name):
    pages = []
    number = 1
    while os.path.exists(os.path.join(pages_dir, f"{name}_{number}.png")):
        pages.append(Image.open(os.path.join(pages_dir, f"{name}_{number}.png")).convert("RGB"))
        number += 1

    if not pages:
        sys.exit(f"no pages of {name} in {pages_dir}")

    sheet = Image.new("RGB", (pages[0].width, sum(page.height for page in pages)))
    top = 0
    for page in pages:
        sheet.paste(page, (0, top))
        top += page.height

    if name.endswith("_ink"):
        sheet = ImageOps.invert(sheet)

    sheet.save(os.path.join(out_dir, f"{name}.png"), optimize=True)
    for page_number in range(1, len(pages) + 1):
        os.remove(os.path.join(pages_dir, f"{name}_{page_number}.png"))


if __name__ == "__main__":
    if len(sys.argv) < 4:
        sys.exit(__doc__)

    os.makedirs(sys.argv[2], exist_ok=True)
    for sheet_name in sys.argv[3:]:
        stack(sys.argv[1], sys.argv[2], sheet_name)
