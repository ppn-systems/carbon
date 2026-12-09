// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;
using Carbon.Maps.Hydrology.Rivers;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// Places points of interest where people would actually settle, from the generated terrain:
/// villages on flat fertile lowland near (not on) a river and shrines on mountain summits.
/// </summary>
/// <remarks>
/// The world is divided into sites of <see cref="SiteSize"/> tiles. Each site examines a fixed set of
/// hashed candidate tiles, scores every candidate for every kind, and keeps the best one, so the result
/// is deterministic and independent of the order in which chunks are generated. Sites hold at most one
/// point of interest, and only some sites hold one. A site's point of interest also gives way to a nearer one than
/// <see cref="MinSpacing"/> in a neighbouring site of higher priority (a fixed per-site hash), which spaces settlements
/// like a Poisson-disk sample without any global state.
/// </remarks>
public sealed class PointOfInterestResolver
{
    /// <summary>Edge of a site in tiles.</summary>
    public const int SiteSize = 320;

    /// <summary>
    /// Distance from a site's edge to any point of interest centre. Larger than every footprint
    /// (radius ≤ 36 tiles, structures inside it), so a point of interest never reaches into another site.
    /// </summary>
    public const int SiteMargin = 44;

    // Landmarks at least this big are villages: they are placed only where their plot ring is mostly dry.
    private const int VillageRadius = 24;

    /// <summary>Points of interest in neighbouring sites closer than this many tiles keep only the higher-priority one.</summary>
    public const int MinSpacing = 200;

    // Share of sites (out of 256) that look for a settlement at all.
    private const uint SettleChance = 150;

    private const int Candidates = 40;

    // Of the 49 flatness samples, this many must share the candidate's biome.
    private const int MinSameBiomeSamples = 42;
    private const int MaxCachedSites = 2048;

    private static readonly int s_maxLandmarkRadius = ComputeMaxLandmarkRadius();

    private readonly ulong _seed;
    private readonly StructureCatalog _structures;
    private readonly ITileSource _tiles;
    private readonly IRiverDistanceSource _rivers;
    private readonly ConcurrentDictionary<long, PointOfInterest> _sites = new();
    private readonly ConcurrentQueue<long> _siteOrder = new();
    private readonly ConcurrentDictionary<long, PointOfInterest> _candidates = new();
    private readonly ConcurrentQueue<long> _candidateOrder = new();
    private readonly ConcurrentDictionary<long, LandmarkLayout> _layouts = new();
    private readonly ConcurrentQueue<long> _layoutOrder = new();

    /// <summary>Initializes a new instance of the <see cref="PointOfInterestResolver"/> class.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="tiles">Pure tile sampler.</param>
    /// <param name="rivers">Width-scaled distance to rivers and lakes.</param>
    /// <param name="structures">Building catalog whose footprints size village furniture.</param>
    public PointOfInterestResolver(ulong seed, ITileSource tiles, IRiverDistanceSource rivers, StructureCatalog structures)
    {
        _seed = seed;
        _structures = structures ?? throw new ArgumentNullException(nameof(structures));
        _tiles = tiles ?? throw new ArgumentNullException(nameof(tiles));
        _rivers = rivers ?? throw new ArgumentNullException(nameof(rivers));
    }

    /// <summary>Gets the point of interest of a site, or one with <see cref="PointOfInterestKind.None"/>.</summary>
    public PointOfInterest GetSite(int siteX, int siteY)
    {
        long key = ((long)siteX << 32) | (uint)siteY;
        if (_sites.TryGetValue(key, out PointOfInterest cached))
        {
            return cached;
        }

        TrimQueue(_sites, _siteOrder, MaxCachedSites);
        PointOfInterest poi = this.Space(siteX, siteY);
        if (_sites.TryAdd(key, poi))
        {
            _siteOrder.Enqueue(key);
        }

        return _sites.TryGetValue(key, out PointOfInterest published) ? published : poi;
    }

    /// <summary>
    /// Finds the point of interest whose footprint covers a world tile.
    /// Footprints never cross site boundaries (<see cref="SiteMargin"/> &gt; max radius), so only the owning site is checked.
    /// </summary>
    public bool TryGetAt(int worldTileX, int worldTileY, out PointOfInterest poi)
    {
        int sx = FloorDiv(worldTileX, SiteSize);
        int sy = FloorDiv(worldTileY, SiteSize);
        PointOfInterest site = this.GetSite(sx, sy);
        if (site.Type != PointOfInterestKind.None && site.Contains(worldTileX, worldTileY))
        {
            poi = site;
            return true;
        }

        poi = default;
        return false;
    }

