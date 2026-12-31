// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Items.Repair;

namespace Carbon.Desktop.Hud.Economy.Repair;

/// <summary>
/// Where the player can repair from where they stand: an anvil or a workbench mends for no gold and comes first; only a
/// master blacksmith mends the highest gear.
/// </summary>
internal static class RepairPlaces
{
    /// <summary>Gets the venue a window opens at: a station in reach, else a blacksmith, else the station it lacks.</summary>
    public static RepairVenue Best(IWorldEconomyView economy)
    {
        ArgumentNullException.ThrowIfNull(economy);
        return economy.GetRepairStationTier(RepairVenue.Station) <= 0 && economy.GetRepairStationTier(RepairVenue.Blacksmith) > 0
            ? RepairVenue.Blacksmith
            : RepairVenue.Station;
    }

    /// <summary>Gets whether a station and a blacksmith are both in reach, so that the player chooses between them.</summary>
    public static bool HasBoth(IWorldEconomyView economy)
    {
        ArgumentNullException.ThrowIfNull(economy);
        return economy.GetRepairStationTier(RepairVenue.Station) > 0 && economy.GetRepairStationTier(RepairVenue.Blacksmith) > 0;
    }

    /// <summary>Gets whether a station of <paramref name="tier"/> is an anvil, not a workbench.</summary>
    public static bool IsAnvil(RepairTable table, int tier)
    {
        ArgumentNullException.ThrowIfNull(table);
        return tier >= table.Stations.ForgeAnvil;
    }

    /// <summary>
    /// Gets the line that says where the window works: <paramref name="tier"/> is the shown venue's. With nothing in reach
    /// it names every place that repairs, whichever venue was chosen.
    /// </summary>
    public static string VenueLineKey(RepairTable table, RepairVenue venue, int tier, bool stationInReach) =>
        tier > 0 ? venue == RepairVenue.Blacksmith ? "repair.venue.blacksmith" : IsAnvil(table, tier) ? "repair.venue.anvil" : "repair.venue.workbench"
        : venue == RepairVenue.Blacksmith && stationInReach ? "repair.venue.no_blacksmith"
        : "repair.venue.none";
}
