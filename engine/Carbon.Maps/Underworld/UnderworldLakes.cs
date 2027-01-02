// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Underworld;

/// <summary>
/// The round lakes of the Sunless Shore (ADR-227 D6): at most one to each square of a lattice, whole even where the shore
/// ends, deep in the middle and shallow round the rim.
/// </summary>
internal sealed class UnderworldLakes
{
    private const int Spacing = 48;
    private const int MinRadius = 7;
    private const int MaxRadius = 17;
    private const int ShallowTiles = 3;
    private const int ChancePercent = 75;
    private const ulong Salt = 0x63B0F5C82E19D47AUL;

    private readonly ulong _seed;
    private readonly UnderworldRegions _regions;

    public UnderworldLakes(ulong seed, UnderworldRegions regions)
    {
        _seed = seed ^ Salt;
        _regions = regions;
    }

    public bool TryGetWater(int tileX, int tileY, out UnderworldSoil water)
    {
        int cellX = DeterministicMath.FloorDiv(tileX, Spacing);
        int cellY = DeterministicMath.FloorDiv(tileY, Spacing);
        int best = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                ulong hash = SpatialHash.Hash(_seed, cellX + dx, cellY + dy);
                if (hash % 100UL >= ChancePercent)
                {
                    continue;
                }

                int x = ((cellX + dx) * Spacing) + (int)((hash >> 8) % Spacing);
                int y = ((cellY + dy) * Spacing) + (int)((hash >> 24) % Spacing);
                int radius = MinRadius + (int)((hash >> 40) % (MaxRadius - MinRadius));
                int apart = ((tileX - x) * (tileX - x)) + ((tileY - y) * (tileY - y));
                if (apart > radius * radius || _regions.RegionAt(x, y) != UnderworldRegion.SunlessShore)
                {
                    continue;
                }

                int inner = radius - ShallowTiles;
                best = apart <= inner * inner ? 2 : System.Math.Max(best, 1);
            }
        }

        water = best == 2 ? UnderworldSoil.DeepWater : UnderworldSoil.ShallowWater;
        return best > 0;
    }
}