    /// <summary>
    /// Determines whether <paramref name="worldTileX"/>,<paramref name="worldTileY"/> lies inside or within
    /// <paramref name="marginTiles"/> tiles of any generated village or shrine footprint. Allocation-free.
    /// </summary>
    public bool IsNearAny(int worldTileX, int worldTileY, int marginTiles)
    {
        int margin = Math.Max(0, marginTiles);
        int sx = FloorDiv(worldTileX, SiteSize);
        int sy = FloorDiv(worldTileY, SiteSize);
        if (this.IsWithinSiteMargin(sx, sy, worldTileX, worldTileY, margin))
        {
            return true;
        }

        int maxReach = s_maxLandmarkRadius + margin - SiteMargin;
        if (maxReach <= 0)
        {
            return false;
        }

        int lx = worldTileX - (sx * SiteSize);
        int ly = worldTileY - (sy * SiteSize);
        int dxSite = lx < maxReach ? -1 : (lx >= SiteSize - maxReach ? 1 : 0);
        int dySite = ly < maxReach ? -1 : (ly >= SiteSize - maxReach ? 1 : 0);
        if (dxSite != 0 && this.IsWithinSiteMargin(sx + dxSite, sy, worldTileX, worldTileY, margin))
        {
            return true;
        }

        if (dySite != 0 && this.IsWithinSiteMargin(sx, sy + dySite, worldTileX, worldTileY, margin))
        {
            return true;
        }

        return dxSite != 0 && dySite != 0 && this.IsWithinSiteMargin(sx + dxSite, sy + dySite, worldTileX, worldTileY, margin);
    }

    private bool IsWithinSiteMargin(int siteX, int siteY, int worldTileX, int worldTileY, int margin)
    {
        PointOfInterest site = this.GetSite(siteX, siteY);
        if (site.Type == PointOfInterestKind.None)
        {
            return false;
        }

        long dx = worldTileX - site.TileX;
        long dy = worldTileY - site.TileY;
        long r = (long)site.Radius + margin;
        return (dx * dx) + (dy * dy) <= r * r;
    }

    private static int ComputeMaxLandmarkRadius()
    {
        int maxRadius = 36;
        foreach (LandmarkRule rule in LandmarkRules.All)
        {
            if (rule.Radius > maxRadius)
            {
                maxRadius = rule.Radius;
            }
        }

        return maxRadius;
    }

    /// <summary>Gets the structures and fields of a site's point of interest (cached).</summary>
    public LandmarkLayout GetLayout(int siteX, int siteY)
    {
        long key = ((long)siteX << 32) | (uint)siteY;
        if (_layouts.TryGetValue(key, out LandmarkLayout? layout))
        {
            return layout;
        }

        TrimQueue(_layouts, _layoutOrder, MaxCachedSites);
        layout = LandmarkLayout.Build(this.GetSite(siteX, siteY), _tiles, _structures);
        if (_layouts.TryAdd(key, layout))
        {
            _layoutOrder.Enqueue(key);
        }

        return _layouts.TryGetValue(key, out LandmarkLayout? published) ? published : layout;
    }

