"""The shapes of an item's art, as the .cvg.json files spell them; what the art scripts beside this file share."""

import math

OUTLINE = "#0F172A"

# The long side of an icon, inside the [-10..10] box.
FILL = 18.6


def number(value):
    return round(value + 0.0, 2)


def polygon(points, color, outline=False):
    """A convex polygon of three to twelve corners."""
    shape = {"kind": "polygon", "bone": "root", "facing": "any", "points": [[number(x), number(y)] for x, y in points], "color": color}
    if outline:
        shape.update(outlineColor=OUTLINE, outlineThickness=1.0)
    return shape


def dot(x, y, radius, color):
    return {"kind": "ellipse", "bone": "root", "facing": "any", "x": number(x), "y": number(y), "rx": number(radius),
            "ry": number(radius), "color": color}


def oval(x, y, rx, ry, color, outline=False, turn=0.0):
    shape = {"kind": "ellipse", "bone": "root", "facing": "any", "x": number(x), "y": number(y), "rx": number(rx),
             "ry": number(ry), "color": color}
    if turn:
        shape.update(rotDeg=number(turn))
    if outline:
        shape.update(outlineColor=OUTLINE, outlineThickness=1.0)
    return shape


def stroke(x, y, x2, y2, thickness, color, outline=False):
    shape = {"kind": "capsule", "bone": "root", "facing": "any", "x": number(x), "y": number(y), "x2": number(x2), "y2": number(y2),
             "thickness": number(thickness), "color": color}
    if outline:
        shape.update(outlineColor=OUTLINE, outlineThickness=1.0)
    return shape


def ring(x, y, radius, thickness, color):
    return {"kind": "ring", "bone": "root", "facing": "any", "x": number(x), "y": number(y), "rx": number(radius),
            "ry": number(radius), "thickness": number(thickness), "color": color}


def extent(shapes):
    """The box of the fill, as ItemArtShapeTests measures it: left, top, right, bottom."""
    xs, ys = [], []
    for shape in shapes:
        if shape["kind"] == "polygon":
            xs += [x for x, _ in shape["points"]]
            ys += [y for _, y in shape["points"]]
        elif shape["kind"] == "capsule":
            half = shape["thickness"] / 2
            xs += [shape["x"] - half, shape["x"] + half, shape["x2"] - half, shape["x2"] + half]
            ys += [shape["y"] - half, shape["y"] + half, shape["y2"] - half, shape["y2"] + half]
        else:
            turn = math.radians(shape.get("rotDeg", 0.0))
            grow = shape["thickness"] / 2 if shape["kind"] == "ring" else 0.0
            rx, ry = shape["rx"] + grow, shape["ry"] + grow
            half_x = math.hypot(rx * math.cos(turn), ry * math.sin(turn))
            half_y = math.hypot(rx * math.sin(turn), ry * math.cos(turn))
            xs += [shape["x"] - half_x, shape["x"] + half_x]
            ys += [shape["y"] - half_y, shape["y"] + half_y]
    return min(xs), min(ys), max(xs), max(ys)


def fitted(shapes):
    """Centres the drawing and makes its long side the same for every icon."""
    left, top, right, bottom = extent(shapes)
    scale = FILL / max(right - left, bottom - top)
    ox, oy = (left + right) / 2, (top + bottom) / 2
    for shape in shapes:
        if "points" in shape:
            shape["points"] = [[number((x - ox) * scale), number((y - oy) * scale)] for x, y in shape["points"]]
        for key, origin in (("x", ox), ("x2", ox), ("y", oy), ("y2", oy)):
            if key in shape:
                shape[key] = number((shape[key] - origin) * scale)
        for key in ("rx", "ry", "thickness"):
            if key in shape:
                shape[key] = number(shape[key] * scale)
    return shapes
