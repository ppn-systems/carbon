// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Scaling;

/// <summary>
/// A server-only champion affix (<c>spawning.json → ranks.affixes</c>). Champion and Mythic monsters roll
/// <see cref="MonsterRankTierConfig.AffixCount"/> distinct affixes; clients see only the rank.
/// </summary>
public sealed class MonsterAffixConfig
{
    /// <summary>Gets the lower_snake affix id.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets the move-speed multiplier applied at spawn.</summary>
    public float MoveSpeedMultiplier { get; set; } = 1f;

    /// <summary>Gets the armor multiplier applied at spawn.</summary>
    public float ArmorMultiplier { get; set; } = 1f;

    /// <summary>Gets the share of damage dealt to a player that heals the monster.</summary>
    public float LifeStealFraction { get; set; }

    /// <summary>Gets the status effect a hit applies when the attack has no proc of its own, or <see langword="null"/>.</summary>
    public string? ProcEffectKey { get; set; }

    /// <summary>Gets the chance of <see cref="ProcEffectKey"/> per hit.</summary>
    public float ProcChance { get; set; }

    /// <summary>Gets the status level of <see cref="ProcEffectKey"/>.</summary>
    public byte ProcLevel { get; set; } = 1;
}