    // The site's own best candidate, dropped when a higher-priority neighbour's candidate is closer than MinSpacing.
    private PointOfInterest Space(int siteX, int siteY)
    {
        PointOfInterest own = this.GetCandidate(siteX, siteY);
        if (own.Type == PointOfInterestKind.None)
        {
            return own;
        }

        uint rank = this.Priority(siteX, siteY);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx == 0 && dy == 0) || this.Priority(siteX + dx, siteY + dy) <= rank)
                {
                    continue;
                }

                PointOfInterest other = this.GetCandidate(siteX + dx, siteY + dy);
                if (other.Type == PointOfInterestKind.None)
                {
                    continue;
                }

                long ddx = other.TileX - own.TileX;
                long ddy = other.TileY - own.TileY;
                if ((ddx * ddx) + (ddy * ddy) < (long)MinSpacing * MinSpacing)
                {
                    return default;
                }
            }
        }

        return own;
    }

    // The starter site always wins; every other site ranks by a fixed hash.
    private uint Priority(int siteX, int siteY) =>
        siteX == 0 && siteY == 0 ? uint.MaxValue : SpatialHash.Hash32(_seed, siteX, siteY, 0x5BACE5D1UL) >> 1;

    private PointOfInterest GetCandidate(int siteX, int siteY)
    {
        long key = ((long)siteX << 32) | (uint)siteY;
        if (_candidates.TryGetValue(key, out PointOfInterest cached))
        {
            return cached;
        }

        TrimQueue(_candidates, _candidateOrder, MaxCachedSites);
        PointOfInterest poi = this.Resolve(siteX, siteY);
        if (_candidates.TryAdd(key, poi))
        {
            _candidateOrder.Enqueue(key);
        }

        return poi;
    }

    private PointOfInterest Resolve(int siteX, int siteY)
    {
        // Starter origin site (0, 0) always searches for a settlement; other sites settle at ~59% density.
        bool isStarterSite = siteX == 0 && siteY == 0;
        if (!isStarterSite && (SpatialHash.Hash(_seed ^ 0x9A0C5E17D2B4F863UL, siteX, siteY) & 0xFF) >= SettleChance)
        {
            return default;
        }

        PointOfInterest best = default;
        float bestScore = 0f;
        int margin = SiteMargin;
        for (int i = 0; i < Candidates; i++)
        {
            ulong h = SpatialHash.Hash(_seed ^ 0x47C1E3A5B9D2F608UL, (siteX * Candidates) + i, siteY);
            int x = (siteX * SiteSize) + margin + (int)(h % (ulong)(SiteSize - (2 * margin)));
            int y = (siteY * SiteSize) + margin + (int)((h >> 24) % (ulong)(SiteSize - (2 * margin)));
            MapTile tile = _tiles.SampleTile(x, y);
            if (tile.IsSolid || tile.Biome is BiomeKind.DeepOcean or BiomeKind.ShallowWater)
            {
                continue;
            }

            float river = _rivers.GetDistance(x, y);

            (PointOfInterestKind coarseType, _, _) = LandmarkRules.Evaluate(in tile, river, flat: true);
            if (coarseType == PointOfInterestKind.None)
            {
                continue;
            }

            bool flat = this.IsFlat(x, y, tile.HeightLevel, tile.Biome);
            (PointOfInterestKind type, float score, int radius) = LandmarkRules.Evaluate(in tile, river, flat);
            if (score > bestScore && (radius < VillageRadius || this.HasRoom(x, y, tile.HeightLevel, radius)))
            {
                bestScore = score;
                best = new PointOfInterest(type, x, y, radius);
            }
        }

        return this.FinishSite(siteX, siteY, best);
    }

    private PointOfInterest FinishSite(int siteX, int siteY, PointOfInterest best)
    {
        uint finishHash = SpatialHash.Hash32(_seed, siteX, siteY, 0x1F3D5B79UL);
        return best.Type == PointOfInterestKind.MountainShrine && (finishHash % 3) != 0 ? default : best;
    }

    private static void TrimQueue<TValue>(ConcurrentDictionary<long, TValue> dict, ConcurrentQueue<long> queue, int max)
    {
        int guard = 0;
        while (dict.Count >= max && guard < 8 && queue.TryDequeue(out long oldest))
        {
            guard++;
            _ = dict.TryRemove(oldest, out _);
        }
    }

    // Flat: checks an 8-tile ring + cardinal 1-tile safety neighborhood at the site height level without rivers or cliffs,
    // mostly in the site's own biome (so a village is not planned on a small ecotone island of another climate).
    private bool IsFlat(int x, int y, byte level, BiomeKind biome)
    {
        int sameBiome = 0;
        for (int dy = -6; dy <= 6; dy += 2)
        {
            for (int dx = -6; dx <= 6; dx += 2)
            {
                MapTile t = _tiles.SampleTile(x + dx, y + dy);
                if (t.HeightLevel != level || t.IsSolid || t.Biome is BiomeKind.ShallowWater or BiomeKind.DeepOcean)
                {
                    return false;
                }

                if (t.Biome == biome)
                {
                    sameBiome++;
                }
            }
        }

        return sameBiome >= MinSameBiomeSamples &&
            this.IsDryAtLevel(x + 1, y, level) &&
            this.IsDryAtLevel(x - 1, y, level) &&
            this.IsDryAtLevel(x, y + 1, level) &&
            this.IsDryAtLevel(x, y - 1, level);
    }

    // A village needs dry ground most of the way round its plot ring, not just at its centre: a narrow
    // peninsula between wide rivers or a lake passes the flatness probe yet fits only a building or two.
    private bool HasRoom(int x, int y, byte level, int radius)
    {
        float reach = radius * 0.7f;
        int dry = 0;
        for (int i = 0; i < 8; i++)
        {
            float a = i * (MathF.PI / 4f);
            if (this.IsDryAtLevel(x + (int)MathF.Round(DeterministicMath.Cos(a) * reach), y + (int)MathF.Round(DeterministicMath.Sin(a) * reach), level))
            {
                dry++;
            }
        }

        return dry >= 6;
    }

    private bool IsDryAtLevel(int x, int y, byte level)
    {
        MapTile t = _tiles.SampleTile(x, y);
        return !t.IsSolid && t.HeightLevel == level && t.Biome is not (BiomeKind.ShallowWater or BiomeKind.DeepOcean);
    }

    private static int FloorDiv(int a, int b) => a >= 0 ? a / b : ((a + 1) / b) - 1;
}
