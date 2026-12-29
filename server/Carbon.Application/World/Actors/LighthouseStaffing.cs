// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Settlements;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Application.World.Actors;

/// <summary>
/// Puts the old angler on the pier of each lighthouse as it is built (ADR-210 D5). A world builds a place once, so one
/// stands there. Called only under the world lock.
/// </summary>
internal sealed class LighthouseStaffing(VillagerStaffing staffing)
{
    /// <summary>Staffs the place when it is a lighthouse.</summary>
    public void OnPlaceRaised(PlaceKind kind, PlaceSite site)
    {
        if (kind != PlaceKind.Lighthouse)
        {
            return;
        }

        (int x, int y) = LighthouseSites.PlanOf(in site).Angler;
        _ = staffing.TryFill(SettlementCast.OldAngler, new SettlementOrigin(x, y, 0));
    }
}
