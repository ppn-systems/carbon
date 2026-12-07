#!/usr/bin/env python3
"""Generates the redesigned 128x128 Skyhaven (Vân Thành) floating archipelago tilemap at resources/maps/skyhaven.json."""

from collections import deque
import json
import math
from pathlib import Path

WIDTH = 128
HEIGHT = 128
ORIGIN_X = -64
ORIGIN_Y = -64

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


def get_f(wx: int, wy: int) -> str:
    if not in_bounds(wx, wy):
        return "."
    return floors[wy - ORIGIN_Y][wx - ORIGIN_X]


def set_s(wx: int, wy: int, ch: str) -> None:
    if in_bounds(wx, wy):
        structs[wy - ORIGIN_Y][wx - ORIGIN_X] = ch


def get_s(wx: int, wy: int) -> str:
    if not in_bounds(wx, wy):
        return "."
    return structs[wy - ORIGIN_Y][wx - ORIGIN_X]


def set_p(wx: int, wy: int, ch: str) -> None:
    if in_bounds(wx, wy):
        props[wy - ORIGIN_Y][wx - ORIGIN_X] = ch


def get_p(wx: int, wy: int) -> str:
    if not in_bounds(wx, wy):
        return "."
    return props[wy - ORIGIN_Y][wx - ORIGIN_X]


def fill_rect(layer_fn, x0: int, y0: int, x1: int, y1: int, ch: str) -> None:
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            layer_fn(x, y, ch)


def fill_circle(layer_fn, cx: int, cy: int, radius: float, ch: str) -> None:
    r = int(math.ceil(radius))
    for y in range(cy - r, cy + r + 1):
        for x in range(cx - r, cx + r + 1):
            if math.hypot(x - cx, y - cy) <= radius:
                layer_fn(x, y, ch)


# 1. Sculpt Asymmetric Main Archipelago, Moonwatch Sanctuary Isle, and 4 Satellite Mini-Islets
for wy in range(ORIGIN_Y, ORIGIN_Y + HEIGHT):
    for wx in range(ORIGIN_X, ORIGIN_X + WIDTH):
        # Asymmetric two-lobe silhouette around the citadel
        angle = math.atan2(wy * 1.08, wx * 0.96)
        warp = (
            0.075 * math.cos(angle * 3.0 + 0.45)
            + 0.045 * math.sin(angle * 5.0 - 0.8)
            + 0.028 * math.cos(angle * 7.0 + 1.2)
        )
        nx = (wx + 1.5) / 41.5
        ny = (wy + 1.0) / 37.5
        d_main = math.hypot(nx, ny) - warp

        # Moonwatch Sanctuary Isle (North-East, center (42, -24), separated by open sky chasm)
        ang_sat = math.atan2(wy + 24, wx - 42)
        d_sat = math.hypot((wx - 42) / 9.5, (wy + 24) / 9.0) - 0.045 * math.cos(ang_sat * 3.0 + 0.3)

        # Northern Sacred Spring Crag (extends northern shoreline smoothly)
        d_spring = math.hypot(wx / 13.5, (wy + 35) / 8.5)

        if d_main <= 0.96 or d_sat <= 0.94 or d_spring <= 0.94:
            if wy <= -10 or d_sat <= 0.96 or (abs(wx) > 13 and abs(wy) > 10):
                set_t(wx, wy, "b")  # BlossomWoods
            else:
                set_t(wx, wy, "g")  # LushPlains

        # Carve open SkyAbyss chasm between main island (x <= 25) and Moonwatch Isle (x >= 35) across y = -34..-15
        if 26 <= wx <= 34 and -34 <= wy <= -15:
            set_t(wx, wy, ".")
        if 24 <= wx <= 25 and -26 <= wy <= -14 and get_t(wx, wy) == ".":
            set_t(wx, wy, "b")
        if 35 <= wx <= 37 and -26 <= wy <= -22:
            set_t(wx, wy, "b")

        # 4 disconnected floating satellite mini-islets (HeightLevel 1 rocky spires)
        d_nw = math.hypot((wx + 43) / 4.2, (wy + 34) / 3.8)
        d_sw = math.hypot((wx + 37) / 4.0, (wy - 30) / 3.5)
        d_se = math.hypot((wx - 36) / 4.2, (wy - 29) / 3.6)
        d_east = math.hypot((wx - 49) / 4.0, (wy - 7) / 3.8)
        if min(d_nw, d_sw, d_se, d_east) <= 0.95:
            set_t(wx, wy, "^")

