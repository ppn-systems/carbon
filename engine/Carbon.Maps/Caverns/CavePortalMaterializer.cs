// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Contracts.Maps.Building;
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
    /// <summary>Refuses a structure catalog that lacks a kind a cave puts into the world.</summary>
    /// <param name="structures">Structure definitions.</param>
    /// <exception cref="InvalidDataException">A kind is missing.</exception>
    public static void RequireKinds(StructureCatalog structures)
    {
        ArgumentNullException.ThrowIfNull(structures);
        foreach (StructureKind kind in (ReadOnlySpan<StructureKind>)
            [StructureKind.CaveEntrance, StructureKind.CaveExit, StructureKind.CryptChest, StructureKind.MinerCache,
             StructureKind.DeepShaft, StructureKind.DeepAscent])
        {
            if (!structures.TryGet(kind, out _))
            {
                throw new InvalidDataException($"structures.json is missing {kind}, which caves build.");
            }
        }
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

        if (world.SiteBook.IsReserved(tileX, tileY))
        {
            return false;
        }

        if (!structures.TryGet(kind, out StructureDefinition definition))
        {
            return false;
        }

        StructureTile tile = definition.CreateTile();
        if (!tile.IsOccupied)
        {
            return false;
        }

        world.Buildings.PlaceStructure(tileX, tileY, in tile);
        world.Records.SetRecord(tileX, tileY, new StructureRecord(
            StructureOwners.World,
            0,
            0,
            StructureRotation.North,
            StructureKind.None));
        return true;
    }
}
