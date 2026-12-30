// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Economy.Settlements;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;

namespace Carbon.Application.World.Commerce;

/// <summary>Puts the wandering trader up in the villages it calls at and takes it away again. Call under the world lock.</summary>
internal sealed class WanderingStall(VillageSiteBuilder villages, VillagerStaffing staffing)
{
    private readonly List<WanderingVillage> _present = new(4);

    /// <summary>Puts the trader at the village, unless it stands there already or there is no room yet.</summary>
    public void Arrive(WanderingVillage village)
    {
        if (village.NetworkId != 0UL)
        {
            return;
        }

        village.NetworkId = this.TryArrive(village);
        if (village.NetworkId != 0UL)
        {
            _present.Add(village);
        }
    }

    public void RemoveDeparted(long now)
    {
        for (int i = _present.Count - 1; i >= 0; i--)
        {
            WanderingVillage village = _present[i];
            if (village.IsPresent(now))
            {
                continue;
            }

            staffing.Dismiss(village.NetworkId);
            village.NetworkId = 0UL;
            _present.RemoveAt(i);
        }
    }

    // Beside the village well (ADR-089 D1); 0 while the village's centre chunk is not loaded or no tile there is free.
    private ulong TryArrive(WanderingVillage village)
    {
        PointOfInterest poi = village.Poi;
        if (!villages.TryEnsureBuiltAt(poi.TileX, poi.TileY))
        {
            return 0UL;
        }

        SettlementOrigin origin = new(poi.TileX, poi.TileY, (byte)VillageStyles.Of(poi.Type));
        return staffing.TryFill(SettlementCast.WanderingTrader, in origin, village.DepartsAt);
    }
}