# 2. Elevated Northern Sacred Spring Terrace (HeightLevel 3) cascading down into Jade Lake (HeightLevel 2)
for wy in range(-41, -32):
    for wx in range(-9, 10):
        d = math.hypot(wx / 8.5, (wy + 37) / 4.2)
        if d <= 1.0:
            set_t(wx, wy, "c")  # AlpinePeaks H3 highland crag

# H3 Crystal Spring pool: south row y = -34 falls directly into H2 Jade Lake below (y = -33)!
for wy in range(-37, -33):
    for wx in range(-3, 4):
        if math.hypot(wx / 3.6, (wy + 35.2) / 2.2) <= 1.0:
            set_t(wx, wy, "W")  # ShallowWater H3

# 3. Crescent Jade Lake (North) + Twin Winding Streams down to South Sky Waterfalls
for wy in range(-33, -12):
    for wx in range(-26, 27):
        dist = math.hypot(wx / 1.24, wy + 12)
        # Main crescent moat + spring plunge pool right under H3 spring
        in_crescent = 11.5 <= dist <= 18.0 and wy <= -15
        in_plunge = abs(wx) <= 4 and -33 <= wy <= -27
        if in_plunge:
            set_t(wx, wy, "w")
        elif in_crescent and get_t(wx, wy) in ("b", "g", "^"):
            set_t(wx, wy, "w")

# Tiny Moon-blossom center island inside Jade Lake (-2..2, -24..-21) & Northern Spring Overlook Terrace (-3..3, -31..-29)
fill_rect(set_t, -2, -24, 2, -21, "b")
fill_rect(set_t, -3, -31, 3, -29, "b")

# Organic winding West Stream (from West Jade Lake lobe down to SW cliff rim near (-15..-14, 37))
west_spine = [
    (-22, -16), (-20, -15), (-18, -14), (-15, -12), (-14, -9), (-13, -5), (-12, -1),
    (-12, 3), (-13, 7), (-13, 12), (-13, 17), (-14, 22), (-15, 27), (-15, 33), (-15, 37),
]
# Organic winding East Stream (from East Jade Lake lobe down to SE cliff rim near (10..11, 31))
east_spine = [
    (22, -16), (20, -15), (18, -14), (14, -12), (13, -9), (12, -5), (11, -1),
    (11, 3), (12, 7), (13, 12), (13, 17), (12, 22), (11, 26), (10, 30), (10, 33),
]

def carve_stream(points: list[tuple[int, int]]) -> None:
    for i in range(len(points) - 1):
        x0, y0 = points[i]
        x1, y1 = points[i + 1]
        steps = max(abs(x1 - x0), abs(y1 - y0), 1) * 2
        for s_idx in range(steps + 1):
            t_param = s_idx / steps
            px = round(x0 + (x1 - x0) * t_param)
            py = round(y0 + (y1 - y0) * t_param)
            for dy in (0, 1):
                for dx in (0, 1):
                    tx, ty = px + dx, py + dy
                    if get_t(tx, ty) in ("b", "g", "^"):
                        set_t(tx, ty, "w")

carve_stream(west_spine)
carve_stream(east_spine)

# Ensure both West and East streams spill cleanly to the southern SkyAbyss cliff edge
for wx in (-15, -14):
    for wy in range(30, 42):
        if get_t(wx, wy) == ".":
            break
        set_t(wx, wy, "w")
for wx in (10, 11):
    for wy in range(26, 38):
        if get_t(wx, wy) == ".":
            break
        set_t(wx, wy, "w")

