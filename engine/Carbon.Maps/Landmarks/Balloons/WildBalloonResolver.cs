// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology.Rivers;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Landmarks.Balloons;

/// <summary>
/// Places the balloons moored out in the country (ADR-187 D10, D11), by cells of its own and whatever villages do. A
/// cell tries a fixed number of hashed places and keeps the first that fits, so the answer comes from the public seed
/// alone and no order of generation changes it. A balloon stays <see cref="CellMargin"/> inside its cell, which alone
/// keeps any two <see cref="MinSpacing"/> apart.
/// </summary>
public sealed class WildBalloonResolver
{
    /// <summary>Edge of a balloon cell in tiles.</summary>
    public const int CellTiles = 1152;

    /// <summary>The least distance between two balloons in tiles, the one by the spawn counted.</summary>
    public const int MinSpacing = 600;

    /// <summary>Tiles from every border of its cell a balloon keeps.</summary>
    public const int CellMargin = MinSpacing / 2;

    /// <summary>Tiles around a balloon, in each direction, where nothing grows and nobody builds.</summary>
    public const int CampReach = 6;

    /// <summary>Tiles a balloon keeps from a village, and from a cave's mouth, and from a river's water.</summary>
    internal const int VillageClearance = 32;
    internal const int CaveClearance = 32;
    internal const float RiverClearance = 10f;

    /// <summary>Tiles of flat dry ground around the balloon in every direction.</summary>
    internal const int PadReach = 3;

    private const int Candidates = 32;
    private const int Span = CellTiles - (2 * CellMargin);

    // The spawn's balloon is moored up to 12 tiles from the spawn, on each axis.
    private const int SpawnSpacing = MinSpacing + 18;
    private const int MaxCachedCells = 1024;
    private const ulong CandidateSalt = 0x42414C4C4F4F4E53UL; // "BALLOONS"

    private readonly ulong _seed;
    private readonly FlatPadJudge _pad;
    private readonly IRiverDistanceSource _rivers;
    private readonly PointOfInterestResolver _landmarks;
    private readonly CaveEntranceResolver _caves;
    private readonly Lazy<(int X, int Y)> _spawn;
    private readonly SiteCache<WildBalloonSite> _cells = new(MaxCachedCells);

    internal WildBalloonResolver(
        ulong seed,
        ITileSource tiles,
        IRiverDistanceSource rivers,
        PointOfInterestResolver landmarks,
        CaveEntranceResolver caves,
        Lazy<(int X, int Y)> spawn)
    {
        _seed = seed;
        _pad = new FlatPadJudge(tiles, PadReach);
        _rivers = rivers;
        _landmarks = landmarks;
        _caves = caves;
        _spawn = spawn;
    }

    /// <summary>Gets the cell of a world tile.</summary>
    public static (int CellX, int CellY) CellOfTile(int tileX, int tileY) =>
        (DeterministicMath.FloorDiv(tileX, CellTiles), DeterministicMath.FloorDiv(tileY, CellTiles));

    /// <summary>
    /// Gets whether a balloon of the cell could stand within <paramref name="reach"/> tiles of the rectangle. Asked
    /// before a cell is resolved, so ground far from where a balloon may be costs nothing.
    /// </summary>
    public static bool CouldStandNear(int cellX, int cellY, int minX, int minY, int maxX, int maxY, int reach)
    {
        long lowX = ((long)cellX * CellTiles) + CellMargin;
        long lowY = ((long)cellY * CellTiles) + CellMargin;
        return maxX >= lowX - reach && minX <= lowX + Span - 1 + reach &&
            maxY >= lowY - reach && minY <= lowY + Span - 1 + reach;
    }

    /// <summary>Gets the balloon of a cell.</summary>
    public WildBalloonSite GetCell(int cellX, int cellY) =>
        _cells.TryGet(cellX, cellY, out WildBalloonSite cached) ? cached : this.ComputeCell(cellX, cellY);

