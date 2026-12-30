// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction.Materials;

/// <summary>What a frame at work is owed before the work of a tick: its tool and what its cost still names.</summary>
internal sealed class SiteSupply(ConstructionSites sites, BuildTools tools, MaterialDrops drops, PieceChanges changes)
{
    /// <summary>
    /// Gives the builder as the frame sees them, and lays what the site holds for an item its piece no longer costs beside
    /// it, where the one at work can take it.
    /// </summary>
    public BuildActor Supply(in BuildActor actor, ConstructionSite? site, int anchorX, int anchorY)
    {
        BuildActor equipped = site is null ? actor : tools.Equipped(in actor, site);
        if (sites.SettleSite(actor, anchorX, anchorY, drops.At(anchorX, anchorY)))
        {
            changes.SiteSettled(anchorX, anchorY);
        }

        return equipped;
    }
}
