// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Scaling;

/// <summary>
/// A server-only champion affix (<c>spawning.json → ranks.affixes</c>). Champion and Mythic monsters roll
/// <see cref="MonsterRankTierConfig.AffixCount"/> distinct affixes; clients see only the rank.
/// </summary>
public sealed record MonsterAffixConfig
{
    /// <summary>Gets the lower_snake affix id.</summary>
    [JsonInclude]
    public string Id { get; internal set; } = string.Empty;

    /// <summary>Gets the move-speed multiplier applied at spawn.</summary>
    [JsonInclude]
    public float MoveSpeedMultiplier { get; internal set; } = 1f;

    /// <summary>Gets the armor multiplier applied at spawn.</summary>
    [JsonInclude]
    public float ArmorMultiplier { get; internal set; } = 1f;

    /// <summary>Gets the share of damage dealt to a player that heals the monster.</summary>
    public float LifeStealFraction { get; init; }

    /// <summary>Gets the status effect a hit applies when the attack has no proc of its own, or <see langword="null"/>.</summary>
    public string? ProcEffectKey { get; init; }

    /// <summary>Gets the chance of <see cref="ProcEffectKey"/> per hit.</summary>
    public float ProcChance { get; init; }

    /// <summary>Gets the status level of <see cref="ProcEffectKey"/>.</summary>
    [JsonInclude]
    public byte ProcLevel { get; internal set; } = 1;
}
