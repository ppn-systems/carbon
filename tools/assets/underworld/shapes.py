"""Shapes of prop and structure art in design units. Every polygon here is convex and has 3 to 12 corners."""

import json
import math
import random


def n(value):
    return round(value + 0.0, 2)


def _edge(shape, outline, thickness):
    if outline:
        shape.update(outlineColor=outline, outlineThickness=thickness)
    return shape


def poly(points, color, outline=None, thickness=1.0):
    return _edge({"kind": "polygon", "points": [[n(x), n(y)] for x, y in points], "color": color, "shade": 0},
                 outline, thickness)


def oval(x, y, rx, ry, color, outline=None, thickness=1.0, turn=0.0):
    shape = {"kind": "ellipse", "x": n(x), "y": n(y), "rx": n(rx), "ry": n(ry), "color": color, "shade": 0}
    if turn:
        shape["rotDeg"] = n(turn)
    return _edge(shape, outline, thickness)


def dot(x, y, r, color):
    return oval(x, y, r, r, color)


def capsule(x, y, x2, y2, width, color, outline=None, thickness=1.0):
    return _edge({"kind": "capsule", "x": n(x), "y": n(y), "x2": n(x2), "y2": n(y2), "thickness": n(width),
                  "color": color, "shade": 0}, outline, thickness)


def line(x, y, x2, y2, width, color):
    return {"kind": "line", "x": n(x), "y": n(y), "x2": n(x2), "y2": n(y2), "thickness": n(width), "color": color,
            "shade": 0}


def path(points, width, color):
    """A bent line through the points."""
    return [line(*a, *b, width, color) for a, b in zip(points, points[1:])]


def limb(points, widths, color, outline=None, edge=1.1):
    """A tapering branch through the points: one capsule a step, all outlines under all fills."""
    steps = list(zip(points, points[1:], widths))
    under = [capsule(*a, *b, w + 2 * edge, outline) for a, b, w in steps] if outline else []
    return under + [capsule(*a, *b, w, color) for a, b, w in steps]


def taper(x, y, x2, y2, w, w2, color):
    """One tapering piece of a branch: four corners."""
    length = math.hypot(x2 - x, y2 - y)
    nx, ny = -(y2 - y) / length, (x2 - x) / length
    return poly([(x + nx * w / 2, y + ny * w / 2), (x2 + nx * w2 / 2, y2 + ny * w2 / 2),
                 (x2 - nx * w2 / 2, y2 - ny * w2 / 2), (x - nx * w / 2, y - ny * w / 2)], color)


def gnarl(points, widths, color, outline, edge=1.2):
    """A crooked branch that thins from the first width to the last, knotted at each bend."""
    def pass_(grow, tint):
        out = []
        for (a, b, w, w2) in zip(points, points[1:], widths, widths[1:]):
            out.append(taper(*a, *b, w + grow, w2 + grow, tint))
        out += [dot(x, y, (w + grow) / 2, tint) for (x, y), w in zip(points, widths)]
        return out

    return pass_(2 * edge, outline) + pass_(0, color)


def dome(cx, cy, rx, up, down, color, outline=None, thickness=1.0, tilt=0.0, corners=12):
    """A cap: an oval that rises `up` above its brim line and hangs `down` below it."""
    points = []
    for i in range(corners):
        a = math.pi + i * math.tau / corners
        s = math.sin(a)
        x = rx * math.cos(a)
        y = s * (up if s < 0 else down)
        points.append((cx + x * math.cos(tilt) - y * math.sin(tilt), cy + x * math.sin(tilt) + y * math.cos(tilt)))
    return poly(points, color, outline, thickness)


def blob(cx, cy, rx, ry, jitter, color, outline=None, thickness=1.0):
    """A lumpy oval: corners pulled in by the given shares, which stays convex for shares under 0.06."""
    points = []
    for i, share in enumerate(jitter):
        a = i * math.tau / len(jitter)
        points.append((cx + rx * (1 - share) * math.cos(a), cy + ry * (1 - share) * math.sin(a)))
    return poly(points, color, outline, thickness)


LUMPY = [0.0, 0.04, 0.01, 0.05, 0.0, 0.03, 0.05, 0.01, 0.04, 0.0]


def wander(points, seed, sway=1.6):
    """The line through the points, broken into short uneven steps: a crack or a root that found its own way."""
    rng = random.Random(seed)
    out = [points[0]]
    for (x, y), (x2, y2) in zip(points, points[1:]):
        length = math.hypot(x2 - x, y2 - y)
        nx, ny = -(y2 - y) / length, (x2 - x) / length
        for t in (0.3 + rng.random() * 0.15, 0.65 + rng.random() * 0.15):
            off = (rng.random() - 0.5) * 2 * sway
            out.append((x + (x2 - x) * t + nx * off, y + (y2 - y) * t + ny * off))
        out.append((x2, y2))
    return out


def shadow(x, y, rx, ry, alpha="45"):
    return oval(x, y, rx, ry, "#000000" + alpha)


def mirrored(shapes, dx=0.0):
    """The same drawing seen the other way round."""
    out = []
    for shape in shapes:
        s = dict(shape)
        if "points" in s:
            s["points"] = [[n(-x + dx), y] for x, y in s["points"]][::-1]
        for key in ("x", "x2"):
            if key in s:
                s[key] = n(-s[key] + dx)
        if "rotDeg" in s:
            s["rotDeg"] = -s["rotDeg"]
        out.append(s)
    return out


def _compact(value):
    return json.dumps(value, separators=(", ", ": "))


def dump(path_, document):
    """Writes a blueprint with one shape a line."""
    def block(value, depth):
        pad = "  " * depth
        flat = _compact(value)
        if isinstance(value, dict) and "kind" in value or len(flat) + len(pad) <= 100:
            return flat
        if isinstance(value, dict):
            body = [f'{pad}  {_compact(k)}: {block(v, depth + 1)}' for k, v in value.items()]
            return "{\n" + ",\n".join(body) + f"\n{pad}}}"
        if isinstance(value, list):
            return "[\n" + ",\n".join(f"{pad}  {block(v, depth + 1)}" for v in value) + f"\n{pad}]"
        return flat

    path_.write_text(block(document, 0) + "\n", encoding="utf-8")


def prop(folder, kind, ident, name, ground, palettes, radius, light=None, forms=(), remnant=(), mirror=True):
    document = {
        "schemaVersion": 2, "propType": kind, "id": ident, "displayName": name, "designRadius": radius,
        "hasCanopy": False, "allowMirror": mirror, "isWoody": False, "isIcy": False, "rareLastVariantChance": 0.12,
        "light": light, "paletteVariants": palettes, "groundShapes": ground,
    }
    if forms:
        document["groundVariants"] = list(forms)
    document["canopyShapes"] = []
    document["remnantShapes"] = list(remnant)
    dump(folder / f"{ident}.cvg.json", document)


def glow(y, radius, color, intensity, x=0):
    return {"offsetX": x, "offsetY": y, "radius": radius, "color": color, "intensity": intensity, "rareOnly": False}
