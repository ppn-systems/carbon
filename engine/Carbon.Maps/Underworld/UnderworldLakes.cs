// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Underworld;

/// <summary>
/// The round lakes and pools of the underworld (ADR-227 D6). Each square of a lattice holds at most one lake: of lava in the
/// Sea of Fire, of water elsewhere and largest on the Sunless Shore, deep in the middle and shallow round the rim. The other
/// three lands have a few small pools of lava besides. A tile of the Sea of Fire never holds water, and a lake of lava ends
/// where that sea does.
/// </summary>
internal sealed class UnderworldLakes
{
    private const int LakeSpacing = 48;
    private const int PoolSpacing = 40;

    // No lake is wider, so one farther off than this is passed over before its land is asked.
    private const int WidestRadius = 16;
    private const int ShallowTiles = 3;
    private const int PoolChancePercent = 25;
    private const int PoolMinRadius = 2;
    private const int PoolMaxRadius = 4;
    private const ulong LakeSalt = 0x63B0F5C82E19D47AUL;
    private const ulong PoolSalt = 0xE1479A0C6D3F82B5UL;

    private readonly ulong _seed;
    private readonly UnderworldRegions _regions;

    public UnderworldLakes(ulong seed, UnderworldRegions regions)
    {
        _seed = seed;
        _regions = regions;
    }

    /// <summary>Gets what fills a tile of the given land, when a lake or a pool covers it.</summary>
    public bool TryGet(int tileX, int tileY, UnderworldRegion region, out UnderworldSoil soil)
    {
        if (this.TryGetLake(tileX, tileY, region, out soil))
        {
            return true;
        }

        soil = UnderworldSoil.Lava;
        return region != UnderworldRegion.SeaOfFire && this.IsInPool(tileX, tileY);
    }

    private bool TryGetLake(int tileX, int tileY, UnderworldRegion region, out UnderworldSoil soil)
    {
        bool burning = region == UnderworldRegion.SeaOfFire;
        int cellX = DeterministicMath.FloorDiv(tileX, LakeSpacing);
        int cellY = DeterministicMath.FloorDiv(tileY, LakeSpacing);
        int depth = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                ulong hash = SpatialHash.Hash(_seed ^ LakeSalt, cellX + dx, cellY + dy);
                int x = ((cellX + dx) * LakeSpacing) + (int)((hash >> 8) % LakeSpacing);
                int y = ((cellY + dy) * LakeSpacing) + (int)((hash >> 24) % LakeSpacing);
                int apart = ((tileX - x) * (tileX - x)) + ((tileY - y) * (tileY - y));
                if (apart > WidestRadius * WidestRadius)
                {
                    continue;
                }

                UnderworldRegion of = _regions.RegionAt(x, y);
                (int chance, int least, int most) = ShapeOf(of);
                int radius = least + (int)((hash >> 40) % (ulong)(most - least + 1));
                if (burning != (of == UnderworldRegion.SeaOfFire) || hash % 100UL >= (ulong)chance || apart > radius * radius)
                {
                    continue;
                }

                int inner = radius - ShallowTiles;
                depth = apart <= inner * inner ? 2 : Math.Max(depth, 1);
            }
        }

        soil = burning ? UnderworldSoil.Lava : depth == 2 ? UnderworldSoil.DeepWater : UnderworldSoil.ShallowWater;
        return depth > 0;
    }

    private bool IsInPool(int tileX, int tileY)
    {
        int cellX = DeterministicMath.FloorDiv(tileX, PoolSpacing);
        int cellY = DeterministicMath.FloorDiv(tileY, PoolSpacing);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                ulong hash = SpatialHash.Hash(_seed ^ PoolSalt, cellX + dx, cellY + dy);
                if (hash % 100UL >= PoolChancePercent)
                {
                    continue;
                }

                int x = ((cellX + dx) * PoolSpacing) + (int)((hash >> 8) % PoolSpacing);
                int y = ((cellY + dy) * PoolSpacing) + (int)((hash >> 24) % PoolSpacing);
                int radius = PoolMinRadius + (int)((hash >> 40) % (PoolMaxRadius - PoolMinRadius + 1));
                if (((tileX - x) * (tileX - x)) + ((tileY - y) * (tileY - y)) <= radius * radius)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Chance of a lake in percent, then its least and greatest radius.
    private static (int Chance, int Least, int Most) ShapeOf(UnderworldRegion region) => region switch
    {
        UnderworldRegion.SunlessShore => (75, 10, WidestRadius),
        UnderworldRegion.SeaOfFire => (65, 8, 14),
        UnderworldRegion.GlowcapForest => (50, 5, 9),
        UnderworldRegion.CrystalForest => (50, 5, 9),
        _ => (50, 5, 9),
    };
}