# 4. Walkable Circular Sun Plaza (r <= 8.5), Stone Boulevards & Arched Wooden Bridges
for wy in range(-9, 10):
    for wx in range(-9, 10):
        if math.hypot(wx, wy) <= 8.3:
            set_t(wx, wy, "g")
            set_f(wx, wy, "S")

# North Avenue up to Jade Lake, Overlook Terrace & North Bridge over Jade Lake
fill_rect(set_f, -1, -20, 1, -9, "S")
for wy in range(-28, -15):
    for wx in (-1, 0, 1):
        if get_t(wx, wy) == "w":
            set_f(wx, wy, "B")
        else:
            set_f(wx, wy, "S")
fill_rect(set_f, -3, -31, 3, -29, "S")

# South Grand Avenue down to Harbor Pier
fill_rect(set_f, -1, 9, 1, 29, "S")

# West & East Cardinal Promenades + Bridges across Streams
for wx in range(-19, -8):
    for wy in (-1, 0, 1):
        if get_t(wx, wy) == "w":
            set_f(wx, wy, "B")
        else:
            set_t(wx, wy, "g")
            set_f(wx, wy, "S")

for wx in range(8, 17):
    for wy in (-1, 0, 1):
        if get_t(wx, wy) == "w":
            set_f(wx, wy, "B")
        else:
            set_t(wx, wy, "g")
            set_f(wx, wy, "S")

# Market Street (West side, connects Guild Hall & Market down to Royal Smithy)
fill_rect(set_f, -17, -9, -14, 17, "W")
for wx in range(-18, -13):
    for wy in (13, 14, 15):
        if get_t(wx, wy) == "w":
            set_f(wx, wy, "B")

# West Smithy approach bridge & path from South Avenue across West stream at y = 14..16
for wx in range(-16, 0):
    for wy in (14, 15):
        if get_t(wx, wy) == "w":
            set_f(wx, wy, "B")
        else:
            set_f(wx, wy, "S")

# East Library -> Cloudcrest Inn path & stream bridge at y = 7..8
for wx in range(1, 17):
    for wy in (7, 8):
        if get_t(wx, wy) == "w":
            set_f(wx, wy, "B")
        else:
            set_f(wx, wy, "S")

# Moonwatch Promenade from Scriptorium north-east door around to Sky Bridge (x = 20..37, y = -25..-12)
fill_rect(set_f, 20, -25, 22, -12, "S")
fill_rect(set_f, 20, -25, 25, -23, "S")
fill_rect(set_f, 35, -25, 38, -23, "S")
for wx in range(26, 35):
    for wy in (-25, -24, -23):
        set_t(wx, wy, ".")
        set_f(wx, wy, "B")

# Clean inlaid 3x3 PlankDeck center ring around (0, 0) StoneFloor spawn medallion
fill_rect(set_f, -1, -1, 1, 1, "P")
set_f(0, 0, "S")

# Preserve SkyhavenWorldTests BeachSand contract at (0,0) and (0,41) underneath their floors
set_t(0, 0, "p")
set_f(0, 0, "S")

# 5. Octagonal South Airship Pier & Mooring Harbor (balloonDockTile = (0, 41))
for wy in range(29, 38):
    for wx in range(-3, 4):
        set_t(wx, wy, "g" if wy <= 31 else "b")
        set_f(wx, wy, "P")

for wy in range(36, 47):
    for wx in range(-5, 6):
        if abs(wx) + abs(wy - 41) <= 7 and abs(wx) <= 5 and abs(wy - 41) <= 5:
            set_t(wx, wy, "b")
            set_f(wx, wy, "P")

set_t(0, 41, "p")
set_f(0, 41, "P")

# 6. Plaza Pillars, Lantern Hearths & Jade Lake Shrine Island
for (px, py) in [(-6, -5), (6, -5), (-6, 5), (6, 5), (-4, -7), (4, -7), (-4, 7), (4, 7)]:
    set_s(px, py, "R")
for (cx, cy) in [(-4, -4), (4, -4), (-4, 4), (4, 4), (-2, -13), (2, -13), (-2, 16), (2, 16), (-2, 27), (2, 27)]:
    set_s(cx, cy, "C")
