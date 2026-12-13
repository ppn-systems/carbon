// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Idempotently materializes Overworld <see cref="StructureKind.CaveEntrance"/> and subterranean
/// <see cref="StructureKind.CaveExit"/> portals as natural <c>1 × 1</c> formations owned by
/// <see cref="StructureOwners.World"/> (ADR-076).
/// </summary>
public static class CavePortalMaterializer
{
    /// <summary>Materializes the cave portal for the cell owning <paramref name="chunkX"/>, <paramref name="chunkY"/>.</summary>
    public static int MaterializeForChunk(
        ChunkWorld2D world,
        CaveEntranceResolver caves,
        StructureCatalog structures,
        int chunkX,
        int chunkY,
        StructureKind portalKind,
        ISet<long>? touchedChunks = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(caves);
        ArgumentNullException.ThrowIfNull(structures);

        (int cellX, int cellY) = CaveEntranceResolver.CellOfChunk(chunkX, chunkY);
        CaveEntranceSite site = caves.GetCell(cellX, cellY);
        return !site.Exists ? 0 : MaterializeSite(world, structures, in site, portalKind, touchedChunks);
    }

    /// <summary>Materializes the cave portal for <paramref name="site"/>.</summary>
    public static int MaterializeSite(
        ChunkWorld2D world,
        StructureCatalog structures,
        in CaveEntranceSite site,
        StructureKind portalKind,
        ISet<long>? touchedChunks = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(structures);

        if (!site.Exists || portalKind is not (StructureKind.CaveEntrance or StructureKind.CaveExit))
        {
            return 0;
        }

        if (!TryPlaceWorldStructure(world, structures, site.TileX, site.TileY, portalKind))
        {
            return 0;
        }

        _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY)));
        return 1;
    }

    internal static bool TryPlaceWorldStructure(
        ChunkWorld2D world,
        StructureCatalog structures,
        int tileX,
        int tileY,
        StructureKind kind)
    {
        if (world.Buildings.TryGetStructure(tileX, tileY, out StructureTile existing) && existing.IsOccupied)
        {
            return false;
        }

        if (world.Construction.IsReserved(tileX, tileY))
        {
            return false;
        }

        StructureTile tile = structures.TryGet(kind, out StructureDefinition definition)
            ? definition.CreateTile()
            : BuildingGrid.CreateBlueprint(kind);
        if (!tile.IsOccupied)
        {
            return false;
        }

        world.Buildings.PlaceStructure(tileX, tileY, in tile);
        world.Construction.SetRecord(tileX, tileY, new StructureRecord(
            StructureOwners.World,
            0,
            0,
            StructureRotation.North,
            StructureKind.None));
        return true;
    }
}
