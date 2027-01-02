"""The shapes and clips of a monster rig, as the .cvg.json files spell them; what the beast scripts beside this file share.

A rig has three drawings: `front` (facing south), `side` (facing east; the west is its mirror) and `back` (north).
Screen coordinates: the foot is at (0, 0), up is negative, the light comes from the upper left. In a clip a positive
`rot` turns clockwise on the screen, so a hanging limb swings towards -x.
"""

import json
import math
import pathlib

MONSTERS = pathlib.Path(__file__).resolve().parents[2] / "resources" / "art" / "monsters"

# The bone of the same limb on the other side of a front or back view.
OTHER = {"armFront": "armBack", "armBack": "armFront", "legLeft": "legRight", "legRight": "legLeft"}


def n(value):
    return round(value + 0.0, 2)


def centre(points):
    return (sum(p[0] for p in points) / len(points), sum(p[1] for p in points) / len(points))


def hull(points):
    """The convex outline of `points`."""
    ordered = sorted(set(points))

    def half(run):
        out = []
        for p in run:
            while len(out) >= 2 and ((out[-1][0] - out[-2][0]) * (p[1] - out[-2][1])
                                     - (out[-1][1] - out[-2][1]) * (p[0] - out[-2][0])) <= 0:
                out.pop()
            out.append(p)
        return out[:-1]

    return half(ordered) + half(reversed(ordered))


def convex(points):
    sign = 0
    for i in range(len(points)):
        (ax, ay), (bx, by), (cx, cy) = points[i - 2], points[i - 1], points[i]
        turn = (bx - ax) * (cy - by) - (by - ay) * (cx - bx)
        if abs(turn) > 1e-6:
            if sign and (turn > 0) != (sign > 0):
                return False
            sign = 1 if turn > 0 else -1
    return True


def clipped(points, nx, ny, limit):
    """The part of a convex polygon where x*nx + y*ny <= limit."""
    out = []
    for i in range(len(points)):
        a, b = points[i - 1], points[i]
        da = a[0] * nx + a[1] * ny - limit
        db = b[0] * nx + b[1] * ny - limit
        if (da <= 0) != (db <= 0):
            t = da / (da - db)
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
        if db <= 0:
            out.append(b)
    return out


def part(points, nx, ny, share):
    """The `share` of the polygon that lies furthest against the direction (nx, ny)."""
    reach = [p[0] * nx + p[1] * ny for p in points]
    return clipped(points, nx, ny, min(reach) + (max(reach) - min(reach)) * share)


def shrunk(points, by):
    cx, cy = centre(points)
    out = []
    for x, y in points:
        d = math.hypot(x - cx, y - cy)
        k = max(0.0, d - by) / d if d else 0.0
        out.append((cx + (x - cx) * k, cy + (y - cy) * k))
    return out


def mirrored(points):
    return [(-x, y) for x, y in reversed(points)]


def arc(cx, cy, rx, ry, start, end, steps):
    """Points of an ellipse from `start` to `end` degrees (0 is east, 90 is down)."""
    return [(cx + rx * math.cos(math.radians(start + (end - start) * i / steps)),
             cy + ry * math.sin(math.radians(start + (end - start) * i / steps))) for i in range(steps + 1)]


