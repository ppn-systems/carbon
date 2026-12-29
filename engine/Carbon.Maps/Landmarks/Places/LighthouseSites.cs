// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Hydrology.Rivers;
using Carbon.Maps.Settlements;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// The lighthouses (ADR-210): on a level pad of sand at the sea, with a straight pier out to water a boat floats on. A
/// river bank and a lake shore are no coast.
/// </summary>
public sealed class LighthouseSites : PlaceSites
{
    /// <summary>Edge of a lighthouse's cell in tiles.</summary>
    public const int Cell = 1200;

    /// <summary>The least distance from a village's footprint in tiles.</summary>
    public const int VillageClearance = 120;

    /// <summary>The least distance from the first spawn in tiles.</summary>
    public const int SpawnClearance = 150;

    /// <summary>The least distance from a shrine, a balloon, a cave's mouth, an outpost and an inn in tiles.</summary>
    public const int SiteClearance = 48;

    private const int Margin = 60;
    private const int FarthestPiece = 16;
    private const float RiverClearance = 24f;
    private const ulong Salt = 0x4C49474854484F55UL; // "LIGHTHOU"

    // How far a candidate walks to find the water's edge.
    private const int ShoreSearch = 24;

    // The sea goes on this far past the pier's end, which no lake does.
    private const int OpenSea = 48;

    private readonly ITileSource _tiles;
    private readonly IRiverDistanceSource _rivers;
    private readonly PlaceNeighbours _neighbours;
    private readonly PlaceSites _inns;

    internal LighthouseSites(ulong seed, ITileSource tiles, IRiverDistanceSource rivers, PlaceNeighbours neighbours, PlaceSites inns)
        : base(seed, PlaceKind.Lighthouse, Cell, Margin, FarthestPiece, Salt)
    {
        _tiles = tiles;
        _rivers = rivers;
        _neighbours = neighbours;
        _inns = inns;
    }

    /// <summary>Gets how the lighthouse of a site lies.</summary>
    public static LighthousePlan PlanOf(in PlaceSite site) => new(
        site.TileX, site.TileY, site.Variant & 3, LighthousePlan.ShortestPier + ((site.Variant >> 2) & 7), (site.Variant & 32) != 0);

    /// <inheritdoc/>
    public override bool Covers(in PlaceSite site, int tileX, int tileY)
    {
        if (!site.Exists)
        {
            return false;
        }

        // The tower with the sky it rises into, the net, and the way down to the pier.
        LighthousePlan plan = PlanOf(in site);
        (int towerX, int towerY) = plan.Tower;
        (int netX, int netY) = plan.Net;
        return Within(tileX, tileY, towerX - 2, towerY - 3, towerX + 4, towerY + 6) ||
            Within(tileX, tileY, netX - 1, netY - 2, netX + 2, netY + 2) ||
            Within(tileX, tileY, plan.FootX - 3, plan.FootY - 3, plan.FootX + 3, plan.FootY + 3);
    }

    /// <inheritdoc/>
    public override void Expand(in PlaceSite site, List<VillagePlacement> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        PlanOf(in site).Expand(output);
    }

    // Sand is a thin line across a cell, so many tiles are tried and each walks to the water.
    private protected override int Candidates => 1600;

    private protected override bool Fits(int tileX, int tileY, int pass)
    {
        byte variant = 0;
        return this.TryFit(ref tileX, ref tileY, ref variant, pass);
    }

    private protected override bool TryFit(ref int tileX, ref int tileY, ref byte variant, int pass)
    {
        if (_tiles.SampleTile(tileX, tileY).Biome != BiomeKind.BeachSand)
        {
            return false;
        }

        int first = variant & 3;
        for (int turn = 0; turn < 4; turn++)
        {
            int way = (first + turn) & 3;
            if (this.TryFindEdge(tileX, tileY, way, out int footX, out int footY) && this.TryLay(footX, footY, way, out byte laid))
            {
                (tileX, tileY, variant) = (footX, footY, laid);
                return true;
            }
        }

        return false;
    }

    private static bool Within(int x, int y, int minX, int minY, int maxX, int maxY) =>
        x >= minX && x <= maxX && y >= minY && y <= maxY;

    // The last sand before the water, walking one way.
    private bool TryFindEdge(int fromX, int fromY, int way, out int footX, out int footY)
    {
        LighthousePlan walk = new(fromX, fromY, way, LighthousePlan.ShortestPier, false);
        (footX, footY) = (fromX, fromY);
        for (int step = 1; step <= ShoreSearch; step++)
        {
            (int x, int y) = walk.At(step, 0);
            MapTile tile = _tiles.SampleTile(x, y);
            if (WaterWading.IsWater(tile.Biome))
            {
                return tile.HeightLevel == 0;
            }

            if (tile.Biome != BiomeKind.BeachSand)
            {
                return false;
            }

            (footX, footY) = (x, y);
        }

        return false;
    }

