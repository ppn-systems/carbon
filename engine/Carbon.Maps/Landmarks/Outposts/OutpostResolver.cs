// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology.Rivers;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>
/// Places the outposts of the open land (ADR-205 D2) by cells of its own. A cell tries a fixed number of hashed places
/// and keeps the first that fits, so the answer comes from the public seed alone and no order of generation changes it.
/// </summary>
public sealed class OutpostResolver
{
    /// <summary>Edge of an outpost cell in tiles.</summary>
    public const int CellTiles = 600;

    /// <summary>Tiles from every border of its cell an outpost keeps.</summary>
    public const int CellMargin = 60;

    /// <summary>The least distance from the first spawn in tiles.</summary>
    public const int SpawnClearance = 250;

    /// <summary>The least distance from a village, a shrine, a balloon and a cave's mouth in tiles.</summary>
    public const int SiteClearance = 48;

    private const float RiverClearance = 14f;
    private const int Candidates = 48;
    private const int Span = CellTiles - (2 * CellMargin);
    private const int MaxCachedCells = 2048;
    private const ulong CandidateSalt = 0x4F5554504F535453UL; // "OUTPOSTS"

    private readonly ulong _seed;
    private readonly ITileSource _tiles;
    private readonly FlatPadJudge _pad;
    private readonly IRiverDistanceSource _rivers;
    private readonly PointOfInterestResolver _landmarks;
    private readonly CaveEntranceResolver _caves;
    private readonly WildBalloonResolver _balloons;
    private readonly Lazy<(int X, int Y)> _spawn;
    private readonly SiteCache<OutpostSite> _cells = new(MaxCachedCells);

    internal OutpostResolver(
        ulong seed,
        ITileSource tiles,
        IRiverDistanceSource rivers,
        PointOfInterestResolver landmarks,
        CaveEntranceResolver caves,
        WildBalloonResolver balloons,
        Lazy<(int X, int Y)> spawn)
    {
        _seed = seed;
        _tiles = tiles;
        _pad = new FlatPadJudge(tiles, OutpostLayouts.MaxReach);
        _rivers = rivers;
        _landmarks = landmarks;
        _caves = caves;
        _balloons = balloons;
        _spawn = spawn;
    }

    /// <summary>Gets the cell of a world tile.</summary>
    public static (int CellX, int CellY) CellOfTile(int tileX, int tileY) =>
        (DeterministicMath.FloorDiv(tileX, CellTiles), DeterministicMath.FloorDiv(tileY, CellTiles));

    /// <summary>Gets whether an outpost of the cell could stand within <paramref name="reach"/> tiles of the rectangle.</summary>
    public static bool CouldStandNear(int cellX, int cellY, int minX, int minY, int maxX, int maxY, int reach)
    {
        long lowX = ((long)cellX * CellTiles) + CellMargin;
        long lowY = ((long)cellY * CellTiles) + CellMargin;
        return maxX >= lowX - reach && minX <= lowX + Span - 1 + reach &&
            maxY >= lowY - reach && minY <= lowY + Span - 1 + reach;
    }

    /// <summary>Gets the outpost of a cell, resolving it when it is not known.</summary>
    public OutpostSite GetCell(int cellX, int cellY) =>
        _cells.TryGet(cellX, cellY, out OutpostSite cached) ? cached : this.ComputeCell(cellX, cellY);

    /// <summary>Gets the outpost of a cell already resolved. Resolves nothing and waits for nothing.</summary>
    public bool TryPeekCell(int cellX, int cellY, out OutpostSite site) =>
        _cells.TryGetFinished(cellX, cellY, out site) && site.Exists;

    /// <summary>Gets whether the tile is ground of an outpost. Allocation-free once the cell is known.</summary>
    public bool IsGround(int tileX, int tileY)
    {
        (int cellX, int cellY) = CellOfTile(tileX, tileY);
        if (!CouldStandNear(cellX, cellY, tileX, tileY, tileX, tileY, OutpostLayouts.MaxReach))
        {
            return false;
        }

        OutpostSite site = this.GetCell(cellX, cellY);
        return InSite(in site, tileX, tileY);
    }

    /// <summary>Gets whether the tile is ground of an outpost whose banner still stands. Allocation-free once the cell is known.</summary>
    public bool IsHeldGround(int tileX, int tileY, ChunkWorld2D world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!this.IsGround(tileX, tileY))
        {
            return false;
        }