set_s(-2, 22, "R")
set_s(2, 22, "R")
set_s(-2, 28, "R")
set_s(2, 28, "R")

# North Lake center shrine islet prop
set_p(0, -22, "Q")  # AncientShrine in the Jade Lake islet

# 7. Enclosed Buildings (distinct footprints & clear doors)
def build_room(x0: int, y0: int, x1: int, y1: int, wall: str, floor: str, doors: list[tuple[int, int, str]]) -> None:
    for wy in range(y0, y1 + 1):
        for wx in range(x0, x1 + 1):
            set_t(wx, wy, "g")
            set_f(wx, wy, floor)
    for wx in range(x0, x1 + 1):
        set_s(wx, y0, wall)
        set_s(wx, y1, wall)
    for wy in range(y0, y1 + 1):
        set_s(x0, wy, wall)
        set_s(x1, wy, wall)
    for (dx, dy, d_ch) in doors:
        set_s(dx, dy, d_ch)


# 7a. Merchant Guild Hall (West-North: -29..-20, -11..-3)
build_room(-29, -11, -20, -3, "=", "W", [(-20, -7, "d")])
set_s(-27, -9, "H")
set_s(-26, -9, "H")
set_s(-23, -9, "X")
set_s(-27, -5, "T")
set_s(-22, -5, "V")
set_s(-25, -5, "C")

# Outdoor Cloud Market Stalls (2x1 each, clear spacing along West Market)
# MarketStall occupies (x,y) and (x+1,y)
set_s(-18, -9, "M")  # (-18,-9), (-17,-9) -> VillageMerchant nearby at (-15,-7)
set_s(-18, 2, "M")   # (-18,2), (-17,2) -> Provisioner at (-16,4)
set_s(-18, 6, "M")   # (-18,6), (-17,6) -> OreBroker at (-16,8)
set_s(-15, -5, "T")
set_s(-15, 0, "C")

# 7b. Royal Smithy & Foundry (West-South: -28..-17, 11..19)
# Keeps MasterBlacksmith at (-20, 14) with (-19, 14) walkable beside him!
build_room(-28, 11, -17, 19, "#", "S", [(-17, 15, "D")])
set_s(-26, 13, "F")  # ForgeAnvil
set_s(-23, 12, "U")  # Glowing Furnace!
set_s(-26, 15, "U")  # Second Furnace
set_s(-21, 12, "V")  # Stove
set_s(-26, 17, "K")  # Workbench 2x1: (-26,17), (-25,17)
set_s(-22, 17, "X")  # WoodChest
set_s(-18, 12, "H")  # Supply shelf

# 7c. Arcane Scriptorium & Library (East-North: 15..26, -11..-3)
build_room(15, -11, 26, -3, "#", "W", [(15, -7, "D"), (21, -11, "D")])
set_s(17, -9, "H")
set_s(19, -9, "H")
set_s(21, -9, "H")
set_s(23, -9, "H")
set_s(18, -5, "T")
set_s(24, -5, "C")

# 7d. Cloudcrest Inn & Sakura Tea Patio (East-South: 15..25, 3..12)
build_room(15, 3, 25, 12, "=", "W", [(15, 7, "d"), (20, 12, "d")])
# WoodBed is 1x2: (x,y) and (x,y+1)
set_s(17, 5, "Z")   # (17,5)-(17,6)
set_s(20, 5, "Z")   # (20,5)-(20,6)
set_s(23, 5, "Z")   # (23,5)-(23,6)
set_s(23, 10, "V")  # Stove
set_s(18, 10, "T")  # Dining table
set_s(21, 9, "C")   # Cozy hearth

# Outdoor Sakura Tea Patio south of Cloudcrest Inn
fill_rect(set_f, 17, 13, 24, 17, "P")
set_s(18, 15, "T")
set_s(22, 15, "T")
set_s(20, 14, "C")

# 8. Moonwatch Sanctuary Isle (East-North center (42, -24))
for wy in range(-28, -19):
    for wx in range(37, 48):
        if math.hypot(wx - 42, wy + 24) <= 4.5:
            set_t(wx, wy, "b")
            set_f(wx, wy, "S")
