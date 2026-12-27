// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Walks the floor of a carved <see cref="CavernPocketPlan"/> and asks its placers for what stands on each tile
/// (ADR-076, ADR-194).
/// </summary>
internal sealed class CavernPropPopulator(CavernFloor floor, CavernOrePlacer ores, CavernScatterPlacer scatter, CavernTrapPlacer traps)
{
    public void Populate(
        ulong pocketSeed, in CaveEntranceSite site, float tileSize, ReadOnlySpan<(int X, int Y)> keptClear, List<CavernPropEntry> props)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        for (int ly = 2; ly < GridSize - 2; ly++)
        {
            int wy = site.TileY + (ly - HalfExtent);
            for (int lx = 2; lx < GridSize - 2; lx++)
            {
                if (!floor.IsWalkable(lx, ly) || HasAdjacentHeightTransition(floor, lx, ly))
                {
                    continue;
                }

                int wx = site.TileX + (lx - HalfExtent);
                CavernSpot spot = new(lx, ly, wx, wy, !floor.HasFloorMargin(lx, ly, margin: 2), floor.ChamberKindAt(lx, ly));

                // Keep the exit ladder's landing pad and the places of chests and caches clear.
                if (spot.DistanceSqFromLadder <= 20 || IsNearAny(keptClear, lx, ly))
                {
                    continue;
                }

                DeterministicRandom rng = new(SpatialHash.Hash(pocketSeed, wx, wy));
                float roll = rng.NextFloat(0f, 1f);
                CavernStance stance = CavernStance.Draw(in spot, tileSize, ref rng);
                if (ores.TryPlace(in spot, floor, roll, in stance, ref rng, props))
                {
                    continue;
                }

                if (!scatter.TryPlace(in spot, rng.NextFloat(0f, 1f), in stance, props))
                {
                    traps.Place(in spot, rng.NextFloat(0f, 1f), in stance, props);
                }
            }
        }
    }

    private static bool IsNearAny(ReadOnlySpan<(int X, int Y)> places, int x, int y)
    {
        foreach ((int px, int py) in places)
        {
            int dx = x - px;
            int dy = y - py;
            if ((dx * dx) + (dy * dy) <= 9)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasAdjacentHeightTransition(CavernFloor floor, int x, int y)
    {
        byte center = floor.HeightAt(x, y);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dy != 0) && floor.HeightAt(x + dx, y + dy) != center)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
