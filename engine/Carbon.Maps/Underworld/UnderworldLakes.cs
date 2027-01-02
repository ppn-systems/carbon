// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Maps.Noise;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Underworld;

/// <summary>
/// The lakes and pools of the underworld (ADR-227 D6). Each square of a lattice holds at most one lake: of lava in the
/// Sea of Fire, of water elsewhere and largest on the Sunless Shore, deep in the middle and shallow round the rim. A lake is
/// a round body with one or two lobes grown to it, some great ones with an island, and its whole outline is pushed about, so
/// that it has bays and spits; two lakes that meet are one. The other three lands have a few small pools of lava besides. A tile of the Sea of Fire never holds water, and a lake of lava ends
/// where that sea does. A lake that meets the border of that sea stops short of it in a ragged shore of its own.
/// </summary>
internal sealed class UnderworldLakes
{
    private const int LakeSpacing = 48;
    private const int PoolSpacing = 40;

    private const int WidestRadius = 16;

    // No tile of a lake lies farther from its place than this, lobes and pushed outline together, so one farther off is
    // passed over before its land is asked. It is less than a square of the lattice.
    private const int WidestReach = 30;
    private const float LakeWarp = 10f;
    private const float PoolWarp = 3f;
    private const float WarpFrequency = 0.055f;

    // A lake this wide may hold an island, one time in so many.
    private const int IslandFrom = 12;
    private const int IslandOneIn = 3;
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
    private const float BodyShare = 0.76f;
    private const float Blend = 4f;
    private const int MaxCachedLakes = 1024;
    private const ulong LakeSalt = 0x63B0F5C82E19D47AUL;
    private const ulong PoolSalt = 0xE1479A0C6D3F82B5UL;

    // The eight ways a lobe may lie, as numbers: no sine of a platform decides a shore.
    private static readonly Vector2[] s_ways =
    [
        new(1f, 0f), new(0.7071f, 0.7071f), new(0f, 1f), new(-0.7071f, 0.7071f),
        new(-1f, 0f), new(-0.7071f, -0.7071f), new(0f, -1f), new(0.7071f, -0.7071f),
    ];

    private readonly ulong _seed;
    private readonly UnderworldRegions _regions;
    private readonly FractalNoise2D _shore;
    private readonly FractalNoise2D _pushX;
    private readonly FractalNoise2D _pushY;
    private readonly SiteCache<Lake> _lakes = new(MaxCachedLakes);

    public UnderworldLakes(ulong seed, UnderworldRegions regions)
    {
        _seed = seed;
        _regions = regions;
        _shore = new FractalNoise2D(seed ^ LakeSalt ^ PoolSalt);
        _pushX = new FractalNoise2D(seed ^ LakeSalt ^ 0x9E3779B97F4A7C15UL);
        _pushY = new FractalNoise2D(seed ^ PoolSalt ^ 0x94D049BB133111EBUL);
    }

    /// <summary>Gets what fills a tile of the given land, when a lake or a pool covers it.</summary>
    /// <remarks><paramref name="seaBorder"/> is how far the tile lies from the border of the Sea of Fire.</remarks>
    public bool TryGet(int tileX, int tileY, UnderworldRegion region, float seaBorder, out UnderworldSoil soil)
    {
        // The noise that bends the shores is read only beside a lake or a pool, and once for both.
        Vector2? pushed = null;
        if (this.TryGetLake(tileX, tileY, region, seaBorder, ref pushed, out soil))
        {
            return true;
        }

        soil = UnderworldSoil.Lava;
        return region != UnderworldRegion.SeaOfFire && this.IsInPool(tileX, tileY, ref pushed);
    }

    private bool TryGetLake(
        int tileX, int tileY, UnderworldRegion region, float seaBorder, ref Vector2? pushed, out UnderworldSoil soil)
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
                // Where its lake would lie is a hash; only a near one is worth looking up.
                ulong hash = SpatialHash.Hash(_seed ^ LakeSalt, cellX + dx, cellY + dy);
                int x = ((cellX + dx) * LakeSpacing) + (int)((hash >> 8) % LakeSpacing);
                int y = ((cellY + dy) * LakeSpacing) + (int)((hash >> 24) % LakeSpacing);
                int apart = ((tileX - x) * (tileX - x)) + ((tileY - y) * (tileY - y));
                if (apart > WidestReach * WidestReach)
                {
                    continue;
                }

