// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// What a building is by, for its sign, its forge light and what it keeps on its walls: what stands in its rooms, and
/// else the anvil or the stall on the open floor before one of its outer doors, at most <see cref="RowsBeforeDoor"/> rows out on
/// whichever side the door is. Who lives there follows: a smith or a trader by the trade, and else a household where
/// there is a bed or a stove, and nobody where there is neither.
/// </summary>
internal static class HouseTrade
{
    /// <summary>The rows before a door that are looked over.</summary>
    internal const int RowsBeforeDoor = 3;

    /// <summary>Gives every building in view its trade.</summary>
    public static void Read(BuildingGrid grid, HousesInView houses)
    {
        for (int building = 0; building < houses.BuildingCount; building++)
        {
            RoofEmblem inside = RoofEmblem.None;
            RoofEmblem before = RoofEmblem.None;
            int south = -1;
            for (int room = 0; room < houses.RoomCount; room++)
            {
                if (houses.BuildingOf(room) != building)
                {
                    continue;
                }

                inside = Stronger(inside, houses.Room(room).Emblem);
                before = Stronger(before, BeforeDoorsOf(grid, houses, room, houses.BoundsOf(building)));
                south = south < 0 || houses.Room(room).MaxY > houses.Room(south).MaxY ? room : south;
            }

            // One answer for the sign, the forge light and the walls: what stands in the rooms, and else in the yard.
            RoofEmblem trade = inside != RoofEmblem.None ? inside : before;
            houses.SetTrade(building, trade);
            if (inside == RoofEmblem.None && trade != RoofEmblem.None)
            {
                // No room shows it yet, so the southernmost one, whose wall faces the street, hangs the sign.
                houses.HangSign(south, trade);
            }

            MoveIn(grid, houses, building, trade);
        }
    }

    private static void MoveIn(BuildingGrid grid, HousesInView houses, int building, RoofEmblem trade)
    {
        HouseUses use =
            HangsAnInnSign(grid, houses.BoundsOf(building)) ? houses.IsSnowed(building) ? HouseUses.SnowedInn : HouseUses.Inn :
            trade == RoofEmblem.Anvil ? HouseUses.Smithy :
            trade == RoofEmblem.Goods ? HouseUses.Shop :
            SleepsOrCooks(grid, houses, building) ? HouseUses.Home :
            HouseUses.None;
        for (int room = 0; room < houses.RoomCount; room++)
        {
            if (houses.BuildingOf(room) == building)
            {
                houses.MoveIn(room, use);
            }
        }
    }

    // An inn says what it is with its own sign, standing before its front.
    private static bool HangsAnInnSign(BuildingGrid grid, TileBounds building)
    {
        for (int y = building.MaxY + 1; y <= building.MaxY + RowsBeforeDoor; y++)
        {
            for (int x = building.MinX; x <= building.MaxX; x++)
            {
                if (grid.TryGetStructure(x, y, out StructureTile stands) && !stands.IsDestroyed && stands.Type == StructureKind.InnSign)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool SleepsOrCooks(BuildingGrid grid, HousesInView houses, int building)
    {
        for (int room = 0; room < houses.RoomCount; room++)
        {
            if (houses.BuildingOf(room) != building)
            {
                continue;
            }

            if (houses.Room(room).StoveX != int.MinValue)
            {
                return true;
            }

            foreach ((int x, int y) in houses.FloorOf(room))
            {
                if (grid.TryGetStructure(x, y, out StructureTile stands) && !stands.IsDestroyed && stands.Type == StructureKind.WoodBed)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // An anvil says more than a stall.
    private static RoofEmblem Stronger(RoofEmblem a, RoofEmblem b) =>
        a == RoofEmblem.Anvil || b == RoofEmblem.Anvil ? RoofEmblem.Anvil : a != RoofEmblem.None ? a : b;

    // A door is an outer one when no room's floor lies beyond it.
    private static RoofEmblem BeforeDoorsOf(BuildingGrid grid, HousesInView houses, int room, TileBounds building)
    {
        RoofEmblem found = RoofEmblem.None;
        foreach ((int x, int y) in houses.FloorOf(room))
        {
            foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(0, 1), (-1, 0), (1, 0), (0, -1)])
            {
                if (HouseFrontLayout.TryGetDoor(grid, x + dx, y + dy, out _) && !houses.IsFloorTile(x + (2 * dx), y + (2 * dy)))
                {
                    found = Stronger(found, BeforeWall(grid, building, x + dx, y + dy, dx, dy));
                }
            }
        }

        return found;
    }

    // Looks over the ground before the side of the building the door is in, each column as far as the first wall.
    private static RoofEmblem BeforeWall(BuildingGrid grid, TileBounds building, int doorX, int doorY, int dx, int dy)
    {
        RoofEmblem found = RoofEmblem.None;
        int first = dx == 0 ? building.MinX : building.MinY;
        int last = dx == 0 ? building.MaxX : building.MaxY;
        for (int along = first; along <= last; along++)
        {
            for (int row = 1; row <= RowsBeforeDoor; row++)
            {
                int tx = dx == 0 ? along : doorX + (dx * row);
                int ty = dx == 0 ? doorY + (dy * row) : along;
                if (grid.IsRoomBoundaryAt(tx, ty))
                {
                    break;
                }

                if (grid.TryGetStructure(tx, ty, out StructureTile stands) && !stands.IsDestroyed)
                {
                    found = Stronger(found, Told(stands.Type));
                }
            }
        }

        return found;
    }

    private static RoofEmblem Told(StructureKind kind) =>
        kind == StructureKind.ForgeAnvil ? RoofEmblem.Anvil :
        kind == StructureKind.MarketStall ? RoofEmblem.Goods :
        RoofEmblem.None;
}
