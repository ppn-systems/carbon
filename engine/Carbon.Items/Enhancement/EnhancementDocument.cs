// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Items.Enhancement;

/// <summary>JSON shape of <c>resources/config/enhancement.json</c> (ADR-024). Compiled by <see cref="EnhancementCompiler"/>.</summary>
public sealed record EnhancementDocument
{
    /// <summary>Gets the schema version.</summary>
    public int Version { get; init; }

    /// <summary>Gets the highest level the forge can reach (at most <see cref="ItemEnhancementPolicy.MaxUpgradeLevel"/>).</summary>
    public int MaxLevel { get; init; }

    /// <summary>Gets the lowest current level from which a failed attempt may drop a level (below it is safe).</summary>
    public int DowngradeMinLevel { get; init; }

    /// <summary>Gets the lowest current level from which a failed attempt may destroy the item.</summary>
    public int DestroyMinLevel { get; init; }

    /// <summary>
    /// Gets the stat bonus in percent at each level <c>0..maxLevel</c> (weapon damage, harvest power, armor and
    /// the other forged stats). Starts at 0 and never falls.
    /// </summary>
    [JsonInclude]
    public IReadOnlyList<int> StatBonusPercentByLevel { get; internal set; } = [];

    /// <summary>Gets the max-durability bonus in percent at each level <c>0..maxLevel</c>. Starts at 0 and never falls.</summary>
    [JsonInclude]
    public IReadOnlyList<int> DurabilityBonusPercentByLevel { get; internal set; } = [];

    /// <summary>Gets the per item tier gold multiplier, ingot and catalyst, one entry per tier from 1.</summary>
    [JsonInclude]
    public IReadOnlyList<EnhancementTierDefinition> Tiers { get; internal set; } = [];

    /// <summary>Gets when an attempt is announced to the whole world.</summary>
    [JsonInclude]
    public EnhancementAnnounceRules Announce { get; internal set; } = new();

    /// <summary>Gets one row per current level <c>0..maxLevel-1</c>.</summary>
    [JsonInclude]
    public IReadOnlyList<EnhancementLevelDefinition> Levels { get; internal set; } = [];

    /// <summary>Gets the protection scrolls.</summary>
    [JsonInclude]
    public IReadOnlyList<EnhancementProtectionDefinition> Protections { get; internal set; } = [];
}