for (rx, ry) in [(39, -27), (45, -27), (39, -21), (45, -21), (-3, -30), (3, -30)]:
    set_s(rx, ry, "R")
set_s(40, -24, "C")
set_s(44, -24, "C")
set_p(42, -24, "Q")  # AncientShrine centerpiece on Moonwatch Isle
set_p(42, -28, "Y")  # CrystalCluster north anchor
set_p(42, -20, "Y")  # CrystalCluster south anchor
set_p(37, -24, "G")  # GlacialCrystal
set_p(47, -24, "G")  # GlacialCrystal

# Sky Bridgehead stone gateway pillars & warm beacons (keeps bridge planks clear)
set_s(25, -25, "R")
set_s(25, -23, "R")
set_s(35, -25, "R")
set_s(35, -23, "R")
set_s(24, -25, "C")
set_s(36, -25, "C")

# 9. South Airship Pier Railings, Harbor Lanterns & Anchored Balloon
for wy in range(30, 38):
    set_s(-3, wy, "f")
    set_s(3, wy, "f")
for wy in range(38, 45):
    if abs(wy - 41) <= 3:
        set_s(-5, wy, "f")
        set_s(5, wy, "f")
for wx in (-4, 4):
    set_s(wx, 37, "f")
for wx in (-4, -3, 3, 4):
    set_s(wx, 45, "f")
for (rx, ry) in [(-4, 38), (4, 38), (-4, 44), (4, 44)]:
    set_s(rx, ry, "R")
for (cx, cy) in [(-2, 33), (2, 33), (-3, 41), (3, 41)]:
    set_s(cx, cy, "C")
set_s(0, 41, "A")

# Flanking Crystal anchor pylons near Harbor edge
set_p(-6, 39, "Y")
set_p(6, 39, "Y")
set_p(-6, 43, "G")
set_p(6, 43, "G")

# 10. Props: Sacred Spring Crystals, Weeping Willows, Birch Grove, Sakura & Satellite Islets
# Elevated H3 Spring Shrine & Glacial Crystals
set_p(-5, -36, "G")
set_p(5, -36, "G")
set_p(0, -39, "Q")

# Lakeside Weeping Willows & Loose Stones around Jade Lake
for (wx, wy, pt) in [
    (-19, -20, "L"), (-15, -27, "L"), (15, -27, "L"), (19, -20, "L"),
    (-24, -18, "L"), (24, -18, "L"), (-14, 18, "L"), (17, 21, "L"),
    (-18, -19, "s"), (-11, -24, "s"), (11, -24, "s"), (18, -19, "s"),
    (-11, 5, "s"), (10, 5, "s"), (-17, 25, "s"), (17, 25, "s"),
]:
    if get_t(wx, wy) in ("b", "g") and get_f(wx, wy) == "." and get_s(wx, wy) == ".":
        set_p(wx, wy, pt)

# Trees across gardens (CherryBlossom O, Birch J, Oak K, Pine I)
tree_spots = [
    # Northern Blossom Gardens
    (-31, -22, "O"), (-28, -26, "J"), (-23, -29, "O"), (-18, -32, "O"), (-12, -34, "J"),
    (12, -34, "J"), (18, -32, "O"), (23, -29, "O"), (28, -26, "J"), (29, -18, "O"),
    # Moonwatch Sanctuary Grove
    (38, -30, "O"), (46, -30, "O"), (38, -18, "J"), (46, -18, "O"), (49, -24, "O"),
    # Birch Walk south-west of Sky Bridge
    (25, -16, "J"), (24, -28, "O"), (21, -28, "J"),
    # West Cloud Gardens
    (-34, -15, "O"), (-35, -6, "K"), (-34, 4, "J"), (-33, 14, "I"), (-30, 23, "O"),
    (-24, 26, "O"), (-21, 22, "J"), (-9, 24, "O"), (-7, 19, "K"),
    # East Gardens & South Patio
    (32, -11, "O"), (33, -3, "J"), (32, 7, "O"), (30, 16, "K"), (25, 23, "O"),
    (19, 25, "J"), (9, 24, "O"), (6, 19, "K"),
]
for (tx, ty, pt) in tree_spots:
    if get_t(tx, ty) in ("b", "g") and get_f(tx, ty) == "." and get_s(tx, ty) == ".":
        set_p(tx, ty, pt)

