#!/usr/bin/env python3
"""Generates the hand-crafted 110x110 Skyhaven (Vân Thành) tilemap at resources/maps/skyhaven.json."""

import json
import math
from pathlib import Path

WIDTH = 110
HEIGHT = 110
ORIGIN_X = -55
ORIGIN_Y = -55

terrain = [["." for _ in range(WIDTH)] for _ in range(HEIGHT)]
floors = [["." for _ in range(WIDTH)] for _ in range(HEIGHT)]
structs = [["." for _ in range(WIDTH)] for _ in range(HEIGHT)]
props = [["." for _ in range(WIDTH)] for _ in range(HEIGHT)]


def in_bounds(wx: int, wy: int) -> bool:
    gx, gy = wx - ORIGIN_X, wy - ORIGIN_Y
    return 0 <= gx < WIDTH and 0 <= gy < HEIGHT


def set_t(wx: int, wy: int, ch: str) -> None:
    if in_bounds(wx, wy):
        terrain[wy - ORIGIN_Y][wx - ORIGIN_X] = ch


def get_t(wx: int, wy: int) -> str:
    if not in_bounds(wx, wy):
        return "."
    return terrain[wy - ORIGIN_Y][wx - ORIGIN_X]


def set_f(wx: int, wy: int, ch: str) -> None:
    if in_bounds(wx, wy):
        floors[wy - ORIGIN_Y][wx - ORIGIN_X] = ch


def set_s(wx: int, wy: int, ch: str) -> None:
    if in_bounds(wx, wy):
        structs[wy - ORIGIN_Y][wx - ORIGIN_X] = ch


def set_p(wx: int, wy: int, ch: str) -> None:
    if in_bounds(wx, wy):
        props[wy - ORIGIN_Y][wx - ORIGIN_X] = ch


def fill_rect(layer_fn, x0: int, y0: int, x1: int, y1: int, ch: str) -> None:
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            layer_fn(x, y, ch)


# 1. Sculpt Main Royal Floating Island + Moonwatch Satellite Island
for wy in range(ORIGIN_Y, ORIGIN_Y + HEIGHT):
    for wx in range(ORIGIN_X, ORIGIN_X + WIDTH):
        # Main island elliptical organic silhouette
        nx = wx / 40.0
        ny = wy / 36.0
        d_main = math.sqrt(nx * nx + ny * ny)
        angle = math.atan2(wy, wx)
        ripple = 0.06 * math.cos(angle * 3.0) + 0.04 * math.sin(angle * 5.0)
        eff_main = d_main - ripple

        # Satellite "Moonwatch Isle" in North-East (center at (36, -26))
        sx = (wx - 36) / 11.5
        sy = (wy + 26) / 10.5
        d_sat = math.sqrt(sx * sx + sy * sy) - 0.05 * math.cos(math.atan2(wy + 26, wx - 36) * 3.0)

        if eff_main <= 0.95 or d_sat <= 0.91:
            # Gardens & lawns
            if wy < -6 or (abs(wx) > 10 and abs(wy) > 8):
                set_t(wx, wy, "b")  # BlossomWoods
            else:
                set_t(wx, wy, "g")  # LushPlains
        elif eff_main <= 0.98 or d_sat <= 0.95:
            set_t(wx, wy, "^")  # AlpinePeaks 1-tile silver cliff rim (HeightLevel 1)

# 2. Scenic Crescent Jade Lake in the North & Sky Bridge to Moonwatch Isle
for wy in range(-28, -10):
    for wx in range(-22, 23):
        # Gentle crescent arc around North Avenue
        dist = math.sqrt((wx / 1.15) ** 2 + (wy + 4) ** 2)
        if 12.0 <= dist <= 18.0 and wy <= -12 and abs(wx) >= 3:
            set_t(wx, wy, "w")  # ShallowWater

# Bridge tiles connecting Main Island (26, -22) to Moonwatch Isle (30, -24)
for wx in range(25, 31):
    for wy in range(-25, -22):
        if get_t(wx, wy) in (".", "^"):
            set_t(wx, wy, "p")
        set_f(wx, wy, "B")

