// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Repair;

/// <summary>The tier each repair venue provides.</summary>
public sealed record RepairStationTiers
{
    /// <summary>Gets the workbench tier.</summary>
    public int Workbench { get; init; }

    /// <summary>Gets the forge anvil tier.</summary>
    public int ForgeAnvil { get; init; }

    /// <summary>Gets the blacksmith NPC tier.</summary>
    public int Blacksmith { get; init; }

    /// <summary>Gets how many tiles away a workbench or forge anvil still repairs.</summary>
    public int StationReachTiles { get; init; }

    /// <summary>Gets how many world pixels away a blacksmith still repairs.</summary>
    public float BlacksmithReach { get; init; }
}
