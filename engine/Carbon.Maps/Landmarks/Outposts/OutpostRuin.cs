// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using System;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Landmarks.Outposts;

/// <summary>What becomes of a place's pieces when its banner falls (ADR-205 D11).</summary>
public static class OutpostRuin
{
    /// <summary>
    /// Marks every tile of the place as fallen, so nothing there is drawn again, and gives its pieces to nobody: anyone may
    /// repair, take down and build there. The mark lies in each chunk's own delta, so it is known wherever the place is
    /// drawn. Call under the world lock.
    /// </summary>
    public static void Release(ChunkWorld2D world, in OutpostSite site)
    {
        ArgumentNullException.ThrowIfNull(world);
        foreach (ref readonly OutpostSpot spot in OutpostLayouts.Of(in site).Pieces)
        {
            (int dx, int dy) = OutpostLayout.Orient(spot.X, spot.Y, site.Orientation);
            int x = site.TileX + dx;
            int y = site.TileY + dy;
            world.MarkFallen(x, y);
            if (world.Records.TryGetRecord(x, y, out StructureRecord record) && record.OwnerId == StructureOwners.World)
            {
                world.Records.SetRecord(x, y, record with { OwnerId = 0UL });
            }
        }
    }

    /// <summary>
    /// Puts the old chest where the layout hid it, or on the nearest free tile when something stands there (D9). Call once,
    /// when the banner falls, under the world lock.
    /// </summary>
    /// <returns><see langword="false"/> when no tile about the hiding place takes a chest.</returns>
    public static bool TryUncoverChest(ChunkWorld2D world, in OutpostSite site, out int tileX, out int tileY)
    {
        ArgumentNullException.ThrowIfNull(world);
        OutpostSpot hidden = OutpostLayouts.Of(in site).Chest;
        (int dx, int dy) = OutpostLayout.Orient(hidden.X, hidden.Y, site.Orientation);
        for (int ring = 0; ring <= OutpostLayouts.Reach; ring++)
        {
            for (int y = -ring; y <= ring; y++)
            {
                for (int x = -ring; x <= ring; x++)
                {
                    tileX = site.TileX + dx + x;
                    tileY = site.TileY + dy + y;
                    if (CavePortalMaterializer.TryPlaceWorldStructure(
                            world, world.Generator.Structures, tileX, tileY, StructureKind.OldChest))
                    {
                        return true;
                    }
                }
            }
        }

        tileX = 0;
        tileY = 0;
        return false;
    }
}
