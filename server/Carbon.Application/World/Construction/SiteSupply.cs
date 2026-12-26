// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction;

/// <summary>What a frame at work is owed before the work of a tick: its tool and what its cost still names.</summary>
internal sealed class SiteSupply(ConstructionEngine building, BuildTools tools, MaterialDrops drops, PieceChanges changes)
{
    /// <summary>Gets the builder as the frame sees them.</summary>
    public BuildActor Equipped(in BuildActor actor, ConstructionSite site) => tools.Equipped(in actor, site);

    /// <summary>What lies on a site for an item its piece no longer costs is laid beside it, where the one at work can take it.</summary>
    public void Settle(in BuildActor actor, int anchorX, int anchorY)
    {
        if (building.Sites.SettleSite(actor, anchorX, anchorY, drops.At(anchorX, anchorY)))
        {
            changes.SiteSettled(anchorX, anchorY);
        }
    }
}