# Wooden bridges over the North Jade Lake
for wy in range(-21, -14):
    for wx in (-10, -9, 9, 10):
        set_f(wx, wy, "B")

# 3. South Airship Pier extending out over the clouds (y = 30..45)
for wy in range(30, 46):
    for wx in range(-3, 4):
        set_t(wx, wy, "p")
        set_f(wx, wy, "P")

# 4. Royal Sun Plaza & 4 Cardinal Grand Avenues
fill_rect(set_t, -8, -8, 8, 8, "p")
fill_rect(set_f, -7, -7, 7, 7, "S")

# Twin Sky Waterfall Spillways at the South-West and South-East cliff edges
for wx in (-15, -14, 14, 15):
    for wy in range(25, 36):
        if get_t(wx, wy) != ".":
            set_t(wx, wy, "w")

# Cardinal Avenues (3-wide stone boulevards)
fill_rect(set_t, -2, -31, 2, 31, "p")
fill_rect(set_f, -1, -30, 1, 31, "S")
fill_rect(set_t, -33, -2, 33, 2, "p")
fill_rect(set_f, -32, -1, 32, 1, "S")

# Inlaid WoodFloor compass medallion in the center of the Plaza (drawn after avenues so it isn't overwritten)
for wy in range(-4, 5):
    for wx in range(-4, 5):
        if abs(wx) + abs(wy) <= 4 and not (wx == 0 and wy == 0):
            if abs(wx) == abs(wy) or wx == 0 or wy == 0:
                set_f(wx, wy, "W")

# Secondary promenades to Merchant Quarter, Forge, Library/Inn, and Moonwatch Bridge
fill_rect(set_t, -26, -1, -9, 1, "p")
fill_rect(set_f, -25, -1, -9, 1, "S")
fill_rect(set_t, -14, -10, -12, 20, "p")
fill_rect(set_f, -14, -10, -12, 20, "S")
fill_rect(set_t, 10, -10, 12, 14, "p")
fill_rect(set_f, 10, -10, 12, 14, "S")
fill_rect(set_t, 12, -24, 25, -23, "p")
fill_rect(set_f, 12, -24, 25, -23, "S")
fill_rect(set_t, 2, -24, 12, -23, "p")
fill_rect(set_f, 2, -24, 12, -23, "S")

# 5. Plaza Landmarks (Hearth, Pillars, Seating)
set_s(0, -4, "C")
for px in (-6, 6):
    for py in (-6, 6):
        set_s(px, py, "R")
set_s(-4, 4, "T")
set_s(4, 4, "T")
set_s(-4, -4, "T")
set_s(4, -4, "T")

# Avenue lantern campfires & Southern Colonnade pillars
for pos in [(-2, -10), (2, -10), (-2, 10), (2, 10), (-2, 24), (2, 24), (-10, -2), (10, -2)]:
    set_s(pos[0], pos[1], "C")
for py in (16, 22, 28):
    set_s(-2, py, "R")
    set_s(2, py, "R")

# 6. Enclosed Buildings (RoofRenderer auto-detects enclosed rooms with doors!)
def build_room(x0: int, y0: int, x1: int, y1: int, wall: str, floor: str, door_pos: tuple[int, int], door: str) -> None:
    fill_rect(set_t, x0, y0, x1, y1, "p")
    fill_rect(set_f, x0, y0, x1, y1, floor)
    for x in range(x0, x1 + 1):
        set_s(x, y0, wall)
        set_s(x, y1, wall)
    for y in range(y0, y1 + 1):
        set_s(x0, y, wall)
        set_s(x1, y, wall)
    set_s(door_pos[0], door_pos[1], door)


# 6a. Merchant Guild Hall (West-North: -26..-16, -10..-2)
build_room(-26, -10, -16, -2, "=", "W", (-16, -6), "d")
set_s(-24, -8, "H")
set_s(-23, -8, "H")
set_s(-21, -8, "X")
set_s(-24, -4, "T")
set_s(-20, -4, "V")

