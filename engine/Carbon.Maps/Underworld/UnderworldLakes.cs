// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Noise;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Underworld;

/// <summary>
/// The round lakes and pools of the underworld (ADR-227 D6). Each square of a lattice holds at most one lake: of lava in the
/// Sea of Fire, of water elsewhere and largest on the Sunless Shore, deep in the middle and shallow round the rim. The other
/// three lands have a few small pools of lava besides. A tile of the Sea of Fire never holds water, and a lake of lava ends
/// where that sea does. A lake that meets the border of that sea stops short of it in a ragged shore of its own.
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

    // How far short of the Sea of Fire's border a lake stops: at least the first, and up to the second more by noise.
    private const float ShoreLeast = 2f;
    private const float ShoreRagged = 6f;
    private const float ShoreFrequency = 0.06f;

    // Where the rough distance to the border is over this, the true one is not worth asking.
    private const float NearBorder = 64f;
    private const ulong LakeSalt = 0x63B0F5C82E19D47AUL;
    private const ulong PoolSalt = 0xE1479A0C6D3F82B5UL;

    private readonly ulong _seed;
    private readonly UnderworldRegions _regions;
    private readonly FractalNoise2D _shore;

    public UnderworldLakes(ulong seed, UnderworldRegions regions)
    {
        _seed = seed;
        _regions = regions;
        _shore = new FractalNoise2D(seed ^ LakeSalt ^ PoolSalt);
    }

    /// <summary>Gets what fills a tile of the given land, when a lake or a pool covers it.</summary>
    /// <remarks><paramref name="seaBorder"/> is how far the tile lies from the border of the Sea of Fire.</remarks>
    public bool TryGet(int tileX, int tileY, UnderworldRegion region, float seaBorder, out UnderworldSoil soil)
    {
        if (this.TryGetLake(tileX, tileY, region, seaBorder, out soil))
        {
            return true;
        }

        soil = UnderworldSoil.Lava;
        return region != UnderworldRegion.SeaOfFire && this.IsInPool(tileX, tileY);
    }

    private bool TryGetLake(int tileX, int tileY, UnderworldRegion region, float seaBorder, out UnderworldSoil soil)
    {
        bool burning = region == UnderworldRegion.SeaOfFire;
        int cellX = DeterministicMath.FloorDiv(tileX, LakeSpacing);
        int cellY = DeterministicMath.FloorDiv(tileY, LakeSpacing);

        // How many tiles inside its rim the tile lies, in whichever lake it lies deepest.
        float inside = -1f;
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

                inside = MathF.Max(inside, radius - MathF.Sqrt(apart));
            }
        }

        if (inside >= 0f && seaBorder < NearBorder)
        {
            seaBorder = _regions.SeaDistanceAt(tileX, tileY);
            float ragged = _shore.Evaluate(tileX * ShoreFrequency, tileY * ShoreFrequency, octaves: 2);
            inside = MathF.Min(inside, seaBorder - ShoreLeast - (ShoreRagged * ragged));
        }

        soil = burning ? UnderworldSoil.Lava : inside >= ShallowTiles ? UnderworldSoil.DeepWater : UnderworldSoil.ShallowWater;
        return inside >= 0f;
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
