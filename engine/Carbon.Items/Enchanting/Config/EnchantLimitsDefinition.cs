// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Enchanting.Config;

/// <summary>Line caps and per-item category budgets (<c>enchantments.json</c> <c>limits</c>).</summary>
public sealed record EnchantLimitsDefinition
{
    /// <summary>Gets or sets the line cap below <see cref="HighTierMinItemTier"/>.</summary>
    public int MaxLinesDefault { get; set; }

    /// <summary>Gets or sets the line cap from <see cref="HighTierMinItemTier"/> up.</summary>
    public int MaxLinesHighTier { get; set; }

    /// <summary>Gets or sets the first item tier that gets <see cref="MaxLinesHighTier"/>.</summary>
    public int HighTierMinItemTier { get; set; }

    /// <summary>Gets or sets the offense budget of one item, in percent points.</summary>
    public float OffenseBudgetPercent { get; set; }

    /// <summary>Gets or sets the defense budget of one item, in percent points.</summary>
    public float DefenseBudgetPercent { get; set; }

    /// <summary>Gets or sets the utility budget of one item, in percent points.</summary>
    public float UtilityBudgetPercent { get; set; }
}
