// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Economy.Vendor;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Hud.Economy.Stations;

/// <summary>What the client reads of the place, for <see cref="StationOffer"/> to rule on, and which screen that serves.</summary>
internal static class StationScreens
{
    /// <summary>Gets how far from the anvil the forge window stays open.</summary>
    public static float ForgeStayReach => InteractionReach.TalkPx + StationNpcReach.SlackPx;

    /// <summary>
    /// Reads what stands within reach while <paramref name="shown"/> is open. The open forge window reads at the reach it
    /// stays open at, so its own button does not vanish under it.
    /// </summary>
    public static StationOffer Read(IWorldEconomyView economy, StationScreen shown)
    {
        ArgumentNullException.ThrowIfNull(economy);
        float forgeReach = shown == StationScreen.Enhance ? ForgeStayReach : InteractionReach.TalkPx;
        return StationOffer.Serving(
            economy.IsNearForgeStation(forgeReach),
            economy.GetRepairStationTier(RepairVenue.Station) > 0,
            economy.GetRepairStationTier(RepairVenue.Blacksmith) > 0);
    }

    /// <summary>Gets whether <paramref name="screen"/> is served.</summary>
    public static bool Serves(this in StationOffer offer, StationScreen screen) => screen switch
    {
        StationScreen.Craft => offer.Craft,
        StationScreen.Enhance => offer.Enhance,
        StationScreen.Repair => offer.Repair,
        _ => false,
    };
}
