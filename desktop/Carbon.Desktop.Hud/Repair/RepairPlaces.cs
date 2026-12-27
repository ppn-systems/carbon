// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Hud.Repair;

/// <summary>
/// Where the player can repair from where they stand: an anvil or a workbench mends for no gold and comes first; only a
/// master blacksmith mends the highest gear.
/// </summary>
internal static class RepairPlaces
{
    /// <summary>Gets the venue a window opens at: a station in reach, else a blacksmith, else the station it lacks.</summary>
    public static RepairVenue Best(IWorldEconomyView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.GetRepairStationTier(RepairVenue.Station) <= 0 && world.GetRepairStationTier(RepairVenue.Blacksmith) > 0
            ? RepairVenue.Blacksmith
            : RepairVenue.Station;
    }

    /// <summary>Gets whether a station and a blacksmith are both in reach, so that the player chooses between them.</summary>
    public static bool HasBoth(IWorldEconomyView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.GetRepairStationTier(RepairVenue.Station) > 0 && world.GetRepairStationTier(RepairVenue.Blacksmith) > 0;
    }
}
