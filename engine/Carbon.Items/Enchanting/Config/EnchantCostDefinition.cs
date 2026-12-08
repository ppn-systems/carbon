// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Enchanting.Config;

/// <summary>The gold cost curve (<c>enchantments.json</c> <c>cost</c>).</summary>
public sealed record EnchantCostDefinition
{
    /// <summary>Gets or sets the gold of the first enchant per item tier 1..6.</summary>
    public IReadOnlyList<long> BaseGoldByTier { get; set; } = [];

    /// <summary>Gets or sets the growth per enchant ever applied, in percent (160 = ×1.6).</summary>
    public int GrowthPercent { get; set; }

    /// <summary>Gets or sets the cap of the growth factor.</summary>
    public int MaxGrowthMultiplier { get; set; }

    /// <summary>Gets or sets the gold of a cleanse or reroll, in percent of the item's current grown enchant cost.</summary>
    public int ServiceGoldPercent { get; set; }
}