class View:
    def __init__(self, facing):
        self.facing = facing
        self.shapes = []

    def _add(self, shape, outline, width, tag):
        if outline:
            shape.update(outlineColor=outline, outlineThickness=width)
        if tag:
            shape["tag"] = tag
        self.shapes.append(shape)

    def poly(self, bone, points, color, outline=None, width=0.9, tag=None):
        if not 3 <= len(points) <= 12 or not convex(points):
            raise ValueError(f"not a convex polygon of 3 to 12 corners: {bone} {points}")
        self._add({"kind": "polygon", "bone": bone, "facing": self.facing, "points": [[n(x), n(y)] for x, y in points],
                   "color": color}, outline, width, tag)

    def solid(self, bone, points, base, light=None, dark=None, outline="$outline", width=0.9, lit=0.38, shade=0.36, tag=None):
        """A body part: its base with the ink line, a lit part to the upper left and a shaded part to the lower right."""
        self.poly(bone, points, base, outline, width, tag)
        inner = shrunk(points, width * 0.6)
        for color, nx, ny, share in ((light, 0.55, 1.0, lit), (dark, -0.6, -1.0, shade)):
            if color:
                piece = part(inner, nx, ny, share)
                if len(piece) >= 3:
                    self.poly(bone, piece[:12], color, tag=tag)

    def oval(self, bone, x, y, rx, ry, color, outline=None, width=0.9, turn=0.0, tag=None):
        shape = {"kind": "ellipse", "bone": bone, "facing": self.facing, "x": n(x), "y": n(y), "rx": n(rx), "ry": n(ry),
                 "color": color}
        if turn:
            shape["rotDeg"] = n(turn)
        self._add(shape, outline, width, tag)

    def bar(self, bone, x, y, x2, y2, thickness, color, outline=None, width=0.9, tag=None):
        self._add({"kind": "capsule", "bone": bone, "facing": self.facing, "x": n(x), "y": n(y), "x2": n(x2), "y2": n(y2),
                   "thickness": n(thickness), "color": color}, outline, width, tag)

    def line(self, bone, x, y, x2, y2, thickness, color, tag=None):
        self._add({"kind": "line", "bone": bone, "facing": self.facing, "x": n(x), "y": n(y), "x2": n(x2), "y2": n(y2),
                   "thickness": n(thickness), "color": color}, None, 0, tag)

    def limb(self, bone, a, b, wa, wb, base, light=None, dark=None, outline="$outline", width=0.9, tag=None):
        """A tapered segment from `a` (`wa` wide) to `b` (`wb` wide)."""
        dx, dy = b[0] - a[0], b[1] - a[1]
        d = math.hypot(dx, dy) or 1.0
        px, py = -dy / d, dx / d
        points = [(a[0] + px * wa / 2, a[1] + py * wa / 2), (b[0] + px * wb / 2, b[1] + py * wb / 2),
                  (b[0] - px * wb / 2, b[1] - py * wb / 2), (a[0] - px * wa / 2, a[1] - py * wa / 2)]
        if wb <= 0:
            points = [points[0], (b[0], b[1]), points[3]]
        self.solid(bone, points, base, light, dark, outline, width, lit=0.4, shade=0.4, tag=tag)

    def both(self, draw):
        """Draws a pair: `draw(side, bone_of)` for the right (+1) half of the picture and its mirror (-1)."""
        for side in (-1, 1):
            draw(side, (lambda bone, s=side: bone if s > 0 else OTHER.get(bone, bone)))


def pose(dx=0.0, dy=0.0, rot=0.0, sx=None, sy=None):
    out = {}
    if dx:
        out["dx"] = n(dx)
    if dy:
        out["dy"] = n(dy)
    if rot:
        out["rotDeg"] = n(rot)
    if sx is not None:
        out["scaleX"] = n(sx)
    if sy is not None:
        out["scaleY"] = n(sy)
    return out


def key(t, bones, ease=None):
    """A keyframe: `bones` maps a bone, or several joined by a space, to its pose."""
    spread = {}
    for names, value in bones.items():
        for name in names.split():
            spread[name] = dict(value)
    frame = {"t": t, "bones": spread}
    if ease:
        frame["ease"] = ease
    return frame


def loop(duration, keys, stride=None):
    clip = {"duration": duration, "loop": True, "tracks": keys}
    if stride:
        clip["strideLength"] = stride
    return clip


def once(duration, keys, marks=None, blend=None):
    clip = {"duration": duration, "loop": False, "tracks": keys}
    if marks:
        clip["phaseMarks"] = {"windupEnd": marks[0], "travelEnd": marks[1], "activeEnd": marks[2]}
    if blend is not None:
        clip["blendIn"] = blend
    return clip


class Rig:
    def __init__(self, ident, **head):
        self.ident = ident
        self.head = head
        self.ground = []
        self.front = View("south")
        self.side = View("side")
        self.back = View("north")
        self.clips = {}

    def shadow(self, rx, ry, color="#0718106E"):
        self.ground.append({"kind": "ellipse", "bone": "root", "facing": "any", "x": 0, "y": 0.4, "rx": rx, "ry": ry,
                            "color": color})

    def write(self):
        doc = {"schemaVersion": 1, "id": self.ident}
        doc.update(self.head)
        doc["shapes"] = self.ground + self.front.shapes + self.side.shapes + self.back.shapes
        doc["animations"] = self.clips
        path = MONSTERS / f"{self.ident}.cvg.json"
        path.write_text(json.dumps(doc, indent=2) + "\n", encoding="utf-8", newline="\n")
        counts = [len(self.ground) + len(v.shapes) for v in (self.front, self.side, self.back)]
        print(f"{self.ident}: front/side/back {counts}, {len(doc['shapes'])} shapes")


def pivots(**bones):
    return {name: {"x": x, "y": y} for name, (x, y) in bones.items()}
