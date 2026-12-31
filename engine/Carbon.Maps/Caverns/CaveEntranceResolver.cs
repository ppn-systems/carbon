// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology.Rivers;
using Carbon.Maps.Landmarks;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Places sparse, deterministic Overworld cave entrances on dry, flat land clear of starter spawn, rivers, and
/// settlements (ADR-076). Each <see cref="CellSize"/> × <see cref="CellSize"/> cell holds at most one entrance inside
/// <see cref="CellMargin"/> so its paired underground cavern pocket fits strictly within the owning cell.
/// </summary>
public sealed class CaveEntranceResolver
{
    /// <summary>Edge of a cave cell in tiles (10 × 10 chunks).</summary>
    public const int CellSize = 320;

    /// <summary>Minimum distance in tiles from any cell border, keeping bounded cavern pockets inside their cell.</summary>
    public const int CellMargin = 96;

    /// <summary>Minimum Euclidean distance in tiles from world origin <c>(0, 0)</c>.</summary>
    public const int MinOriginDistanceTiles = 110;

    /// <summary>Minimum clearance in tiles outside any Overworld village or shrine footprint.</summary>
    public const int VillageClearanceTiles = 48;

    private const int EntranceSpan = CellSize - (2 * CellMargin);
    private const int Candidates = 24;
    private const uint SpawnChancePercent = 66;
    private const int MaxCachedCells = 4096;

    private readonly ulong _seed;
    private readonly ITileSource _tiles;
    private readonly IRiverDistanceSource _rivers;
    private readonly PointOfInterestResolver _landmarks;
    private readonly SiteCache<CaveEntranceSite> _cells = new(MaxCachedCells);

    /// <summary>Initializes a new instance of the <see cref="CaveEntranceResolver"/> class.</summary>
    public CaveEntranceResolver(
        ulong seed,
        ITileSource tiles,
        IRiverDistanceSource rivers,
        PointOfInterestResolver landmarks)
    {
        _seed = seed;
        _tiles = tiles ?? throw new ArgumentNullException(nameof(tiles));
        _rivers = rivers ?? throw new ArgumentNullException(nameof(rivers));
        _landmarks = landmarks ?? throw new ArgumentNullException(nameof(landmarks));
    }

    /// <summary>Computes the owning cell coordinates for a world tile.</summary>
    public static (int CellX, int CellY) CellOfTile(int worldTileX, int worldTileY) =>
        (DeterministicMath.FloorDiv(worldTileX, CellSize), DeterministicMath.FloorDiv(worldTileY, CellSize));

    /// <summary>Gets the entrance of the cell a tile lies in, above or under the ground.</summary>
    public CaveEntranceSite SiteOfTile(int worldTileX, int worldTileY)
    {
        (int cellX, int cellY) = CellOfTile(worldTileX, worldTileY);
        return this.GetCell(cellX, cellY);
    }

    /// <summary>Gets the kind of mine of the cell a tile lies in; <see cref="MineKind.Stone"/> where it has none.</summary>
    public MineKind MineOfTile(int worldTileX, int worldTileY)
    {
        CaveEntranceSite site = this.SiteOfTile(worldTileX, worldTileY);
        return site.Exists ? MineCatalog.Shipped.KindOf(site.SurfaceBiome) : MineKind.Stone;
    }

    /// <summary>Computes the owning cell coordinates for a chunk origin.</summary>
    public static (int CellX, int CellY) CellOfChunk(int chunkX, int chunkY) =>
        CellOfTile(chunkX * Chunk2D.Size, chunkY * Chunk2D.Size);

    /// <summary>Gets the cave entrance site for <paramref name="cellX"/>, <paramref name="cellY"/>.</summary>
    public CaveEntranceSite GetCell(int cellX, int cellY) =>
        _cells.TryGet(cellX, cellY, out CaveEntranceSite cached)
            ? cached
            : this.ComputeCell(cellX, cellY);

    /// <summary>Gets whether a cell is cached or being computed.</summary>
    internal bool HasCell(int cellX, int cellY) => _cells.Contains(cellX, cellY);

    // Apart from GetCell so that its closure is allocated only on a miss.
    private CaveEntranceSite ComputeCell(int cellX, int cellY) =>
        _cells.GetOrCompute(cellX, cellY, () => this.ResolveCell(cellX, cellY));

    /// <summary>
    /// Checks whether <paramref name="worldTileX"/>, <paramref name="worldTileY"/> lies within
    /// <paramref name="radiusTiles"/> (Euclidean) of a cave entrance. Zero allocation.
    /// </summary>
    public bool TryGetNearTile(int worldTileX, int worldTileY, int radiusTiles, out CaveEntranceSite site)
    {
        (int cx, int cy) = CellOfTile(worldTileX, worldTileY);
        CaveEntranceSite candidate = this.GetCell(cx, cy);
        if (candidate.Exists)
        {
            long dx = worldTileX - candidate.TileX;
            long dy = worldTileY - candidate.TileY;
            long r = Math.Max(0, radiusTiles);
            if ((dx * dx) + (dy * dy) <= r * r)
            {
                site = candidate;
                return true;
            }
        }

        site = default;
        return false;
    }

