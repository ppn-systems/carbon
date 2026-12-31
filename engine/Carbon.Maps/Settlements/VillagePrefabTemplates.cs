// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Maps.Settlements;

/// <summary>
/// Fixed non-procedural building templates (market stalls, village plazas, specialty markets, and stone shrines).
/// </summary>
internal static class VillagePrefabTemplates
{
    // A covered 5x4 market pavilion on the square: 4 corner roof pillars, a 2x1 market stall, crate and merchant behind it.
    public static VillageBuildingTemplate CreateStall(ulong seed)
    {
        const int W = 5;
        const int H = 4;
        bool mirror = (seed & 1UL) != 0;
        char[] cells = new string(VillageBuildingTemplate.YardCell, W * H).ToCharArray();
        cells[0] = VillageBuildingTemplate.PillarCell;
        cells[W - 1] = VillageBuildingTemplate.PillarCell;
        cells[(H - 1) * W] = VillageBuildingTemplate.PillarCell;
        cells[((H - 1) * W) + W - 1] = VillageBuildingTemplate.PillarCell;
        VillageFurniture[] furniture =
        [
            new(StructureKind.MarketStall, mirror ? 2 : 1, 1, StructureRotation.North),
        ];
        return new VillageBuildingTemplate("stall", VillageBuildingRole.Stall, new VillageFootprint(W, H, cells), furniture, (mirror ? 2 : 1, 0), 0);
    }

    // A 5x5 central village plaza built strictly from standard blocks: paved floor, 4 corner roof pillars, campfire, tables, guard spot.
    public static VillageBuildingTemplate CreatePlaza()
    {
        const int W = 5;
        const int H = 5;
        char[] cells = new string(VillageBuildingTemplate.YardCell, W * H).ToCharArray();
        cells[0] = VillageBuildingTemplate.PillarCell;
        cells[W - 1] = VillageBuildingTemplate.PillarCell;
        cells[(H - 1) * W] = VillageBuildingTemplate.PillarCell;
        cells[((H - 1) * W) + W - 1] = VillageBuildingTemplate.PillarCell;
        VillageFurniture[] furniture =
        [
            new(StructureKind.BountyBoard, 1, 0, StructureRotation.North),
            new(StructureKind.Campfire, 2, 1, StructureRotation.North),
            new(StructureKind.WoodTable, 1, 3, StructureRotation.North),
            new(StructureKind.WoodTable, 3, 3, StructureRotation.North),
        ];
        return new VillageBuildingTemplate("plaza", VillageBuildingRole.Plaza, new VillageFootprint(W, H, cells), furniture, (2, 2), 0);
    }

    // A 7x6 stone ore assay depot: enclosed rear vault with ore chests & assay table, plus a 2-row pillared market counter.
    public static VillageBuildingTemplate CreateOreExchange()
    {
        const int W = 7;
        const int BodyH = 4;
        const int H = 6;
        char[] cells = CreateShellWithApron(W, BodyH, H);
        cells[(H - 1) * W] = VillageBuildingTemplate.PillarCell;
        cells[((H - 1) * W) + W - 1] = VillageBuildingTemplate.PillarCell;

        VillageFurniture[] furniture =
        [
            new(StructureKind.WoodChest, 1, 1, StructureRotation.North),
            new(StructureKind.WoodTable, 3, 1, StructureRotation.North),
            new(StructureKind.WoodShelf, 5, 1, StructureRotation.North),
            new(StructureKind.MarketStall, 1, 5, StructureRotation.North),
        ];
        return new VillageBuildingTemplate("ore-exchange-7x6", VillageBuildingRole.OreExchange, new VillageFootprint(W, H, cells), furniture, (1, 4), 1);
    }

