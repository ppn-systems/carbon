// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Sets.Config;

/// <summary>One bonus (<c>item_sets.json</c> <c>sets[].bonuses[]</c>).</summary>
public sealed class ItemSetBonusDefinition
{
    /// <summary>Gets or sets the worn pieces needed.</summary>
    public int Pieces { get; set; }

    /// <summary>Gets or sets the stat raised.</summary>
    public ItemSetStat Stat { get; set; }

    /// <summary>Gets or sets the percent.</summary>
    public float Value { get; set; }
}
