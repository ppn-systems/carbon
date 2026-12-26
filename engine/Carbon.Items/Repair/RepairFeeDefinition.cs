// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Items.Definitions;

namespace Carbon.Items.Repair;

/// <summary>The blacksmith's gold fee: <c>basePrice × percentOfBasePrice% × rarity% × restored share</c>, at least <see cref="Minimum"/>.</summary>
public sealed record RepairFeeDefinition
{
    /// <summary>Gets the fee of a full repair (0 → max durability) in percent of the item's base price.</summary>
    public int PercentOfBasePrice { get; init; }

    /// <summary>Gets the smallest fee of any repair.</summary>
    public long Minimum { get; init; }

    /// <summary>Gets the fee multiplier per rarity, in percent.</summary>
    [JsonInclude]
    public RarityPercents RarityPercent { get; internal set; } = new();
}
