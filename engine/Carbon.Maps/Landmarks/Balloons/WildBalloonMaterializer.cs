// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Landmarks.Balloons;

/// <summary>
/// Puts a moored balloon into the world, owned by <see cref="StructureOwners.World"/>, so nobody takes it down and no
/// blow harms it (ADR-187 D12, ADR-136). Running it again changes nothing.
/// </summary>
internal static class WildBalloonMaterializer
{
    /// <summary>Places the balloon of the site.</summary>
    /// <returns>How many structures were placed: 1, or 0 when there is none to place or it stands already.</returns>
    public static int Materialize(
        ChunkWorld2D world, StructureCatalog structures, in WildBalloonSite site, ISet<long>? touchedChunks = null)
    {
        if (!site.Exists ||
            !CavePortalMaterializer.TryPlaceWorldStructure(world, structures, site.TileX, site.TileY, StructureKind.AirshipBalloon))
        {
            return 0;
        }

        _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(site.TileX), Chunk2D.ToChunkCoord(site.TileY)));
        return 1;
    }
}