                Lake lake = this.LakeOf(cellX + dx, cellY + dy);

                // Its lobes reach half its radius past its body, and the noise half its push.
                float reach = (lake.Radius * 1.5f) + (LakeWarp * 0.5f);
                if (lake.Radius == 0 || lake.Burning != burning || apart > reach * reach)
                {
                    continue;
                }

                // The noise is read only beside a lake, and once.
                pushed ??= this.Push(tileX, tileY);
                Vector2 looked = new Vector2(tileX - lake.X, tileY - lake.Y) + (pushed.Value * LakeWarp);
                inside = Grown(inside, LakeDepth(looked, lake.Radius, lake.Draw));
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

    private Lake LakeOf(int cellX, int cellY) => _lakes.TryGet(cellX, cellY, out Lake kept) ? kept : this.Lay(cellX, cellY);

    // Apart from LakeOf so that its closure is allocated only on a miss.
    private Lake Lay(int cellX, int cellY) => _lakes.GetOrCompute(cellX, cellY, () =>
    {
        ulong hash = SpatialHash.Hash(_seed ^ LakeSalt, cellX, cellY);
        int x = (cellX * LakeSpacing) + (int)((hash >> 8) % LakeSpacing);
        int y = (cellY * LakeSpacing) + (int)((hash >> 24) % LakeSpacing);
        UnderworldRegion of = _regions.RegionAt(x, y);
        (int chance, int least, int most) = ShapeOf(of);
        int radius = hash % 100UL >= (ulong)chance ? 0 : least + (int)((hash >> 40) % (ulong)(most - least + 1));
        return new Lake(x, y, radius, of == UnderworldRegion.SeaOfFire, SpatialHash.Hash(hash, cellX, cellY));
    });

    // Two shapes grown into one, with no sharp nook where they meet.
    private static float Grown(float one, float other)
    {
        float near = MathF.Max(0f, Blend - MathF.Abs(one - other)) / Blend;
        return MathF.Max(one, other) + (near * near * Blend * 0.25f);
    }

    private bool IsInPool(int tileX, int tileY, ref Vector2? pushed)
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
                float reach = (radius * 1.5f) + (PoolWarp * 0.5f);
                if (((tileX - x) * (tileX - x)) + ((tileY - y) * (tileY - y)) > reach * reach)
                {
                    continue;
                }

                pushed ??= this.Push(tileX, tileY);
                Vector2 from = new Vector2(tileX - x, tileY - y) + (pushed.Value * PoolWarp);
                Vector2 side = s_ways[(int)((hash >> 48) % (ulong)s_ways.Length)] * (radius * 0.9f);
                if (Grown((radius * 0.76f) - from.Length(), (radius * 0.52f) - (from - side).Length()) >= 0f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Which way a tile's look into a lake is pushed, up to half each way: slow noise, which is what bends every shore.
    private Vector2 Push(int tileX, int tileY) => new(
        _pushX.Evaluate(tileX * WarpFrequency, tileY * WarpFrequency, octaves: 1) - 0.5f,
        _pushY.Evaluate(tileX * WarpFrequency, tileY * WarpFrequency, octaves: 1) - 0.5f);

    // How deep inside a lake a point lies: its round body, one or two lobes grown to it and, in a great one, an island.
    private static float LakeDepth(Vector2 from, int radius, ulong hash)
    {
        float inside = (radius * BodyShare) - from.Length();
        int lobes = 1 + (int)(hash % 2UL);
        for (int lobe = 0; lobe < lobes; lobe++)
        {
            ulong bits = hash >> (8 + (lobe * 16));
            Vector2 way = s_ways[(int)(bits % (ulong)s_ways.Length)];
            float out1 = radius * (0.7f + ((bits >> 4) % 8UL * 0.05f));
            float wide = radius * (0.33f + ((bits >> 8) % 8UL * 0.027f));
            inside = Grown(inside, wide - (from - (way * out1)).Length());
        }

        if (radius >= IslandFrom && (hash >> 40) % IslandOneIn == 0)
        {
            Vector2 middle = s_ways[(int)((hash >> 44) % (ulong)s_ways.Length)] * (radius * 0.3f);
            inside = MathF.Min(inside, (from - middle).Length() - (4f + ((hash >> 52) % 2UL)));
        }

        return inside;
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

    // The lake of one square of the lattice; none where its radius is 0.
    private readonly record struct Lake(int X, int Y, int Radius, bool Burning, ulong Draw);
}
