// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Definitions;

namespace Carbon.Items.Repair;

/// <summary>The blacksmith's gold fee: <c>basePrice × percentOfBasePrice% × rarity% × restored share</c>, at least <see cref="Minimum"/>.</summary>
public sealed record RepairFeeDefinition
{
    /// <summary>Gets or sets the fee of a full repair (0 → max durability) in percent of the item's base price.</summary>
    public int PercentOfBasePrice { get; set; }

    /// <summary>Gets or sets the smallest fee of any repair.</summary>
    public long Minimum { get; set; }

    /// <summary>Gets or sets the fee multiplier per rarity, in percent.</summary>
    public RarityPercents RarityPercent { get; set; } = new();
}
