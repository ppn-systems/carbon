// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology.Rivers;
using Carbon.Maps.Landmarks;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Places sparse, deterministic Overworld cave entrances on dry, flat land clear of starter spawn, rivers, and
/// settlements (ADR-076). Each <see cref="CellSize"/> × <see cref="CellSize"/> cell holds at most one entrance inside
/// <see cref="CellMargin"/> so its paired underground cavern pocket fits strictly within the owning cell.
/// </summary>
public sealed class CaveEntranceResolver
{
    /// <summary>Edge of a cave cell in tiles (14 × 14 chunks).</summary>
    public const int CellSize = 448;

    /// <summary>Minimum distance in tiles from any cell border, keeping bounded cavern pockets inside their cell.</summary>
    public const int CellMargin = 96;

    /// <summary>Minimum Euclidean distance in tiles from world origin <c>(0, 0)</c>.</summary>
    public const int MinOriginDistanceTiles = 110;

    /// <summary>Minimum clearance in tiles outside any Overworld village or shrine footprint.</summary>
    public const int VillageClearanceTiles = 48;

    private const int Candidates = 24;
    private const uint SpawnChancePercent = 58;
    private const int MaxCachedCells = 2048;

    private readonly ulong _seed;
    private readonly ITileSource _tiles;
    private readonly IRiverDistanceSource _rivers;
    private readonly PointOfInterestResolver _landmarks;
    private readonly ConcurrentDictionary<long, CaveEntranceSite> _cells = new();
    private readonly ConcurrentQueue<long> _cellOrder = new();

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
        (FloorDiv(worldTileX, CellSize), FloorDiv(worldTileY, CellSize));

    /// <summary>Computes the owning cell coordinates for a chunk origin.</summary>
    public static (int CellX, int CellY) CellOfChunk(int chunkX, int chunkY) =>
        CellOfTile(chunkX * Chunk2D.Size, chunkY * Chunk2D.Size);

    /// <summary>Gets the cave entrance site for <paramref name="cellX"/>, <paramref name="cellY"/>.</summary>
    public CaveEntranceSite GetCell(int cellX, int cellY)
    {
        long key = ((long)cellX << 32) | (uint)cellY;
        if (_cells.TryGetValue(key, out CaveEntranceSite cached))
        {
            return cached;
        }

        TrimQueue(_cells, _cellOrder, MaxCachedCells);
        CaveEntranceSite site = this.ResolveCell(cellX, cellY);
        if (_cells.TryAdd(key, site))
        {
            _cellOrder.Enqueue(key);
        }

        return _cells.TryGetValue(key, out CaveEntranceSite published) ? published : site;
    }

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
    /// for the nearest active <see cref="CaveEntranceSite"/> by Euclidean tile distance.
    /// </summary>
    public bool TryFindNearest(int fromTileX, int fromTileY, int maxCellRadius, out CaveEntranceSite nearest)
    {
        (int cx0, int cy0) = CellOfTile(fromTileX, fromTileY);
        int limit = Math.Max(0, maxCellRadius);
        long bestDistSq = long.MaxValue;
        CaveEntranceSite best = default;
        int stopRing = limit;

        for (int ring = 0; ring <= stopRing; ring++)
        {
            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring)
                    {
                        continue;
                    }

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
                        stopRing = Math.Min(limit, Math.Max(stopRing, ring + 1));
                    }
                }
            }
        }

        nearest = best;
        return best.Exists;
    }

    private CaveEntranceSite ResolveCell(int cellX, int cellY)
    {
        uint gate = SpatialHash.Hash32(_seed, cellX, cellY, 0xCA7E517EUL) % 100U;
        if (gate >= SpawnChancePercent)
        {
            return default;
        }

        int span = CellSize - (2 * CellMargin);
        for (int i = 0; i < Candidates; i++)
        {
            ulong h = SpatialHash.Hash(_seed ^ 0x51C4A7E9B3D12F07UL, (cellX * Candidates) + i, cellY);
            int tx = (cellX * CellSize) + CellMargin + (int)(h % (ulong)span);
            int ty = (cellY * CellSize) + CellMargin + (int)((h >> 24) % (ulong)span);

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

    private static void TrimQueue(ConcurrentDictionary<long, CaveEntranceSite> dict, ConcurrentQueue<long> queue, int max)
    {
        int guard = 0;
        while (dict.Count >= max && guard < 8 && queue.TryDequeue(out long oldest))
        {
            guard++;
            _ = dict.TryRemove(oldest, out _);
        }
    }

    private static int FloorDiv(int a, int b) => a >= 0 ? a / b : ((a + 1) / b) - 1;
}
