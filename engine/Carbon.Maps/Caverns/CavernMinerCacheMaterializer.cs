// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Caverns;

/// <summary>Lays the miner's caches of a pocket, the hidden chamber's included, in a chunk world, owned by the world (ADR-194 D5).</summary>
public static class CavernMinerCacheMaterializer
{
    /// <summary>Lays the caches of a cell that do not stand yet.</summary>
    /// <param name="world">The world.</param>
    /// <param name="pocketSites">Where the caches are.</param>
    /// <param name="structures">Structure catalog.</param>
    /// <param name="site">The cell's entrance.</param>
    /// <param name="touchedChunks">Collects the chunks that changed.</param>
    /// <param name="onCache">Told of each cache that stands, and whether this call laid it.</param>
    /// <returns>How many this call laid.</returns>
    public static int Materialize(
        ChunkWorld2D world,
        ICavernPocketSites pocketSites,
        StructureCatalog structures,
        in CaveEntranceSite site,
        ISet<long>? touchedChunks,
        Action<int, int, bool>? onCache)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(pocketSites);
        ArgumentNullException.ThrowIfNull(structures);
        if (!site.Exists)
        {
            return 0;
        }

        int laid = 0;
        ReadOnlySpan<(int TileX, int TileY)> caches = pocketSites.MinerCachesOf(site.CellX, site.CellY);
        (int TileX, int TileY)? hidden = pocketSites.HiddenChamberOf(site.CellX, site.CellY)?.Cache;
        for (int i = 0; i < caches.Length + (hidden is null ? 0 : 1); i++)
        {
            // The cache of a hidden chamber comes after those of the mine (ADR-228 D11).
            (int x, int y) = i < caches.Length ? caches[i] : hidden!.Value;
            bool isNew = CavePortalMaterializer.TryPlaceWorldStructure(world, structures, x, y, StructureKind.MinerCache);
            if (isNew)
            {
                laid++;
                _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)));
            }

            if (isNew || (world.Buildings.TryGetStructure(x, y, out StructureTile standing) && standing.Type == StructureKind.MinerCache))
            {
                onCache?.Invoke(x, y, isNew);
            }
        }

        return laid;
    }
}
