// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Settlements;

/// <summary>
/// Fixed non-procedural building templates (market stalls, village plazas, and stone shrines).
/// </summary>
internal static class VillagePrefabTemplates
{
    // A covered 5x4 market pavilion on the square: 4 corner roof pillars, a 2x1 market stall, crate and merchant behind it.
    public static VillageBuildingTemplate Stall(ulong seed)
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
            new(StructureType.MarketStall, mirror ? 2 : 1, 1, StructureRotation.North),
            new(StructureType.WoodChest, mirror ? 4 : 0, 2, StructureRotation.North),
        ];
        return new VillageBuildingTemplate("stall", VillageBuildingRole.Stall, W, H, cells, furniture, (mirror ? 2 : 1, 0), 0);
    }

    // A 5x5 central village plaza built strictly from standard blocks: paved floor, 4 corner roof pillars, campfire, tables, guard spot.
    public static VillageBuildingTemplate Plaza()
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
            new(StructureType.Campfire, 2, 1, StructureRotation.North),
            new(StructureType.WoodTable, 1, 3, StructureRotation.North),
            new(StructureType.WoodTable, 3, 3, StructureRotation.North),
        ];
        return new VillageBuildingTemplate("plaza", VillageBuildingRole.Plaza, W, H, cells, furniture, (2, 2), 0);
    }

    // A 7x9 mountain stone sanctuary built strictly from standard blocks: 7x7 stone chamber + 2-row pillared forecourt with braziers.
    public static VillageBuildingTemplate Shrine()
    {
        const int W = 7;
        const int BodyH = 7;
        const int H = 9;
        char[] cells = new char[W * H];
        for (int y = 0; y < BodyH; y++)
        {
            for (int x = 0; x < W; x++)
            {
                bool edge = x == 0 || y == 0 || x == W - 1 || y == BodyH - 1;
                cells[(y * W) + x] = edge ? VillageBuildingTemplate.WallCell : VillageBuildingTemplate.FloorCell;
            }
        }

        cells[((BodyH - 1) * W) + (W / 2)] = VillageBuildingTemplate.DoorCell;
        for (int y = BodyH; y < H; y++)
        {
            for (int x = 0; x < W; x++)
            {
                cells[(y * W) + x] = VillageBuildingTemplate.YardCell;
            }
        }

        cells[((H - 1) * W) + 1] = VillageBuildingTemplate.PillarCell;
        cells[((H - 1) * W) + W - 2] = VillageBuildingTemplate.PillarCell;

        VillageFurniture[] furniture =
        [
            new(StructureType.WoodTable, 3, 2, StructureRotation.North),
            new(StructureType.WoodShelf, 1, 1, StructureRotation.North),
            new(StructureType.WoodShelf, 5, 1, StructureRotation.North),
            new(StructureType.WoodChest, 1, 4, StructureRotation.North),
            new(StructureType.WoodChest, 5, 4, StructureRotation.North),
            new(StructureType.Campfire, 1, 7, StructureRotation.North),
            new(StructureType.Campfire, 5, 7, StructureRotation.North),
        ];
        return new VillageBuildingTemplate("shrine-7x7-sanctuary", VillageBuildingRole.Shrine, W, H, cells, furniture, (3, 3), 1);
    }
}
