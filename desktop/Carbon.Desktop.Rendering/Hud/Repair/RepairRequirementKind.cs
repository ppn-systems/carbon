// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.Hud.Repair;

/// <summary>What one row of the repair window's requirement list checks (ADR-028).</summary>
internal enum RepairRequirementKind : byte
{
    /// <summary>A material: <see cref="RepairRequirement.ItemId"/>, quantity needed and carried.</summary>
    Material = 0,

    /// <summary>The blacksmith's gold fee and the player's gold.</summary>
    Gold = 1,

    /// <summary>The station tier the item needs and the tier in reach.</summary>
    Station = 2,
}
