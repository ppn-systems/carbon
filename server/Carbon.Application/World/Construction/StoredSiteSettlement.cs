// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;

namespace Carbon.Application.World.Construction;

/// <summary>
/// Brings the sites of a loaded world in line with what their pieces cost now: deliveries of items a cost no longer names
/// are laid beside the site. Runs once, after the stored chunks are loaded, under the world lock.
/// </summary>
internal sealed class StoredSiteSettlement(ConstructionEngine building, ConstructionFeed feed, float tileSize)
{
    /// <summary>Settles every site, giving what is left over to the sink <paramref name="beside"/> makes for its anchor.</summary>
    public void Run(Func<Vector2, IMaterialSink> beside)
    {
        List<(int X, int Y)> anchors = [];
        building.Ledger.CollectSiteAnchors(anchors);
        foreach ((int x, int y) in anchors)
        {
            if (building.SettleSite(x, y, beside(new Vector2((x + 0.5f) * tileSize, (y + 0.5f) * tileSize))))
            {
                // Saved at once with the next flush, or the next start would lay the same goods out again.
                feed.MarkTileDirty(x, y);
            }
        }
    }
}
