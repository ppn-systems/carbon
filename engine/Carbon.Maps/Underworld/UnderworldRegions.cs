// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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

    public UnderworldRegion RegionAt(int tileX, int tileY) => this.RegionAt(tileX, tileY, out _);

    /// <summary>
    /// Gets about how many tiles a tile lies from the border of the Sea of Fire, measured as the ragged border runs: the
    /// rough answer of <see cref="RegionAt(int, int, out float)"/> over how fast it changes round the tile. It costs two
    /// more readings of the lands.
    /// </summary>
    public float SeaDistanceAt(int tileX, int tileY)
    {
        float here = this.SignedBorderAt(tileX, tileY);
        float east = this.SignedBorderAt(tileX + 1, tileY) - here;
        float south = this.SignedBorderAt(tileX, tileY + 1) - here;
        return MathF.Abs(here) / MathF.Max(0.5f, MathF.Sqrt((east * east) + (south * south)));
    }

    // Below zero inside the Sea of Fire, so that it changes evenly across its border.
    private float SignedBorderAt(int tileX, int tileY)
    {
        UnderworldRegion land = this.RegionAt(tileX, tileY, out float border);
        return land == UnderworldRegion.SeaOfFire ? -border : border;
    }

    /// <summary>
    /// Gets the land of a tile, and about how many tiles off the Sea of Fire begins or, for a tile of that sea, how many
    /// off it ends.
    /// </summary>
    public UnderworldRegion RegionAt(int tileX, int tileY, out float seaBorder)
    {
        float x = tileX + ((_warpX.Evaluate(tileX * WarpFrequency, tileY * WarpFrequency, octaves: 3) - 0.5f) * 2f * WarpTiles);
        float y = tileY + ((_warpY.Evaluate(tileX * WarpFrequency, tileY * WarpFrequency, octaves: 3) - 0.5f) * 2f * WarpTiles);
        int cellX = DeterministicMath.FloorDiv(tileX, Spacing);
        int cellY = DeterministicMath.FloorDiv(tileY, Spacing);
        Site burning = Site.None;
        Site other = Site.None;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                ulong hash = SpatialHash.Hash(_seed, cellX + dx, cellY + dy);
                float siteX = ((cellX + dx) * Spacing) + (int)(hash % Spacing);
                float siteY = ((cellY + dy) * Spacing) + (int)((hash >> 16) % Spacing);
                float away = ((x - siteX) * (x - siteX)) + ((y - siteY) * (y - siteY));
                Site site = new(away, (UnderworldRegion)((hash >> 40) & 3UL));
                if (site.Land == UnderworldRegion.SeaOfFire)
                {
                    burning = away < burning.Away ? site : burning;
                }
                else
                {
                    other = away < other.Away ? site : other;
                }
            }
        }

        (Site near, Site far) = burning.Away < other.Away ? (burning, other) : (other, burning);

        // Half of how much nearer the one kind is than the other: nothing on the border, and it changes without a jump as
        // one site takes over from another. Where the sites around hold one kind only, no border is near.
        seaBorder = far.Away == float.MaxValue ? float.MaxValue : (MathF.Sqrt(far.Away) - MathF.Sqrt(near.Away)) * 0.5f;
        return near.Land;
    }

    private readonly record struct Site(float Away, UnderworldRegion Land)
    {
        public static Site None => new(float.MaxValue, default);
    }
}