    /// <summary>
    /// Searches cell rings <c>0..maxCellRadius</c> around <paramref name="fromTileX"/>, <paramref name="fromTileY"/>
    /// for the nearest active <see cref="CaveEntranceSite"/> by Euclidean tile distance. A cell that cannot hold an
    /// entrance nearer than the best found is not resolved, and the answer is that of a search of every cell.
    /// </summary>
    public bool TryFindNearest(int fromTileX, int fromTileY, int maxCellRadius, out CaveEntranceSite nearest)
    {
        (int cx0, int cy0) = CellOfTile(fromTileX, fromTileY);
        int limit = Math.Max(0, maxCellRadius);
        long bestDistSq = long.MaxValue;
        CaveEntranceSite best = default;

        // The nearest a cell of the next ring can be only grows, so a ring without a cell to read ends the search.
        bool ringCouldMatter = true;
        for (int ring = 0; ring <= limit && ringCouldMatter; ring++)
        {
            ringCouldMatter = false;
            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring)
                    {
                        continue;
                    }

                    // An equally near entrance does not replace the one found first.
                    if (NearestPossibleDistanceSq(cx0 + dx, cy0 + dy, fromTileX, fromTileY) >= bestDistSq)
                    {
                        continue;
                    }

                    ringCouldMatter = true;
                    CaveEntranceSite candidate = this.GetCell(cx0 + dx, cy0 + dy);
                    if (!candidate.Exists)
                    {
                        continue;
                    }

                    long distX = candidate.TileX - (long)fromTileX;
                    long distY = candidate.TileY - (long)fromTileY;
                    long distSq = (distX * distX) + (distY * distY);
                    if (distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        best = candidate;
                    }
                }
            }
        }

        nearest = best;
        return best.Exists;
    }

    // The distance to the closest tile of the cell's inner square, where ResolveCell puts an entrance.
    private static long NearestPossibleDistanceSq(int cellX, int cellY, int fromTileX, int fromTileY)
    {
        long lowX = ((long)cellX * CellSize) + CellMargin;
        long lowY = ((long)cellY * CellSize) + CellMargin;
        long distX = Math.Clamp(fromTileX, lowX, lowX + EntranceSpan - 1) - fromTileX;
        long distY = Math.Clamp(fromTileY, lowY, lowY + EntranceSpan - 1) - fromTileY;
        return (distX * distX) + (distY * distY);
    }

    private CaveEntranceSite ResolveCell(int cellX, int cellY)
    {
        uint gate = SpatialHash.Hash32(_seed, cellX, cellY, 0xCA7E517EUL) % 100U;
        if (gate >= SpawnChancePercent)
        {
            return default;
        }

        for (int i = 0; i < Candidates; i++)
        {
            ulong h = SpatialHash.Hash(_seed ^ 0x51C4A7E9B3D12F07UL, (cellX * Candidates) + i, cellY);
            int tx = (cellX * CellSize) + CellMargin + (int)(h % EntranceSpan);
            int ty = (cellY * CellSize) + CellMargin + (int)((h >> 24) % EntranceSpan);

            if (((long)tx * tx) + ((long)ty * ty) < (long)MinOriginDistanceTiles * MinOriginDistanceTiles)
            {
                continue;
            }

            if (_landmarks.IsNearAny(tx, ty, VillageClearanceTiles))
            {
                continue;
            }

            MapTile center = _tiles.SampleTile(tx, ty);
            if (!IsEligibleSurfaceBiome(center.Biome) || center.IsSolid)
            {
                continue;
            }

            if (_rivers.GetDistance(tx, ty) < 7f)
            {
                continue;
            }

            if (!this.IsFlatDryPad(tx, ty, center.HeightLevel))
            {
                continue;
            }

            byte tier = WorldProgression.GetZoneTier(_seed, tx, ty);
            return new CaveEntranceSite(true, cellX, cellY, tx, ty, center.Biome, tier);
        }

        return default;
    }

    private bool IsFlatDryPad(int tx, int ty, byte heightLevel)
    {
        const int Half = 4;

        // Fast-reject corners and cardinal extremes before scanning the interior.
        if (!this.IsPadTileValid(tx - Half, ty - Half, heightLevel) ||
            !this.IsPadTileValid(tx + Half, ty - Half, heightLevel) ||
            !this.IsPadTileValid(tx - Half, ty + Half, heightLevel) ||
            !this.IsPadTileValid(tx + Half, ty + Half, heightLevel) ||
            !this.IsPadTileValid(tx - Half, ty, heightLevel) ||
            !this.IsPadTileValid(tx + Half, ty, heightLevel) ||
            !this.IsPadTileValid(tx, ty - Half, heightLevel) ||
            !this.IsPadTileValid(tx, ty + Half, heightLevel))
        {
            return false;
        }

        for (int dy = -Half; dy <= Half; dy++)
        {
            for (int dx = -Half; dx <= Half; dx++)
            {
                if ((dx == 0 && dy == 0) ||
                    (Math.Abs(dx) == Half && (Math.Abs(dy) == Half || dy == 0)) ||
                    (dx == 0 && Math.Abs(dy) == Half))
                {
                    continue;
                }

                if (!this.IsPadTileValid(tx + dx, ty + dy, heightLevel))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool IsPadTileValid(int x, int y, byte heightLevel)
    {
        MapTile t = _tiles.SampleTile(x, y);
        return !t.IsSolid && t.HeightLevel == heightLevel && IsEligibleSurfaceBiome(t.Biome);
    }

    private static bool IsEligibleSurfaceBiome(BiomeKind biome) =>
        biome is not (BiomeKind.DeepOcean or BiomeKind.ShallowWater or BiomeKind.BeachSand or BiomeKind.SkyAbyss or BiomeKind.Cavern);
}
