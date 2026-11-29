// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Repair;

/// <summary>The tier each repair venue provides.</summary>
public sealed record RepairStationTiers
{
    /// <summary>Gets or sets the workbench tier.</summary>
    public int Workbench { get; set; }

    /// <summary>Gets or sets the forge anvil tier.</summary>
    public int ForgeAnvil { get; set; }

    /// <summary>Gets or sets the blacksmith NPC tier.</summary>
    public int Blacksmith { get; set; }

    /// <summary>Gets or sets how many tiles away a workbench or forge anvil still repairs.</summary>
    public int StationReachTiles { get; set; }

    /// <summary>Gets or sets how many world pixels away a blacksmith still repairs.</summary>
    public float BlacksmithReach { get; set; }
}