# Outdoor Market Stalls along West Market Street
set_s(-15, -7, "M")
set_s(-15, 4, "M")
set_s(-15, 8, "M")
set_s(-11, 4, "C")

# 6b. Royal Smithy & Foundry (West-South: -26..-16, 10..19)
build_room(-26, 10, -16, 19, "#", "S", (-16, 14), "D")
set_s(-24, 12, "F")
set_s(-22, 12, "V")
set_s(-24, 17, "K")
set_s(-22, 17, "X")
set_s(-18, 12, "F")

# 6c. Arcane Scriptorium & Library (East-North: 14..24, -10..-2)
build_room(14, -10, 24, -2, "#", "W", (14, -6), "D")
set_s(17, -8, "H")
set_s(19, -8, "H")
set_s(21, -8, "H")
set_s(22, -4, "T")
set_s(18, -4, "C")

# 6d. Cloudcrest Inn (East-South: 14..24, 3..12)
build_room(14, 3, 24, 12, "=", "W", (14, 7), "d")
set_s(17, 5, "Z")
set_s(20, 5, "Z")
set_s(22, 5, "Z")
set_s(22, 10, "V")
set_s(18, 10, "T")

# 7. Moonwatch Pavilion on Satellite Isle (center (36, -26))
fill_rect(set_t, 33, -29, 39, -23, "p")
fill_rect(set_f, 33, -29, 39, -23, "P")
for px in (33, 39):
    for py in (-29, -23):
        set_s(px, py, "R")
set_s(36, -26, "C")
set_s(35, -25, "T")
set_s(37, -25, "T")

# 8. South Airship Pier Railings, Lanterns & Airship Balloon
for wy in range(32, 45):
    set_s(-3, wy, "f")
    set_s(3, wy, "f")
set_s(-2, 33, "C")
set_s(2, 33, "C")
set_s(-3, 45, "R")
set_s(3, 45, "R")
set_s(0, 41, "A")

# 9. Hand-Placed Blossom Trees, Oaks, Pines & Garden Rocks
tree_spots = [
    # North Gardens around Jade Lake
    (-26, -22, "O"), (-22, -25, "O"), (-16, -27, "O"), (-8, -28, "O"),
    (8, -28, "O"), (16, -27, "O"), (22, -25, "O"), (27, -18, "O"),
    # Moonwatch Isle Sakura Grove
    (31, -31, "O"), (41, -31, "O"), (31, -21, "O"), (41, -21, "O"), (43, -26, "O"),
    # West & South-West Gardens
    (-30, -14, "K"), (-32, -6, "O"), (-30, 5, "K"), (-31, 15, "I"), (-27, 23, "O"),
    (-19, 24, "O"), (-10, 23, "K"), (-6, 17, "O"),
    # East & South-East Gardens
    (29, -12, "O"), (31, -4, "K"), (29, 7, "O"), (28, 17, "K"), (21, 23, "O"),
    (12, 24, "O"), (6, 17, "K"),
]
for tx, ty, pt in tree_spots:
    if get_t(tx, ty) in ("b", "g"):
        set_p(tx, ty, pt)

# Decorative lakeside boulders & flower bushes
for rx, ry in [(-19, -15), (-14, -22), (14, -22), (19, -15), (-29, 10), (27, 12)]:
    if get_t(rx, ry) in ("b", "g"):
        set_p(rx, ry, "r")

for fx, fy in [
    (-9, -9), (9, -9), (-9, 9), (9, 9), (-11, -11), (11, -11), (34, -31), (38, -21),
    (-22, 5), (-22, 7), (-18, 20), (-8, 20), (8, 20), (18, 20), (24, -14), (-24, -14),
    (-7, 13), (7, 13), (-7, 25), (7, 25), (-19, -24), (19, -24), (32, -26), (40, -26),
]:
    if get_t(fx, fy) in ("b", "g"):
        set_p(fx, fy, "*")

