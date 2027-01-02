"""The ground of the four regions, biomes 16 to 19, in tile space [0..32]."""

from .shapes import capsule, dot, dump, line, oval, path, poly, wander


def bent(shape):
    shape["bend"] = True
    return shape


def layer(ident, chance, variants, count=1, field=None, jitter=True):
    out = {"id": ident}
    if field:
        out["field"] = field
    out.update(chance=chance, maxCount=count, placement="any", jitter=jitter,
               variants=[{"shapes": v} for v in variants])
    return out


def biome(folder, number, ident, name, colours, cliff, details, surface, decals, percent=16):
    ground, minimap = colours
    base, strata, shade = cliff
    dump(folder / f"{ident}.cvg.json", {
        "schemaVersion": 2, "biomeId": number, "id": ident, "displayName": name, "groundColor": ground,
        "minimapColor": minimap, "cliffBase": base, "cliffStrata": strata, "cliffShadow": shade,
        "detailChancePercent": percent, "palette": {}, "detailVariants": [{"shapes": d} for d in details],
        "surface": surface, "decals": decals})


def surface(pattern, colors, accent=None, scale=1.0, variation=0.07, grain=0.05):
    out = {"pattern": pattern, "colors": colors, "scale": scale, "variation": variation, "grain": grain}
    if accent:
        out["accent"] = accent
    return out


