// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;

namespace Carbon.Creatures.Scaling;

/// <summary>Stat and reward multipliers of one <see cref="MonsterRank"/> (<c>spawning.json → ranks.tiers</c>, ADR-048).</summary>
public sealed class MonsterRankTierConfig
{
    /// <summary>Gets the rank this tier describes; tiers are listed in rank order.</summary>
    public MonsterRank Rank { get; set; }

    /// <summary>Gets the max-health multiplier.</summary>
    public float HealthMultiplier { get; set; } = 1f;

    /// <summary>Gets the damage multiplier.</summary>
    public float DamageMultiplier { get; set; } = 1f;

    /// <summary>Gets the armor multiplier.</summary>
    public float ArmorMultiplier { get; set; } = 1f;

    /// <summary>Gets the move-speed multiplier.</summary>
    public float MoveSpeedMultiplier { get; set; } = 1f;

    /// <summary>Gets the kill experience multiplier.</summary>
    public float ExperienceMultiplier { get; set; } = 1f;

    /// <summary>Gets the extra loot table rolls on kill.</summary>
    public int BonusLootRolls { get; set; }

    /// <summary>Gets the extra status level added to the monster's procs.</summary>
    public int StatusProcLevelBonus { get; set; }

    /// <summary>Gets how many distinct champion affixes a monster of this rank rolls (server-only).</summary>
    public int AffixCount { get; set; }
}