    /// <summary>
    /// Gets the balloon standing in the rectangle of tiles, from the cells already resolved: what the frame reads, for a
    /// cold cell costs a tenth of a second and the chunks that load resolve theirs. Resolves nothing and waits for
    /// nothing.
    /// </summary>
    public bool TryPeekSiteIn(int minX, int minY, int maxX, int maxY, out WildBalloonSite site)
    {
        (int firstX, int firstY) = CellOfTile(minX, minY);
        (int lastX, int lastY) = CellOfTile(maxX, maxY);
        for (int cellY = firstY; cellY <= lastY; cellY++)
        {
            for (int cellX = firstX; cellX <= lastX; cellX++)
            {
                if (CouldStandNear(cellX, cellY, minX, minY, maxX, maxY, reach: 0) &&
                    _cells.TryGetFinished(cellX, cellY, out site) &&
                    site.Exists && site.TileX >= minX && site.TileX <= maxX && site.TileY >= minY && site.TileY <= maxY)
                {
                    return true;
                }
            }
        }

        site = default;
        return false;
    }

    /// <summary>Gets whether a cell is cached or being computed.</summary>
    internal bool HasCell(int cellX, int cellY) => _cells.Contains(cellX, cellY);

    /// <summary>Gets whether the tile is part of a balloon's camp. Allocation-free once the cell is known.</summary>
    public bool IsCampGround(int tileX, int tileY)
    {
        (int cellX, int cellY) = CellOfTile(tileX, tileY);
        if (!CouldStandNear(cellX, cellY, tileX, tileY, tileX, tileY, CampReach))
        {
            return false;
        }

        return InCamp(this.GetCell(cellX, cellY), tileX, tileY);
    }

    /// <summary>Gets whether the tile is part of the camp of the balloon at the site, if there is one.</summary>
    public static bool InCamp(in WildBalloonSite site, int tileX, int tileY) =>
        site.Exists && Math.Abs(tileX - site.TileX) <= CampReach && Math.Abs(tileY - site.TileY) <= CampReach;

    // Apart from GetCell so that its closure is allocated only on a miss.
    private WildBalloonSite ComputeCell(int cellX, int cellY) =>
        _cells.GetOrCompute(cellX, cellY, () => this.Resolve(cellX, cellY));

    private WildBalloonSite Resolve(int cellX, int cellY)
    {
        DeterministicRandom rng = new(SpatialHash.MixCell(_seed ^ CandidateSalt, cellX, cellY));
        for (int candidate = 0; candidate < Candidates; candidate++)
        {
            int x = (cellX * CellTiles) + CellMargin + rng.NextInt(0, Span);
            int y = (cellY * CellTiles) + CellMargin + rng.NextInt(0, Span);
            if (this.Fits(x, y))
            {
                return new WildBalloonSite(true, x, y);
            }
        }

        return default;
    }

    // The cheapest refusals first.
    private bool Fits(int x, int y)
    {
        (int spawnX, int spawnY) = _spawn.Value;
        long dx = x - (long)spawnX;
        long dy = y - (long)spawnY;
        return (dx * dx) + (dy * dy) >= (long)SpawnSpacing * SpawnSpacing &&
            _pad.Fits(x, y) &&
            _rivers.GetDistance(x, y) >= RiverClearance &&
            !_landmarks.IsNearAny(x, y, VillageClearance) &&
            !_caves.TryGetNearTile(x, y, CaveClearance, out _);
    }

    /// <summary>Gets whether a balloon is moored nearer than <paramref name="distance"/> tiles to the tile.</summary>
    internal bool IsWithin(int tileX, int tileY, int distance)
    {
        (int firstX, int firstY) = CellOfTile(tileX - distance, tileY - distance);
        (int lastX, int lastY) = CellOfTile(tileX + distance, tileY + distance);
        for (int cellY = firstY; cellY <= lastY; cellY++)
        {
            for (int cellX = firstX; cellX <= lastX; cellX++)
            {
                if (!CouldStandNear(cellX, cellY, tileX, tileY, tileX, tileY, distance))
                {
                    continue;
                }

                WildBalloonSite balloon = this.GetCell(cellX, cellY);
                long dx = balloon.TileX - (long)tileX;
                long dy = balloon.TileY - (long)tileY;
                if (balloon.Exists && (dx * dx) + (dy * dy) < (long)distance * distance)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