    // The cheapest refusals first; the villages last, for they are the costliest to know.
    private bool TryLay(int footX, int footY, int way, out byte variant)
    {
        variant = 0;
        LighthousePlan plan = new(footX, footY, way, LighthousePlan.LongestPier, false);
        if (!this.IsWater(plan, 1, 1) || !this.IsSand(plan.At(0, 1), out byte level) ||
            !this.TryMeasurePier(plan, out int length) || !this.IsOpenSea(plan, length))
        {
            return false;
        }

        plan = plan with { Length = length };
        bool aside = ((footX ^ footY) & 1) != 0;
        if (!this.IsPad(plan with { TowerAside = aside }, level))
        {
            aside = !aside;
            if (!this.IsPad(plan with { TowerAside = aside }, level))
            {
                return false;
            }
        }

        if (!_neighbours.IsFarFromSpawn(footX, footY, SpawnClearance) ||
            _rivers.GetDistance(footX, footY) < RiverClearance ||
            !_neighbours.IsClearOfSites(footX, footY, SiteClearance) ||
            !this.IsClearOfInns(footX, footY) ||
            !_neighbours.IsClearOfVillages(footX, footY, VillageClearance))
        {
            return false;
        }

        variant = (byte)(way | ((length - LighthousePlan.ShortestPier) << 2) | (aside ? 32 : 0));
        return true;
    }

    private bool IsWater(in LighthousePlan plan, int u, int v)
    {
        (int x, int y) = plan.At(u, v);
        return WaterWading.IsWater(_tiles.SampleTile(x, y).Biome);
    }

    private bool IsSand((int X, int Y) at, out byte level)
    {
        MapTile tile = _tiles.SampleTile(at.X, at.Y);
        level = tile.HeightLevel;
        return tile.Biome == BiomeKind.BeachSand && !tile.IsSolid;
    }

    // Water all the way, and the shortest length whose last tiles a boat floats on.
    private bool TryMeasurePier(in LighthousePlan plan, out int length)
    {
        length = 0;
        int afloat = 0;
        for (int u = 1; u < LighthousePlan.LongestPier; u++)
        {
            bool deep = true;
            for (int v = 0; v <= 1; v++)
            {
                (int x, int y) = plan.At(u, v);
                MapTile tile = _tiles.SampleTile(x, y);
                if (!WaterWading.IsWater(tile.Biome))
                {
                    return false;
                }

                deep &= WaterDepth.TierOf(tile) >= WaterDepthTier.Shallow;
            }

            afloat = deep ? afloat + 1 : 0;
            if (afloat >= LighthousePlan.AfloatTiles && u + 1 >= LighthousePlan.ShortestPier && this.IsHeadAfloat(plan, u + 1))
            {
                length = u + 1;
                return true;
            }
        }

        return false;
    }

    // Both sides of the wide head stand in water a boat floats on too.
    private bool IsHeadAfloat(in LighthousePlan plan, int length)
    {
        for (int u = length - LighthousePlan.HeadLength; u < length; u++)
        {
            foreach (int v in (ReadOnlySpan<int>)[-2, -1, 2, 3])
            {
                (int x, int y) = plan.At(u, v);
                if (WaterDepth.TierOf(_tiles.SampleTile(x, y)) < WaterDepthTier.Shallow)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool IsOpenSea(in LighthousePlan plan, int length)
    {
        for (int u = length; u < length + 3; u++)
        {
            for (int v = -3; v <= 4; v++)
            {
                if (!this.IsWater(plan, u, v))
                {
                    return false;
                }
            }
        }

        (int x, int y) = plan.At(length + OpenSea, 0);
        MapTile far = _tiles.SampleTile(x, y);
        return WaterWading.IsWater(far.Biome) && WaterDepth.TierOf(far) >= WaterDepthTier.Medium;
    }

    // Level dry ground where the tower and the net stand and about the foot of the pier, sand under the tower.
    private bool IsPad(in LighthousePlan plan, byte level)
    {
        (int towerX, int towerY) = plan.Tower;
        (int netX, int netY) = plan.Net;
        return this.IsLevel(towerX - 1, towerY - 1, towerX + LighthousePlan.TowerWidth, towerY + LighthousePlan.TowerDepth, level, sand: true) &&
            this.IsLevel(netX, netY - 1, netX + 1, netY + 1, level, sand: false) &&
            this.IsLevel(plan.FootX - 2, plan.FootY - 2, plan.FootX + 2, plan.FootY + 2, level, sand: false, shore: plan);
    }

    private bool IsLevel(int minX, int minY, int maxX, int maxY, byte level, bool sand, LighthousePlan? shore = null)
    {
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                // Seaward of the pier's first tile the ground is the sea's.
                if (shore is { } plan && plan.Seaward(x, y) > 0)
                {
                    continue;
                }

                MapTile tile = _tiles.SampleTile(x, y);
                if (tile.HeightLevel != level || tile.IsSolid || WaterWading.IsWater(tile.Biome) ||
                    (sand && tile.Biome != BiomeKind.BeachSand))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool IsClearOfInns(int tileX, int tileY)
    {
        (int firstX, int firstY) = _inns.CellOfTile(tileX - SiteClearance, tileY - SiteClearance);
        (int lastX, int lastY) = _inns.CellOfTile(tileX + SiteClearance, tileY + SiteClearance);
        for (int cellY = firstY; cellY <= lastY; cellY++)
        {
            for (int cellX = firstX; cellX <= lastX; cellX++)
            {
                PlaceSite inn = _inns.GetCell(cellX, cellY);
                long dx = inn.TileX - (long)tileX;
                long dy = inn.TileY - (long)tileY;
                if (inn.Exists && (dx * dx) + (dy * dy) < (long)SiteClearance * SiteClearance)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