    // A 7x6 grocer/bakery market: enclosed kitchen with stove, shelf & chest, plus a 2-row pillared produce stand.
    public static VillageBuildingTemplate CreateFoodMarket()
    {
        const int W = 7;
        const int BodyH = 4;
        const int H = 6;
        char[] cells = CreateShellWithApron(W, BodyH, H);
        cells[BodyH * W] = VillageBuildingTemplate.PillarCell;
        cells[(BodyH * W) + W - 1] = VillageBuildingTemplate.PillarCell;
        cells[(H - 1) * W] = VillageBuildingTemplate.PillarCell;
        cells[((H - 1) * W) + W - 1] = VillageBuildingTemplate.PillarCell;

        VillageFurniture[] furniture =
        [
            new(StructureKind.Stove, 1, 1, StructureRotation.North),
            new(StructureKind.WoodShelf, 3, 1, StructureRotation.North),
            new(StructureKind.WoodChest, 5, 1, StructureRotation.North),
            new(StructureKind.MarketStall, 1, 5, StructureRotation.North),
            new(StructureKind.WoodTable, 5, 5, StructureRotation.North),
        ];
        return new VillageBuildingTemplate("food-market-7x6", VillageBuildingRole.FoodMarket, new VillageFootprint(W, H, cells), furniture, (1, 4), 1);
    }

    // A 9x11 monumental mountain stone sanctuary: 9x9 stone chamber + 2-row pillared forecourt with flanking pillars & braziers.
    public static VillageBuildingTemplate CreateShrine()
    {
        const int W = 9;
        const int BodyH = 9;
        const int H = 11;
        char[] cells = CreateShellWithApron(W, BodyH, H);
        cells[(BodyH * W) + (W / 2) - 1] = VillageBuildingTemplate.PillarCell;
        cells[(BodyH * W) + (W / 2) + 1] = VillageBuildingTemplate.PillarCell;
        cells[(H - 1) * W] = VillageBuildingTemplate.PillarCell;
        cells[((H - 1) * W) + W - 1] = VillageBuildingTemplate.PillarCell;

        VillageFurniture[] furniture =
        [
            new(StructureKind.WoodShelf, 1, 1, StructureRotation.North),
            new(StructureKind.WoodTable, 4, 1, StructureRotation.North),
            new(StructureKind.WoodShelf, 7, 1, StructureRotation.North),
            new(StructureKind.WoodChest, 1, 5, StructureRotation.North),
            new(StructureKind.WoodChest, 7, 5, StructureRotation.North),
            new(StructureKind.Campfire, 1, 10, StructureRotation.North),
            new(StructureKind.Campfire, 7, 10, StructureRotation.North),
        ];
        return new VillageBuildingTemplate("shrine-9x11-sanctuary", VillageBuildingRole.Shrine, new VillageFootprint(W, H, cells), furniture, (4, 2), 1);
    }

    // A compact 7x9 mountain stone sanctuary fallback for narrow mountain ridges.
    public static VillageBuildingTemplate CreateCompactShrine()
    {
        const int W = 7;
        const int BodyH = 7;
        const int H = 9;
        char[] cells = CreateShellWithApron(W, BodyH, H);
        cells[((H - 1) * W) + 1] = VillageBuildingTemplate.PillarCell;
        cells[((H - 1) * W) + W - 2] = VillageBuildingTemplate.PillarCell;

        VillageFurniture[] furniture =
        [
            new(StructureKind.WoodTable, 3, 2, StructureRotation.North),
            new(StructureKind.WoodShelf, 1, 1, StructureRotation.North),
            new(StructureKind.WoodShelf, 5, 1, StructureRotation.North),
            new(StructureKind.WoodChest, 1, 4, StructureRotation.North),
            new(StructureKind.WoodChest, 5, 4, StructureRotation.North),
            new(StructureKind.Campfire, 1, 7, StructureRotation.North),
            new(StructureKind.Campfire, 5, 7, StructureRotation.North),
        ];
        return new VillageBuildingTemplate("shrine-7x7-sanctuary", VillageBuildingRole.Shrine, new VillageFootprint(W, H, cells), furniture, (3, 3), 1);
    }

    private static char[] CreateShellWithApron(int width, int bodyHeight, int totalHeight)
    {
        char[] cells = new char[width * totalHeight];
        for (int y = 0; y < bodyHeight; y++)
        {
            for (int x = 0; x < width; x++)
            {
                bool edge = x == 0 || y == 0 || x == width - 1 || y == bodyHeight - 1;
                cells[(y * width) + x] = edge ? VillageBuildingTemplate.WallCell : VillageBuildingTemplate.FloorCell;
            }
        }

        cells[((bodyHeight - 1) * width) + (width / 2)] = VillageBuildingTemplate.DoorCell;
        for (int y = bodyHeight; y < totalHeight; y++)
        {
            for (int x = 0; x < width; x++)
            {
                cells[(y * width) + x] = VillageBuildingTemplate.YardCell;
            }
        }

        return cells;
    }
}
