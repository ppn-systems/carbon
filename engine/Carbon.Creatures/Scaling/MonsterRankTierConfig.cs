// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Creatures.Scaling;

/// <summary>Stat and reward multipliers of one <see cref="MonsterRank"/> (<c>spawning.json → ranks.tiers</c>, ADR-048).</summary>
public sealed record MonsterRankTierConfig
{
    /// <summary>Gets the rank this tier describes; tiers are listed in rank order.</summary>
    public MonsterRank Rank { get; init; }

    /// <summary>Gets the max-health multiplier.</summary>
    [JsonInclude]
    public float HealthMultiplier { get; internal set; } = 1f;

    /// <summary>Gets the damage multiplier.</summary>
    [JsonInclude]
    public float DamageMultiplier { get; internal set; } = 1f;

    /// <summary>Gets the armor multiplier.</summary>
    [JsonInclude]
    public float ArmorMultiplier { get; internal set; } = 1f;

    /// <summary>Gets the move-speed multiplier.</summary>
    [JsonInclude]
    public float MoveSpeedMultiplier { get; internal set; } = 1f;

    /// <summary>Gets the kill experience multiplier.</summary>
    [JsonInclude]
    public float ExperienceMultiplier { get; internal set; } = 1f;

    /// <summary>Gets the extra loot table rolls on kill.</summary>
    public int BonusLootRolls { get; init; }

    /// <summary>Gets the extra status level added to the monster's procs.</summary>
    public int StatusProcLevelBonus { get; init; }

    /// <summary>Gets how many distinct champion affixes a monster of this rank rolls (server-only).</summary>
    public int AffixCount { get; init; }
}
