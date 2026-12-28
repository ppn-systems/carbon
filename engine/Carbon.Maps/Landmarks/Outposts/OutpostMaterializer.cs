// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>
/// Puts an outpost into the world, owned by <see cref="StructureOwners.World"/> (ADR-205). Running it again changes
/// nothing. A fallen banner is not put back (D7).
/// </summary>
internal static class OutpostMaterializer
{
    /// <summary>Places the pieces of the site.</summary>
    /// <returns>How many structures were placed.</returns>
    public static int Materialize(
        ChunkWorld2D world, StructureCatalog structures, in OutpostSite site, ISet<long>? touchedChunks = null)
    {
        if (!site.Exists)
        {
            return 0;
        }

        int placed = 0;
        foreach (ref readonly OutpostSpot spot in OutpostLayouts.Of(in site).Pieces)
        {
            (int dx, int dy) = OutpostLayout.Orient(spot.X, spot.Y, site.Orientation);
            int x = site.TileX + dx;
            int y = site.TileY + dy;
            if ((spot.Piece == StructureKind.WarBanner && world.HasFallen(x, y)) ||
                !CavePortalMaterializer.TryPlaceWorldStructure(world, structures, x, y, spot.Piece))
            {
                continue;
            }

            placed++;
            _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)));
        }

        return placed;
    }
}
