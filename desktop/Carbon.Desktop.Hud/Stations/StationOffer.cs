// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Hud.Stations;

/// <summary>
/// Which windows the place the player stands at serves: an anvil or a master blacksmith serves all three, a workbench
/// crafting and repair. A place that serves one window offers no switch.
/// </summary>
/// <param name="Craft">Whether the crafting window is served.</param>
/// <param name="Enhance">Whether the forge window is served.</param>
/// <param name="Repair">Whether the repair window is served.</param>
public readonly record struct StationOffer(bool Craft, bool Enhance, bool Repair)
{
    /// <summary>Gets how many windows are served.</summary>
    public int Count => (this.Craft ? 1 : 0) + (this.Enhance ? 1 : 0) + (this.Repair ? 1 : 0);

    /// <summary>Gets whether there is anything to switch between.</summary>
    public bool IsSwitch => this.Count > 1;

    /// <summary>Gets whether <paramref name="screen"/> is served.</summary>
    public bool Serves(StationScreen screen) => screen switch
    {
        StationScreen.Craft => this.Craft,
        StationScreen.Enhance => this.Enhance,
        StationScreen.Repair => this.Repair,
        _ => false,
    };

    /// <summary>Reads what stands within reach.</summary>
    public static StationOffer Of(IWorldEconomyView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        bool forge = world.IsNearForgeStation();
        bool bench = world.GetRepairStationTier(RepairVenue.Station) > 0;
        bool smith = world.GetRepairStationTier(RepairVenue.Blacksmith) > 0;
        return new StationOffer(forge || bench, forge, bench || smith);
    }
}
