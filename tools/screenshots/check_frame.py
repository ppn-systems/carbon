#!/usr/bin/env python3
"""Fail on a captured frame that shows no drawn game.

    python3 -I check_frame.py <capture.png>...
    python3 -I check_frame.py --self-test

A frame is blank when one colour covers more than 98% of it. No pixel is compared with a reference image.
"""

import sys

from PIL import Image

SIZE = (1280, 720)
MAX_SHARE = 0.98


def dominant_share(image):
    rgb = image.convert("RGB")
    pixels = rgb.size[0] * rgb.size[1]
    return max(count for count, _ in rgb.getcolors(maxcolors=pixels)) / pixels


def problem(image, size=SIZE):
    if image.size != size:
        return f"size {image.size[0]}x{image.size[1]}, expected {size[0]}x{size[1]}"
    share = dominant_share(image)
    if share > MAX_SHARE:
        return f"blank: one colour covers {share:.1%} of the pixels"
    return None


def self_test():
    def frame(drawn_rows):
        image = Image.new("RGB", (100, 100), (0, 0, 0))
        for y in range(drawn_rows):
            for x in range(100):
                image.putpixel((x, y), (x, y, 200))
        return image

    assert problem(frame(0), (100, 100)).startswith("blank")
    assert problem(frame(1), (100, 100)).startswith("blank"), "99% of one colour is blank"
    assert problem(frame(2), (100, 100)) is None, "98% of one colour is not above the limit"
    assert problem(frame(50)).startswith("size")
    print("check_frame: self-test OK")


def main(argv):
    if argv == ["--self-test"]:
        self_test()
        return
    if not argv:
        sys.exit(__doc__)
    failed = False
    for path in argv:
        with Image.open(path) as image:
            found = problem(image)
            print(f"check_frame: {path}: {found or f'OK, dominant colour {dominant_share(image):.1%}'}")
        failed = failed or found is not None
    if failed:
        sys.exit(1)


main(sys.argv[1:])
