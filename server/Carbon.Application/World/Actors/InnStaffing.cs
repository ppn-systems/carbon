// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Settlements;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Actors;

/// <summary>
/// Puts an innkeeper behind the counter of each inn as it is built (ADR-212 D4). A world builds a place once, so one
/// stands there. Called only under the world lock.
/// </summary>
internal sealed class InnStaffing(ChunkWorld2D chunkWorld, VillagerStaffing staffing)
{
    /// <summary>Staffs the place when it is an inn.</summary>
    public void OnPlaceRaised(PlaceKind kind, PlaceSite site)
    {
        if (kind != PlaceKind.Inn || chunkWorld.Generator is not IPlaceWorld places)
        {
            return;
        }

        foreach (PlaceSites sites in places.Places)
        {
            if (sites is InnSites inns)
            {
                (int x, int y) = inns.KeeperTile(in site);
                _ = staffing.TryFill(SettlementCast.Innkeeper, new SettlementOrigin(x, y, 0));
            }
        }
    }
}
