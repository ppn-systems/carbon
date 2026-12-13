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
/// <see cref="StructureKind.CaveExit"/> portals on a <c>3 × 3</c> <see cref="StructureKind.StoneFloor"/> pad
/// owned by <see cref="StructureOwners.Village"/> (ADR-076).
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
        bool isUnderground,
        ISet<long>? touchedChunks = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(caves);
        ArgumentNullException.ThrowIfNull(structures);

        (int cellX, int cellY) = CaveEntranceResolver.CellOfChunk(chunkX, chunkY);
        CaveEntranceSite site = caves.GetCell(cellX, cellY);
        if (!site.Exists)
        {
            return 0;
        }

        return MaterializeSite(world, structures, in site, isUnderground, touchedChunks);
    }

    /// <summary>Materializes the cave portal for <paramref name="site"/>.</summary>
    public static int MaterializeSite(
        ChunkWorld2D world,
        StructureCatalog structures,
        in CaveEntranceSite site,
        bool isUnderground,
        ISet<long>? touchedChunks = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(structures);

        if (!site.Exists)
        {
            return 0;
        }

        int placed = 0;
        StructureKind portalKind = isUnderground ? StructureKind.CaveExit : StructureKind.CaveEntrance;

        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int tx = site.TileX + dx;
                int ty = site.TileY + dy;
                bool isCenter = dx == 0 && dy == 0;
                StructureKind kind = isCenter ? portalKind : StructureKind.StoneFloor;
                StructureKind floorBeneath = isCenter ? StructureKind.StoneFloor : StructureKind.None;

                if (TryPlace(world, structures, tx, ty, kind, floorBeneath))
                {
                    placed++;
                    _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty)));
                }
            }
        }

        return placed;
    }

    private static bool TryPlace(
        ChunkWorld2D world,
        StructureCatalog structures,
        int tileX,
        int tileY,
        StructureKind kind,
        StructureKind floorBeneath)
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
            StructureOwners.Village,
            0,
            0,
            StructureRotation.North,
            floorBeneath));
        return true;
    }
}
