// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Idempotently materializes subterranean Grand Hall <see cref="StructureKind.CryptChest"/> rewards
/// owned by <see cref="StructureOwners.World"/> (ADR-076 / ADR-077).
/// </summary>
public static class CavernCryptChestMaterializer
{
    /// <summary>
    /// Materializes the Grand Hall crypt chest for <paramref name="site"/> if <paramref name="pocketSites"/>
    /// defines a Grand Hall in that cell.
    /// </summary>
    /// <param name="world">Target chunk world.</param>
    /// <param name="pocketSites">Cavern pocket grand-hall site provider.</param>
    /// <param name="structures">Structure catalog.</param>
    /// <param name="site">Cavern cell entrance site.</param>
    /// <param name="touchedChunks">Optional set collecting packed keys of chunks modified by placement.</param>
    /// <param name="chestTile">World tile coordinates of the placed chest when this call placed it.</param>
    /// <returns><see langword="true"/> when a crypt chest was newly placed.</returns>
    public static bool TryMaterialize(
        ChunkWorld2D world,
        ICavernPocketSites pocketSites,
        StructureCatalog structures,
        in CaveEntranceSite site,
        ISet<long>? touchedChunks,
        out (int TileX, int TileY) chestTile)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(pocketSites);
        ArgumentNullException.ThrowIfNull(structures);

        if (!site.Exists ||
            !pocketSites.TryGetPocketGrandHall(site.CellX, site.CellY, out _, out chestTile))
        {
            chestTile = default;
            return false;
        }

        if (!CavePortalMaterializer.TryPlaceWorldStructure(world, structures, chestTile.TileX, chestTile.TileY, StructureKind.CryptChest))
        {
            return false;
        }

        _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(chestTile.TileX), Chunk2D.ToChunkCoord(chestTile.TileY)));
        return true;
    }
}
