// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;

namespace Carbon.Maps.Landmarks;

/// <summary>
/// Tracks which <see cref="CaveEntranceResolver"/> cells have already materialized their cave portal in a
/// <see cref="ChunkWorld2D"/> so neither the server nor the client duplicates portal placement across chunks (ADR-076).
/// </summary>
public sealed class CavePortalStreamer
{
    private readonly ChunkWorld2D _world;
    private readonly Action<int, int>? _onCryptChestPlaced;
    private readonly Action<int, int, bool>? _onMinerCache;
    private readonly HashSet<long> _materializedCells = [];

    /// <summary>Initializes a new instance of the <see cref="CavePortalStreamer"/> class.</summary>
    public CavePortalStreamer(
        ChunkWorld2D world, Action<int, int>? onCryptChestPlaced = null, Action<int, int, bool>? onMinerCache = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
        _onCryptChestPlaced = onCryptChestPlaced;
        _onMinerCache = onMinerCache;
    }

    /// <summary>Ensures the cave portal for the cell owning <paramref name="chunkX"/>, <paramref name="chunkY"/> is materialized.</summary>
    public int EnsureCellForChunk(
        int chunkX,
        int chunkY,
        ISet<long>? touchedChunks = null)
    {
        if (_world.Generator.Caves is not { } caves ||
            _world.Generator.CavePortalKind is not (StructureKind.CaveEntrance or StructureKind.CaveExit or StructureKind.DeepAscent))
        {
            return 0;
        }

        (int cellX, int cellY) = CaveEntranceResolver.CellOfChunk(chunkX, chunkY);
        return this.TryMaterializeCell(caves, _world.Generator.CavePortalKind, cellX, cellY, touchedChunks);
    }

    /// <summary>Ensures cave portals are materialized for all cells intersecting the chunk window around <paramref name="centerChunkX"/>, <paramref name="centerChunkY"/>.</summary>
    public int EnsureAroundChunkRadius(
        int centerChunkX,
        int centerChunkY,
        int chunkRadius,
        ISet<long>? touchedChunks = null)
    {
        if (_world.Generator.Caves is not { } caves ||
            _world.Generator.CavePortalKind is not (StructureKind.CaveEntrance or StructureKind.CaveExit or StructureKind.DeepAscent))
        {
            return 0;
        }

        StructureKind portalKind = _world.Generator.CavePortalKind;
        (int minCellX, int minCellY) = CaveEntranceResolver.CellOfChunk(centerChunkX - chunkRadius, centerChunkY - chunkRadius);
        (int maxCellX, int maxCellY) = CaveEntranceResolver.CellOfChunk(centerChunkX + chunkRadius, centerChunkY + chunkRadius);

        int totalPlaced = 0;
        for (int cellY = minCellY; cellY <= maxCellY; cellY++)
        {
            for (int cellX = minCellX; cellX <= maxCellX; cellX++)
            {
                totalPlaced += this.TryMaterializeCell(caves, portalKind, cellX, cellY, touchedChunks);
            }
        }

        return totalPlaced;
    }

    private int TryMaterializeCell(
        CaveEntranceResolver caves,
        StructureKind portalKind,
        int cellX,
        int cellY,
        ISet<long>? touchedChunks)
    {
        if (!_materializedCells.Add(Chunk2D.PackKey(cellX, cellY)))
        {
            return 0;
        }

        CaveEntranceSite site = caves.GetCell(cellX, cellY);
        if (!site.Exists)
        {
            return 0;
        }

        // The ascent stands over the shaft of the mine above, not under its entrance.
        if (portalKind == StructureKind.DeepAscent)
        {
            return this.MaterializeDeepWay(StructureKind.DeepAscent, cellX, cellY, touchedChunks);
        }

        int placed = CavePortalMaterializer.MaterializeSite(
            _world,
            _world.Generator.Structures,
            in site,
            portalKind,
            touchedChunks);

        if (_world.Generator is ICavernPocketSites pocketSites &&
            portalKind == StructureKind.CaveExit &&
            CavernCryptChestMaterializer.TryMaterialize(
                _world,
                pocketSites,
                _world.Generator.Structures,
                in site,
                touchedChunks,
                out (int TileX, int TileY) chestTile))
        {
            _onCryptChestPlaced?.Invoke(chestTile.TileX, chestTile.TileY);
            placed++;
        }

        if (portalKind == StructureKind.CaveExit)
        {
            placed += this.MaterializeDeepWay(StructureKind.DeepShaft, cellX, cellY, touchedChunks);
        }

        if (_world.Generator is ICavernPocketSites mine && portalKind == StructureKind.CaveExit)
        {
            placed += CavernMinerCacheMaterializer.Materialize(
                _world, mine, _world.Generator.Structures, in site, touchedChunks, _onMinerCache);
        }

        return placed;
    }

    private int MaterializeDeepWay(StructureKind kind, int cellX, int cellY, ISet<long>? touchedChunks)
    {
        if (_world.Generator is not IDeepShaftSites sites ||
            !sites.TryGetDeepShaft(cellX, cellY, out (int TileX, int TileY) tile) ||
            !CavePortalMaterializer.TryPlaceWorldStructure(_world, _world.Generator.Structures, tile.TileX, tile.TileY, kind))
        {
            return 0;
        }

        _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tile.TileX), Chunk2D.ToChunkCoord(tile.TileY)));
        return 1;
    }
}