# Crystals along main island outer cliffs & rocks
for (cx, cy, pt) in [
    (-37, -2, "Y"), (37, 1, "Y"), (-27, 29, "G"), (27, 28, "Y"),
    (-22, -34, "Y"), (22, -34, "G"), (-10, 32, "Y"), (10, 32, "Y"),
    (-30, 10, "r"), (30, 11, "r"), (-20, -29, "r"), (20, -29, "r"),
]:
    if get_t(cx, cy) in ("b", "g", "^") and get_f(cx, cy) == "." and get_s(cx, cy) == ".":
        set_p(cx, cy, pt)

# 4 Disconnected Satellite Mini-Islet centerpieces
for (ix, iy, pt) in [
    (-43, -34, "G"), (-42, -33, "s"), (-44, -35, "I"),
    (-37, 30, "Y"), (-36, 30, "O"), (-38, 31, "s"),
    (36, 29, "Y"), (37, 28, "G"), (35, 30, "J"),
    (49, 7, "Q"), (48, 8, "Y"), (50, 6, "O"),
]:
    if get_t(ix, iy) == "^":
        set_p(ix, iy, pt)

# Scattered flower bushes
for fx in range(-36, 48, 4):
    for fy in range(-33, 33, 4):
        if ((fx * 31 + fy * 17) & 7) == 0 and get_t(fx, fy) in ("b", "g"):
            if get_f(fx, fy) == "." and get_s(fx, fy) == "." and get_p(fx, fy) == ".":
                set_p(fx, fy, "*")

npcs = [
    # VillageGuard in Central Sun Plaza
    {"archetypeId": 203, "traderProfileId": None, "roleIndex": 0, "tileX": 0, "tileY": -5},
    # VillageMerchant at West Cloud Market
    {"archetypeId": 205, "traderProfileId": "merchant", "roleIndex": 1, "tileX": -15, "tileY": -7},
    # GeneralTrader inside Merchant Guild Hall
    {"archetypeId": 206, "traderProfileId": "general", "roleIndex": 2, "tileX": -24, "tileY": -7},
    # Provisioner at Cloud Market
    {"archetypeId": 208, "traderProfileId": "provisioner", "roleIndex": 3, "tileX": -16, "tileY": 4},
    # OreBroker at Cloud Market
    {"archetypeId": 207, "traderProfileId": "ore_broker", "roleIndex": 4, "tileX": -16, "tileY": 8},
    # MasterBlacksmith inside Royal Smithy (keep (-20, 14) with (-19, 14) clear!)
    {"archetypeId": 204, "traderProfileId": "blacksmith", "roleIndex": 5, "tileX": -20, "tileY": 14},
    # ScrollMerchant inside Arcane Scriptorium
    {"archetypeId": 209, "traderProfileId": "scroll_merchant", "roleIndex": 6, "tileX": 20, "tileY": -7},
    # HarborMaster at South Airship Pier entrance
    {"archetypeId": 201, "traderProfileId": None, "roleIndex": 7, "tileX": -2, "tileY": 35},
]

# Multi-tile footprint validation & NPC clear checks
footprint_sizes = {"M": (2, 1), "K": (2, 1), "Z": (1, 2)}
occupied_structs: set[tuple[int, int]] = set()
for wy in range(ORIGIN_Y, ORIGIN_Y + HEIGHT):
    for wx in range(ORIGIN_X, ORIGIN_X + WIDTH):
        ch = get_s(wx, wy)
        if ch in (".", "S", "W", "P", "B"):
            continue
        w, h = footprint_sizes.get(ch, (1, 1))
        for dy in range(h):
            for dx in range(w):
                cell = (wx + dx, wy + dy)
                if dx > 0 or dy > 0:
                    existing = get_s(cell[0], cell[1])
                    assert existing in (".", "S", "W", "P", "B"), (
                        f"Multi-tile structure {ch} at ({wx},{wy}) overlaps '{existing}' at {cell}"
                    )
                assert cell not in occupied_structs, f"Overlapping structure at {cell}"
                occupied_structs.add(cell)

