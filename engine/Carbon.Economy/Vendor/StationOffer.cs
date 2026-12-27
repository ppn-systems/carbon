// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Vendor;

/// <summary>Which windows the place a player stands at serves: crafting, the forge and repair.</summary>
/// <param name="Craft">Whether the crafting window is served.</param>
/// <param name="Enhance">Whether the forge window is served.</param>
/// <param name="Repair">Whether the repair window is served.</param>
public readonly record struct StationOffer(bool Craft, bool Enhance, bool Repair)
{
    /// <summary>Gets how many windows are served.</summary>
    public int Count => (this.Craft ? 1 : 0) + (this.Enhance ? 1 : 0) + (this.Repair ? 1 : 0);

    /// <summary>Gets whether there is anything to switch between.</summary>
    public bool IsSwitch => this.Count > 1;

    /// <summary>
    /// The rule: an anvil or a forge artisan serves the forge and crafting, a workbench or anvil crafting and repair, a master
    /// blacksmith repair.
    /// </summary>
    /// <param name="forge">Whether an anvil or a forge artisan is in reach.</param>
    /// <param name="stationRepairs">Whether a workbench or anvil is in reach.</param>
    /// <param name="smithRepairs">Whether a master blacksmith is in reach.</param>
    public static StationOffer Serving(bool forge, bool stationRepairs, bool smithRepairs) =>
        new(forge || stationRepairs, forge, stationRepairs || smithRepairs);
}
