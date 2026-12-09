// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.Enchanting.Config;

/// <summary>JSON shape of <c>resources/config/enchantments.json</c> (ADR-052). Compiled by <see cref="EnchantmentCatalog"/>.</summary>
public sealed record EnchantmentDocument
{
    /// <summary>Gets or sets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the line caps and category budgets.</summary>
    public EnchantLimitsDefinition Limits { get; set; } = new();

    /// <summary>Gets or sets the Enchanting Scrolls and their rank odds.</summary>
    public IReadOnlyList<EnchantScrollDefinition> Ranks { get; set; } = [];

    /// <summary>Gets or sets the Cleansing and Reroll scrolls.</summary>
    public EnchantServiceScrollsDefinition Services { get; set; } = new();

    /// <summary>Gets or sets the gold cost curve.</summary>
    public EnchantCostDefinition Cost { get; set; } = new();

    /// <summary>Gets or sets the monster families the bane enchants name.</summary>
    public IReadOnlyList<EnchantFamilyDefinition> Families { get; set; } = [];

    /// <summary>Gets or sets the enchant pool.</summary>
    public IReadOnlyList<EnchantEntryDefinition> Enchants { get; set; } = [];
}