def thread(points, halo, core):
    """A thread of light in the soil: a soft wide line under a fine bright one, a rootlet off its middle."""
    run = wander(points, str(points), 1.1)
    x, y = run[len(run) // 2]
    twig = [(x, y), (x + 1.8, y - 2.6), (x + 4.2, y - 3.4)]
    return path(run, 2.6, halo) + path(run, 0.8, core) + path(twig, 0.6, core)


def cap_seed(x, y, r, colour, core):
    return [oval(x, y, r * 2.2, r * 1.4, "#4FE8D622"), oval(x, y, r, r * 0.74, colour, "#0A1F22", 0.7),
            dot(x - r * 0.25, y - r * 0.2, r * 0.32, core)]


def tuft(x, y, dark, light):
    return [bent(line(x, y, x - 3.2, y - 4.2, 1.1, dark)), bent(line(x + 1, y, x + 1.4, y - 5.6, 1.2, light)),
            bent(line(x + 2, y, x + 5, y - 3.6, 1.1, dark))]


def glowcap(folder):
    halo, core = "#3FE0D020", "#7FE8DA80"
    biome(
        folder, 16, "glowcap_forest", "Glowcap Forest", ("#1C3B3B", "#2F7A74"), ("#30545A", "#223E45", "#0B191E"),
        [
            [*cap_seed(14, 18, 2.6, "#2FA8A2", "#D6FFF6"), *cap_seed(19, 16, 1.8, "#2F8FB0", "#D6F2FF"),
             *cap_seed(17.5, 20.5, 1.3, "#2FA8A2", "#D6FFF6")],
            [*tuft(12, 20, "#2E6A66", "#3F8C82"), *tuft(18, 18, "#2A5C60", "#4AA092")],
            [oval(15, 17, 6.5, 3.6, "#2E5F52A0"), oval(18, 18.5, 4, 2.4, "#3B7562A0"), dot(13, 16, 0.8, "#8FF5E4A0"),
             dot(19, 17.5, 0.6, "#8FF5E4A0")],
            [poly([(10, 19), (12.5, 16), (16, 16.5), (16.5, 19.5), (12, 20.5)], "#3A4A52", "#101C22", 0.8),
             oval(13, 16.8, 2.4, 1.0, "#3F8C72C0")],
        ],
        surface("patches", ["#142B2E", "#1C3B3B", "#244A45", "#1A3640"], scale=0.8, variation=0.08),
        [
            layer("moss", 0.34, [
                [oval(13, 16, 7, 4, "#2A5E5266"), oval(19, 18, 5, 3, "#35705C66")],
                [oval(17, 15, 8, 4.5, "#123033A0"), oval(11, 18, 4, 2.6, "#1C454466")],
            ], count=2),
            layer("threads", 0.17, [
                thread([(2.5, 19), (7, 16.5), (11, 17), (15, 20), (21, 21), (25, 18), (29.5, 18.5)], halo, core),
                thread([(9, 3), (11, 9), (16, 12), (17, 18), (14, 23), (17, 30)], halo, core) + [dot(17, 30, 1.0, core)],
                thread([(3, 6), (8, 12), (14, 13), (20, 17), (22, 23), (29, 27)], halo, core),
                thread([(29, 7), (23, 9), (20, 14), (13, 16), (10, 22), (3, 25)], halo, core) + [dot(29, 7, 1.0, core)],
                thread([(5, 15), (12, 11), (18, 12), (26, 8)], halo, core),
            ]),
            layer("tufts", 0.2, [tuft(14, 20, "#2E6A66", "#47A394"), tuft(17, 22, "#285A62", "#3B8AA0")],
                  count=2, field="flora"),
            layer("motes", 0.16, [
                [dot(12, 14, 0.8, "#BFFFF0C0"), dot(12, 14, 2.2, "#4FE8D62A")],
                [dot(20, 19, 0.6, "#BFE8FFC0"), dot(9, 22, 0.5, "#BFFFF090")],
            ]),
            layer("buttons", 0.07, [
                [*cap_seed(13, 18, 2.4, "#27A0A0", "#D6FFF6"), *cap_seed(18, 20, 1.6, "#2F86B8", "#D6F2FF")],
                [*cap_seed(17, 16, 2.0, "#2FAE8A", "#E2FFF0")],
            ], field="flora"),
        ])


def shore(folder):
    def wet_stone(x, y, rx, ry):
        return [oval(x + rx * 0.2, y + ry * 0.5, rx * 1.1, ry * 0.8, "#181C2448"),
                poly([(x - rx, y + ry * 0.2), (x - rx * 0.6, y - ry * 0.8), (x + rx * 0.3, y - ry),
                      (x + rx, y - ry * 0.2), (x + rx * 0.7, y + ry * 0.7), (x - rx * 0.4, y + ry * 0.8)],
                     "#363C47", "#181C25", 0.8),
                poly([(x - rx * 0.6, y - ry * 0.55), (x + rx * 0.25, y - ry * 0.75), (x + rx * 0.4, y - ry * 0.2),
                      (x - rx * 0.4, y - ry * 0.05)], "#58636F")]

    biome(
        folder, 17, "sunless_shore", "Sunless Shore", ("#65665F", "#8F8D7E"), ("#2D343F", "#1F252F", "#0A0D13"),
        [
            [*wet_stone(13, 18, 4.6, 3), *wet_stone(20, 20, 2.6, 1.8)],
            [poly([(11, 19), (12, 15.5), (15, 14.5), (17, 17), (15, 20)], "#D8CBB8", "#4A4640", 0.8),
             line(12.5, 16, 15, 19, 0.6, "#8E8272"), line(14.5, 15.2, 15.5, 18.8, 0.6, "#8E8272"),
             dot(20, 18, 1.2, "#E8E0D0")],
            [*path([(6, 17), (11, 15.5), (17, 17), (23, 15.5), (27, 17)], 1.0, "#8A897C90"),
             *path([(9, 21), (14, 19.8), (20, 21), (24, 20)], 0.9, "#4A4C4A90")],
            [capsule(10, 18, 19, 15, 2.4, "#9C9686", "#3E3C38", 0.8), capsule(15, 16.4, 17.5, 19.5, 1.4, "#9C9686")],
        ],
        surface("patches", ["#54575A", "#65665F", "#74736A", "#5B5F5E"], scale=0.9, variation=0.05, grain=0.09),
        [
            layer("ripples", 0.3, [
                [*path([(5, 14), (10, 12.5), (16, 14), (22, 12.5), (27, 14)], 1.2, "#8C8B7E70"),
                 *path([(5, 15.4), (10, 13.9), (16, 15.4), (22, 13.9), (27, 15.4)], 1.0, "#3F424470")],
                [*path([(7, 20), (13, 18.5), (19, 20), (26, 18.5)], 1.2, "#8C8B7E70"),
                 *path([(7, 21.4), (13, 19.9), (19, 21.4), (26, 19.9)], 1.0, "#3F424470")],
            ], count=2),
            layer("damp", 0.16, [
                [oval(15, 16, 10, 6, "#2B323C70"), oval(21, 19, 6, 4, "#2B323C60"), line(11, 13.5, 16, 13, 0.8,
                                                                                       "#A9C4D860")],
                [oval(16, 17, 8, 5, "#28303A80"), line(12, 15, 18, 14.4, 0.8, "#A9C4D860")],
            ], field="drift"),
            layer("stones", 0.12, [
                [*wet_stone(14, 17, 3.6, 2.4), *wet_stone(19.5, 19, 2, 1.4)],
                [*wet_stone(17, 16, 5, 3.2)],
            ], field="litter"),
            layer("pebbles", 0.22, [
                [dot(12, 15, 1.1, "#2C323CD0"), dot(19, 19, 0.8, "#A6A393C0"), dot(16, 22, 0.7, "#2C323CB0")],
                [dot(18, 12, 0.9, "#A6A393C0"), dot(10, 19, 1.3, "#33383FC0")],
            ]),
            layer("shell_bits", 0.06, [
                [poly([(13, 18), (14.5, 15), (17.5, 16), (17, 19)], "#D6C7B4", "#55504A", 0.6),
                 line(14.5, 16, 16.5, 18.5, 0.5, "#8E8272")],
                [oval(16, 17, 2.4, 1.4, "#C9A9A2", "#55504A", 0.6, 25), dot(20, 20, 0.7, "#E8E0D0")],
            ], field="litter"),
        ])


def crystal(folder):
    def spark(x, y, r):
        return [line(x - r, y, x + r, y, 0.6, "#F2EAFFD0"), line(x, y - r, x, y + r, 0.6, "#F2EAFFD0"),
                dot(x, y, r * 0.42, "#FFFFFF"), dot(x, y, r * 1.4, "#C6A8FF30")]

    def vein(points):
        run = wander(points, str(points), 1.0)
        return path(run, 2.8, "#17102A90") + path(run, 1.0, "#9C7BE0C0")

    def chip(x, y, s):
        return [poly([(x - s, y), (x - s * 0.2, y - s * 2.2), (x + s * 0.9, y - s * 0.2), (x, y + s * 0.5)],
                     "#8B68D8", "#170C2E", 0.7),
                poly([(x - s * 0.7, y - s * 0.1), (x - s * 0.2, y - s * 1.8), (x, y)], "#C4AAFA")]

    biome(
        folder, 18, "crystal_forest", "Crystal Forest", ("#362C52", "#7A5CC0"), ("#52437A", "#392D58", "#150E28"),
        [
            [*chip(13, 20, 2.4), *chip(17.5, 21, 1.7), *chip(20, 19, 1.2)],
            [poly([(9, 19), (11, 15), (17, 14), (21, 17), (18, 20.5), (12, 21)], "#453766", "#1A1230", 0.8),
             poly([(11, 16), (16.5, 14.8), (18, 16.5), (12.5, 18)], "#5A4984"), *spark(15, 16.5, 1.8)],
            [*vein([(5, 19), (11, 16), (15, 18), (21, 14), (27, 16)]), *spark(21, 14, 2.4)],
            [*spark(12, 13, 2), *spark(21, 20, 1.4), dot(17, 10, 0.6, "#F2EAFFC0")],
        ],
        surface("rock", ["#2B2343", "#362C52", "#433660", "#31294E"], "#4D3A7C", scale=0.8, variation=0.09),
        [
            layer("plates", 0.3, [
                [*path([(4, 10), (12, 13), (15, 21), (12, 28)], 1.1, "#18102CB0"),
                 *path([(12, 13), (22, 10), (29, 13)], 1.0, "#18102CB0"),
                 *path([(12.8, 13.8), (22, 11), (28, 13.6)], 0.8, "#6A559C70")],
                [*path([(3, 22), (10, 19), (18, 22), (27, 18)], 1.1, "#18102CB0"),
                 *path([(18, 22), (19, 29)], 1.0, "#18102CB0"), *path([(3, 23), (10, 20), (18, 23)], 0.8, "#6A559C70")],
            ], jitter=False),
            layer("veins", 0.12, [
                [*vein([(2.5, 18), (8, 15), (13, 17), (18, 13), (23, 14), (29.5, 10)])],
                [*vein([(6, 4), (9, 10), (15, 13), (16, 20), (22, 22), (26, 29)])],
                [*vein([(3, 10), (10, 11), (15, 17), (22, 18), (28, 25)])],
                [*vein([(28, 5), (22, 10), (21, 16), (13, 20), (11, 26), (4, 28)])],
            ]),
            layer("glitter", 0.2, [
                [*spark(11, 12, 1.8)],
                [*spark(20, 19, 1.3), dot(14, 22, 0.6, "#F2EAFFB0")],
                [dot(9, 17, 0.7, "#FFFFFFB0"), dot(23, 11, 0.5, "#BFE0FFB0"), dot(17, 23, 0.6, "#FFC8F4A0")],
            ], count=2),
            layer("chips", 0.09, [
                [*chip(14, 20, 2), *chip(18, 21, 1.3)],
                [*chip(17, 18, 1.6)],
            ], field="litter"),
        ])


def fire(folder):
    def seam(points, width=1.0):
        # Wide where it gapes, a hair at its ends, with a short split off one side.
        run = wander(points, str(points), 1.5)
        middle = run[len(run) // 4:-len(run) // 4]
        x, y = run[len(run) // 3]
        split = [(x, y), (x - 1.4, y + 3), (x - 0.4, y + 5.6)]
        return path(middle, 5 * width, "#8A1C0834") + path(run, 1.3 * width, "#A82C0AE0") \
            + path(split, 0.9 * width, "#A82C0AE0") + path(middle, 2.3 * width, "#E0500EF0") \
            + path(middle, 0.9 * width, "#FFA832F8")

    def clinker(x, y, r):
        return [poly([(x - r, y), (x - r * 0.5, y - r * 0.8), (x + r * 0.6, y - r * 0.7), (x + r, y + r * 0.2),
                      (x, y + r * 0.6)], "#342A2C", "#0A0607", 0.8),
                line(x - r * 0.5, y - r * 0.55, x + r * 0.5, y - r * 0.5, 0.7, "#5E4B4C")]

    biome(
        folder, 19, "sea_of_fire", "Sea of Fire", ("#1E181A", "#8A3418"), ("#372A2C", "#23191B", "#0C0708"),
        [
            [*clinker(13, 18, 4), *clinker(20, 20, 2.4)],
            [*seam([(8, 19), (13, 16), (17, 18), (23, 15)], 0.8), dot(17, 18, 1.2, "#FFD46A")],
            [oval(15, 17, 5, 3, "#4A404470"), oval(18, 16, 3, 2, "#6A5E6060"), dot(11, 20, 0.7, "#FF8C1AD0"),
             dot(21, 19, 0.5, "#FFD46AD0")],
            [*path([(8, 15), (13, 13), (19, 13.5), (24, 16)], 1.6, "#0A0607C0"),
             *path([(9, 19), (14, 17), (20, 17.5), (23, 20)], 1.4, "#0A0607C0"),
             *path([(9, 17.6), (14, 15.6), (20, 16.1)], 0.8, "#4A383A80")],
        ],
        surface("rock", ["#141012", "#1E181A", "#292022", "#181315"], "#2E1712", scale=0.75, variation=0.08),
        [
            layer("cracks", 0.16, [
                seam([(2, 19), (7, 16), (11, 17.5), (17, 14), (22, 16), (26, 13.5), (30, 15)]),
                seam([(14, 2), (12, 8), (16, 13), (15, 19), (19, 24), (17, 30)]),
                seam([(4, 27), (9, 24), (11, 18), (17, 16), (19, 10), (26, 7)], 0.85),
                seam([(5, 7), (10, 11), (17, 12), (20, 19), (27, 21), (29, 27)], 0.85),
                seam([(8, 20), (12, 17), (18, 19), (23, 17)], 0.7),
            ]),
            layer("hot_spots", 0.05, [
                [oval(16, 17, 7, 4.4, "#8A1C0850"), oval(16, 17, 4, 2.4, "#E0480CD0"), oval(16, 17, 1.8, 1.1,
                                                                                          "#FFC24A"),
                 *clinker(11, 19, 2.4)],
            ]),
            layer("ropes", 0.2, [
                [*path([(7, 12), (13, 9.5), (20, 10), (25, 13)], 1.5, "#08050690"),
                 *path([(6, 16), (13, 13.5), (20, 14), (26, 17)], 1.5, "#08050690"),
                 *path([(7, 10.6), (13, 8.1), (20, 8.6)], 0.8, "#4C3A3C80")],
                [*path([(6, 22), (12, 24), (19, 23), (25, 19)], 1.5, "#08050690"),
                 *path([(6, 20.6), (12, 22.6), (19, 21.6)], 0.8, "#4C3A3C80")],
            ]),
            layer("clinkers", 0.12, [
                [*clinker(15, 18, 3.4), *clinker(20, 21, 1.8)],
                [*clinker(16, 16, 2.4)],
            ], field="litter"),
            layer("cinders", 0.16, [
                [dot(12, 13, 0.7, "#FF8C1AD0"), dot(21, 20, 0.5, "#FFD46AC0")],
                [dot(18, 11, 0.5, "#FF6A14C0"), dot(9, 21, 1.0, "#6A5E6080")],
            ]),
        ])


def write(folder):
    for region in (glowcap, shore, crystal, fire):
        region(folder)
