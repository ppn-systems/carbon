// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Items.Definitions;

namespace Carbon.Items.Enhancement;

/// <summary>JSON shape of <c>resources/config/enhancement.json</c> (ADR-024). Compiled by <see cref="EnhancementTable"/>.</summary>
public sealed record EnhancementDocument
{
    /// <summary>Gets or sets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the highest level the forge can reach (at most <see cref="Catalog.ItemEnhancementPolicy.MaxUpgradeLevel"/>).</summary>
    public int MaxLevel { get; set; }

    /// <summary>Gets or sets the lowest current level from which a failed attempt may drop a level (below it is safe).</summary>
    public int DowngradeMinLevel { get; set; }

    /// <summary>Gets or sets the lowest current level from which a failed attempt may destroy the item.</summary>
    public int DestroyMinLevel { get; set; }

    /// <summary>Gets or sets the gold fee multiplier per item rarity, in percent.</summary>
    public RarityPercents GoldRarityPercent { get; set; } = new();

    /// <summary>Gets or sets when an attempt is announced to the whole world.</summary>
    public EnhancementAnnounceRules Announce { get; set; } = new();

    /// <summary>Gets or sets one row per current level <c>0..maxLevel-1</c>.</summary>
    public IReadOnlyList<EnhancementLevelDefinition> Levels { get; set; } = [];

    /// <summary>Gets or sets the protection scrolls.</summary>
    public IReadOnlyList<EnhancementProtectionDefinition> Protections { get; set; } = [];
}
