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
/// <see cref="StructureOwners.Village"/> (ADR-076).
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

        // Remove any legacy village-owned StoneFloor 3x3 pad around the portal so natural terrain shows through.
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                int tx = site.TileX + dx;
                int ty = site.TileY + dy;
                if (world.Buildings.TryGetStructure(tx, ty, out StructureTile adj) &&
                    adj.Type == StructureKind.StoneFloor &&
                    world.Construction.TryGetRecord(tx, ty, out StructureRecord adjRec) &&
                    adjRec.OwnerId == StructureOwners.Village)
                {
                    _ = world.Buildings.TryDemolishStructure(tx, ty);
                    world.Construction.RemoveRecord(tx, ty);
                    _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty)));
                }
            }
        }

        if (world.Buildings.TryGetStructure(site.TileX, site.TileY, out StructureTile centerExisting) &&
            centerExisting.IsOccupied &&
            centerExisting.Type == portalKind &&
            world.Construction.TryGetRecord(site.TileX, site.TileY, out StructureRecord centerRec) &&
            centerRec.OwnerId == StructureOwners.Village &&
            centerRec.FloorBeneath != StructureKind.None)
        {
            world.Construction.SetRecord(site.TileX, site.TileY, centerRec with { FloorBeneath = StructureKind.None });
            _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY)));
        }

        if (TryPlace(world, structures, site.TileX, site.TileY, portalKind, StructureKind.None))
        {
            placed++;
            _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY)));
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