npcs = [
    # VillageGuard in Central Plaza
    {"archetypeId": 203, "traderProfileId": None, "roleIndex": 0, "tileX": 0, "tileY": -5},
    # VillageMerchant at West Market Stall
    {"archetypeId": 205, "traderProfileId": "merchant", "roleIndex": 1, "tileX": -14, "tileY": -7},
    # GeneralTrader inside Merchant Guild Hall
    {"archetypeId": 206, "traderProfileId": "general", "roleIndex": 2, "tileX": -18, "tileY": -6},
    # Provisioner at Market Stall
    {"archetypeId": 208, "traderProfileId": "provisioner", "roleIndex": 3, "tileX": -14, "tileY": 4},
    # OreBroker at Market Stall
    {"archetypeId": 207, "traderProfileId": "ore_broker", "roleIndex": 4, "tileX": -14, "tileY": 8},
    # MasterBlacksmith inside Royal Smithy
    {"archetypeId": 204, "traderProfileId": "blacksmith", "roleIndex": 5, "tileX": -20, "tileY": 14},
    # ScrollMerchant inside Arcane Scriptorium
    {"archetypeId": 209, "traderProfileId": "scroll_merchant", "roleIndex": 6, "tileX": 18, "tileY": -6},
    # HarborMaster at South Airship Pier entrance
    {"archetypeId": 201, "traderProfileId": None, "roleIndex": 7, "tileX": -2, "tileY": 35},
]

# Sanity check: ensure no NPC spawns on solid terrain or wall
for npc in npcs:
    nx, ny = npc["tileX"], npc["tileY"]
    assert get_t(nx, ny) not in (".", "w"), f"NPC at ({nx},{ny}) on invalid terrain {get_t(nx, ny)}"
    assert structs[ny - ORIGIN_Y][nx - ORIGIN_X] in (".", "S", "W", "P"), f"NPC at ({nx},{ny}) blocked by {structs[ny - ORIGIN_Y][nx - ORIGIN_X]}"

data = {
    "schemaVersion": 1,
    "mapId": "skyhaven",
    "originX": ORIGIN_X,
    "originY": ORIGIN_Y,
    "width": WIDTH,
    "height": HEIGHT,
    "spawnTile": [0, 0],
    "balloonDockTile": [0, 41],
    "terrainLegend": {
        ".": {"biome": "SkyAbyss", "height": 0, "solid": True},
        "^": {"biome": "AlpinePeaks", "height": 1, "solid": False},
        "g": {"biome": "LushPlains", "height": 2, "solid": False},
        "b": {"biome": "BlossomWoods", "height": 2, "solid": False},
        "p": {"biome": "BeachSand", "height": 2, "solid": False},
        "w": {"biome": "ShallowWater", "height": 2, "solid": False},
    },
    "structureLegend": {
        "S": "StoneFloor",
        "W": "WoodFloor",
        "P": "PlankDeck",
        "B": "WoodBridge",
        "#": "StoneWall",
        "=": "WoodWall",
        "D": "StoneDoor",
        "d": "WoodDoor",
        "R": "RoofPillar",
        "M": "MarketStall",
        "F": "ForgeAnvil",
        "K": "Workbench",
        "V": "Stove",
        "C": "Campfire",
        "T": "WoodTable",
        "H": "WoodShelf",
        "X": "WoodChest",
        "Z": "WoodBed",
        "f": "WoodFence",
        "A": "AirshipBalloon",
    },
    "propLegend": {
        "O": {"type": "CherryBlossomTree", "scale": 1.0},
        "K": {"type": "OakTree", "scale": 1.0},
        "I": {"type": "PineTree", "scale": 1.0},
        "r": {"type": "Boulder", "scale": 1.0},
        "*": {"type": "Bush", "scale": 0.65},
    },
    "terrainRows": ["".join(row) for row in terrain],
    "floorRows": ["".join(row) for row in floors],
    "structureRows": ["".join(row) for row in structs],
    "propRows": ["".join(row) for row in props],
    "npcs": npcs,
}

out_path = Path("resources/maps/skyhaven.json")
out_path.parent.mkdir(parents=True, exist_ok=True)
out_path.write_text(json.dumps(data, indent=2), encoding="utf-8")
print(f"Generated {out_path}: {WIDTH}x{HEIGHT}, {len(npcs)} NPCs, {len(tree_spots)} trees")