assert get_t(0, 0) == "p" and get_f(0, 0) == "S", "(0,0) invariant failed"
assert get_t(0, 41) == "p" and get_f(0, 41) == "P" and get_s(0, 41) == "A", "(0,41) invariant failed"
assert get_s(-19, 14) == "." and get_f(-19, 14) == "S", "(-19,14) beside MasterBlacksmith must be clear stone floor"

# Verify waterfall cliff edges exist at South-West and South-East spillways AND North H3->H2 spring
h3_falls = sum(1 for wx in range(-5, 6) if get_t(wx, -34) == "W" and get_t(wx, -33) == "w")
south_falls = sum(
    1
    for wx in range(-20, 21)
    for wy in range(28, 38)
    if get_t(wx, wy) == "w" and get_t(wx, wy + 1) == "."
)
assert h3_falls >= 5, f"Expected H3->H2 northern spring cascade, found {h3_falls}"
assert south_falls >= 4, f"Expected SW/SE sky waterfall spillways, found {south_falls}"

# Walkability BFS from spawn (0, 0) on HeightLevel 2
solid_structs = {"#", "=", "R", "M", "F", "K", "V", "C", "T", "H", "X", "Z", "f", "U"}
solid_props = {"O", "K", "I", "r", "J", "L", "Q", "Y", "G"}

def is_walkable_h2(wx: int, wy: int) -> bool:
    t = get_t(wx, wy)
    f = get_f(wx, wy)
    if t == ".":
        if f != "B":
            return False
    elif t not in ("g", "b", "p", "w"):
        return False
    if t == "w" and f not in ("B", "P", "S"):
        return False
    if (wx, wy) in occupied_structs and get_s(wx, wy) not in ("D", "d", "A"):
        return False
    if get_s(wx, wy) in solid_structs:
        return False
    if get_p(wx, wy) in solid_props:
        return False
    return True

visited: set[tuple[int, int]] = set()
queue = deque([(0, 0)])
visited.add((0, 0))
while queue:
    cx, cy = queue.popleft()
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        nx, ny = cx + dx, cy + dy
        if (nx, ny) not in visited and is_walkable_h2(nx, ny):
            visited.add((nx, ny))
            queue.append((nx, ny))

assert (0, 41) in visited, "Airship Balloon dock (0,41) must be reachable on foot from spawn (0,0)"
assert (42, -23) in visited or (41, -24) in visited, "Moonwatch Sanctuary Isle must be reachable on foot"
assert all(get_t(bx, by) == "." and get_f(bx, by) == "B" for bx in range(26, 35) for by in (-25, -24, -23)), (
    "Moonwatch Sky Bridge must span open SkyAbyss chasm"
)
for npc in npcs:
    nx, ny = npc["tileX"], npc["tileY"]
    assert is_walkable_h2(nx, ny), f"NPC {npc} at ({nx},{ny}) is not walkable"
    assert (nx, ny) in visited, f"NPC {npc} at ({nx},{ny}) is not reachable from spawn"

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
        "c": {"biome": "AlpinePeaks", "height": 3, "solid": False},
        "W": {"biome": "ShallowWater", "height": 3, "solid": False},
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
        "U": "Furnace",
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
        "J": {"type": "BirchTree", "scale": 1.0},
        "L": {"type": "WillowTree", "scale": 1.0},
        "Q": {"type": "AncientShrine", "scale": 1.0},
        "Y": {"type": "CrystalCluster", "scale": 1.0},
        "G": {"type": "GlacialCrystal", "scale": 1.0},
        "r": {"type": "Boulder", "scale": 1.0},
        "s": {"type": "LooseStones", "scale": 0.9},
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
print(
    f"Generated {out_path}: {WIDTH}x{HEIGHT}, {len(npcs)} NPCs, "
    f"h3_falls={h3_falls}, south_falls={south_falls}, reachable_tiles={len(visited)}"
)
