// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Noise;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Underworld;

/// <summary>
/// Which land of the underworld a tile is of, water and rock included (ADR-227 D6). The lands are drawn from the seed alone
/// and say nothing of the ground above. Each site of a coarse lattice owns what lies nearest it, its borders made ragged by
/// noise.
/// </summary>
internal sealed class UnderworldRegions
{
    /// <summary>The spacing of the sites the lands grow round, in tiles.</summary>
    public const int Spacing = 384;

    private const float WarpTiles = 64f;
    private const float WarpFrequency = 0.011f;
    private const ulong SiteSalt = 0x2E91C6D4A70B5F83UL;

    private readonly ulong _seed;
    private readonly FractalNoise2D _warpX;
    private readonly FractalNoise2D _warpY;

    public UnderworldRegions(ulong seed)
    {
        _seed = seed ^ SiteSalt;
        _warpX = new FractalNoise2D(_seed ^ 0x9E3779B97F4A7C15UL);
        _warpY = new FractalNoise2D(_seed ^ 0xBF58476D1CE4E5B9UL);
    }

    public UnderworldRegion RegionAt(int tileX, int tileY)
    {
        float x = tileX + ((_warpX.Evaluate(tileX * WarpFrequency, tileY * WarpFrequency, octaves: 3) - 0.5f) * 2f * WarpTiles);
        float y = tileY + ((_warpY.Evaluate(tileX * WarpFrequency, tileY * WarpFrequency, octaves: 3) - 0.5f) * 2f * WarpTiles);
        int cellX = DeterministicMath.FloorDiv(tileX, Spacing);
        int cellY = DeterministicMath.FloorDiv(tileY, Spacing);
        float nearest = float.MaxValue;
        ulong owner = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                ulong site = SpatialHash.Hash(_seed, cellX + dx, cellY + dy);
                float awayX = x - ((cellX + dx) * Spacing) - (int)(site % Spacing);
                float awayY = y - ((cellY + dy) * Spacing) - (int)((site >> 16) % Spacing);
                float away = (awayX * awayX) + (awayY * awayY);
                if (away < nearest)
                {
                    nearest = away;
                    owner = site;
                }
            }
        }

        return (UnderworldRegion)((owner >> 40) & 3UL);
    }
}