        (int cellX, int cellY) = CellOfTile(tileX, tileY);
        OutpostSite site = this.GetCell(cellX, cellY);
        return !world.HasFallen(site.TileX, site.TileY);
    }

    /// <summary>Gets whether the tile lies within the layout's square of the site, if there is one.</summary>
    public static bool InSite(in OutpostSite site, int tileX, int tileY)
    {
        if (!site.Exists)
        {
            return false;
        }

        const int reach = OutpostLayouts.Reach;
        return Math.Abs(tileX - site.TileX) <= reach && Math.Abs(tileY - site.TileY) <= reach;
    }

    /// <summary>Finds the nearest outpost of a kind within <paramref name="cellRadius"/> cells of a tile.</summary>
    public bool TryFindNearest(int fromX, int fromY, int cellRadius, OutpostKind kind, out OutpostSite nearest)
    {
        (int centerX, int centerY) = CellOfTile(fromX, fromY);
        long best = long.MaxValue;
        nearest = default;
        for (int ring = 0; ring <= cellRadius; ring++)
        {
            // A cell this far out holds nothing nearer than its near edge.
            long edge = Math.Max(0, ring - 1) * (long)CellTiles;
            if (nearest.Exists && edge * edge > best)
            {
                break;
            }

            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring)
                    {
                        continue;
                    }

                    OutpostSite site = this.GetCell(centerX + dx, centerY + dy);
                    long x = site.TileX - (long)fromX;
                    long y = site.TileY - (long)fromY;
                    if (site.Exists && site.Kind == kind && (x * x) + (y * y) < best)
                    {
                        best = (x * x) + (y * y);
                        nearest = site;
                    }
                }
            }
        }

        return nearest.Exists;
    }

    /// <summary>Gets whether a cell is cached or being computed.</summary>
    internal bool HasCell(int cellX, int cellY) => _cells.Contains(cellX, cellY);

    // Apart from GetCell so that its closure is allocated only on a miss.
    private OutpostSite ComputeCell(int cellX, int cellY) =>
        _cells.GetOrCompute(cellX, cellY, () => this.Resolve(cellX, cellY));

    private OutpostSite Resolve(int cellX, int cellY)
    {
        DeterministicRandom rng = new(SpatialHash.MixCell(_seed ^ CandidateSalt, cellX, cellY));
        for (int candidate = 0; candidate < Candidates; candidate++)
        {
            int x = (cellX * CellTiles) + CellMargin + rng.NextInt(0, Span);
            int y = (cellY * CellTiles) + CellMargin + rng.NextInt(0, Span);
            byte variant = (byte)rng.NextInt(0, 3);
            byte orientation = (byte)rng.NextInt(0, 8);
            if (this.Fits(x, y, out OutpostKind kind))
            {
                return new OutpostSite(true, x, y, kind, variant, orientation);
            }
        }

        return default;
    }

    // The cheapest refusals first.
    private bool Fits(int x, int y, out OutpostKind kind)
    {
        kind = default;
        (int spawnX, int spawnY) = _spawn.Value;
        long dx = x - (long)spawnX;
        long dy = y - (long)spawnY;
        return (dx * dx) + (dy * dy) >= (long)SpawnClearance * SpawnClearance &&
            OutpostBiomes.TryGetKind(_tiles.SampleTile(x, y).Biome, out kind) &&
            _pad.Fits(x, y) &&
            _rivers.GetDistance(x, y) >= RiverClearance &&
            !_landmarks.IsNearAny(x, y, SiteClearance) &&
            !_caves.TryGetNearTile(x, y, SiteClearance, out _) &&
            !this.IsNearBalloon(x, y);
    }

    private bool IsNearBalloon(int x, int y)
    {
        (int firstX, int firstY) = WildBalloonResolver.CellOfTile(x - SiteClearance, y - SiteClearance);
        (int lastX, int lastY) = WildBalloonResolver.CellOfTile(x + SiteClearance, y + SiteClearance);
        for (int cellY = firstY; cellY <= lastY; cellY++)
        {
            for (int cellX = firstX; cellX <= lastX; cellX++)
            {
                if (!WildBalloonResolver.CouldStandNear(cellX, cellY, x, y, x, y, SiteClearance))
                {
                    continue;
                }

                WildBalloonSite balloon = _balloons.GetCell(cellX, cellY);
                long dx = balloon.TileX - (long)x;
                long dy = balloon.TileY - (long)y;
                if (balloon.Exists && (dx * dx) + (dy * dy) < (long)SiteClearance * SiteClearance)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
