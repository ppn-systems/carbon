// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.Hud.Repair;

/// <summary>One requirement row: what is needed and what the player has. Missing rows are drawn in red.</summary>
/// <param name="Kind">What the row checks.</param>
/// <param name="ItemId">Material item id (materials only).</param>
/// <param name="Need">Quantity, gold or tier needed.</param>
/// <param name="Have">Quantity carried, gold owned or tier in reach.</param>
internal readonly record struct RepairRequirement(RepairRequirementKind Kind, uint ItemId, long Need, long Have)
{
    /// <summary>Gets whether the player meets the requirement.</summary>
    public bool IsMet => this.Have >= this.Need;
}
