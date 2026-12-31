// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Caverns.Motherlodes;

/// <summary>
/// Decides whether a mine has a motherlode and where it stands (ADR-194 D7): in the ore alcove farthest from the ladder on
/// the way, with room round it. Tiles are counted from the pocket's corner.
/// </summary>
internal static class MotherlodeSelector
{
    /// <summary>How much floor the mass needs round its middle tile.</summary>
    private const int Room = 2;

    public static bool TrySelect(
        ulong pocketSeed, in CarvedPocket pocket, MineCatalog mines, CavernWays ways, out (int X, int Y) tile, out MapPropKind ore)
    {
        (CaveEntranceSite site, CavernFloor floor, CavernLayout layout) = pocket;
        tile = default;
        ore = mines[mines.KindOf(site.SurfaceBiome)].OresAt(site.ZoneTier).Motherlode;
        if (ore == MapPropKind.None ||
            SpatialHash.Hash(pocketSeed, 0x10DE, 1) % 100UL >= (ulong)mines.MotherlodeChancePercent)
        {
            return false;
        }

        int farthest = -1;
        foreach (CavernChamber chamber in layout.Chambers)
        {
            if (chamber.Kind == CavernChamberKind.OreAlcove &&
                TryStand(floor, chamber, out (int X, int Y) found) &&
                ways.StepsTo(found) > farthest)
            {
                farthest = ways.StepsTo(found);
                tile = found;
            }
        }

        return farthest >= 0;
    }

    // Towards the back of the alcove, where there is room for a mass three tiles wide and a way round it.
    private static bool TryStand(CavernFloor floor, CavernChamber chamber, out (int X, int Y) tile)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        float length = MathF.Max(1f, MathF.Sqrt((chamber.LocalX * chamber.LocalX) + (chamber.LocalY * chamber.LocalY)));
        float back = MathF.Min(chamber.RadiusX, chamber.RadiusY) * 0.35f;
        int originX = HalfExtent + (int)MathF.Round(chamber.LocalX + (chamber.LocalX / length * back));
        int originY = HalfExtent + (int)MathF.Round(chamber.LocalY + (chamber.LocalY / length * back));
        for (int radius = 0; radius <= 6; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int x = originX + dx;
                    int y = originY + dy;
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == radius &&
                        floor.HasFloorMargin(x, y, Room) &&
                        IsLevel(floor, x, y))
                    {
                        tile = (x, y);
                        return true;
                    }
                }
            }
        }

        tile = default;
        return false;
    }

    private static bool IsLevel(CavernFloor floor, int x, int y)
    {
        byte height = floor.HeightAt(x, y);
        for (int dy = -Room; dy <= Room; dy++)
        {
            for (int dx = -Room; dx <= Room; dx++)
            {
                if (floor.HeightAt(x + dx, y + dy) != height)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
