// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Creatures.Scaling;

/// <summary>
/// Rank table, rank rolls and champion affixes (<c>spawning.json → ranks</c>, ADR-048). The defaults are the values
/// that used to be hard-coded in <see cref="MonsterRankPolicy"/>.
/// </summary>
public sealed record MonsterRanksConfig
{
    /// <summary>The most affixes a config may define (one bit each in <see cref="Components.MonsterComponent.AffixMask"/>).</summary>
    public const int MaxAffixes = 8;

    /// <summary>Gets the origin distance at which the distance part of every rank chance is complete.</summary>
    [JsonInclude]
    public float DistanceScale { get; internal set; } = 3200f;

    /// <summary>Gets one tier per <see cref="MonsterRank"/>, in rank order.</summary>
    [JsonInclude]
    public IReadOnlyList<MonsterRankTierConfig> Tiers { get; internal set; } =
    [
        new() { Rank = MonsterRank.Normal },
        new() { Rank = MonsterRank.Veteran, HealthMultiplier = 1.35f, DamageMultiplier = 1.15f, ArmorMultiplier = 1.10f, MoveSpeedMultiplier = 1.03f, ExperienceMultiplier = 1.45f },
        new() { Rank = MonsterRank.Elite, HealthMultiplier = 1.85f, DamageMultiplier = 1.32f, ArmorMultiplier = 1.20f, MoveSpeedMultiplier = 1.07f, ExperienceMultiplier = 2.20f, BonusLootRolls = 1, StatusProcLevelBonus = 1 },
        new() { Rank = MonsterRank.Champion, HealthMultiplier = 2.60f, DamageMultiplier = 1.52f, ArmorMultiplier = 1.32f, MoveSpeedMultiplier = 1.11f, ExperienceMultiplier = 3.40f, BonusLootRolls = 2, StatusProcLevelBonus = 1 },
        new() { Rank = MonsterRank.Mythic, HealthMultiplier = 3.60f, DamageMultiplier = 1.80f, ArmorMultiplier = 1.50f, MoveSpeedMultiplier = 1.16f, ExperienceMultiplier = 5.00f, BonusLootRolls = 3, StatusProcLevelBonus = 2 },
        new() { Rank = MonsterRank.Boss, ExperienceMultiplier = 2.00f, StatusProcLevelBonus = 1 },
    ];

    /// <summary>Gets the roll of an elite species (it is never below <see cref="MonsterRank.Elite"/>).</summary>
    [JsonInclude]
    public MonsterRankRollConfig EliteSpecies { get; internal set; } = new()
    {
        Chances =
        [
            new() { Rank = MonsterRank.Mythic, Base = 0.08f, Distance = 0.07f, Night = 0.04f },
            new() { Rank = MonsterRank.Champion, Base = 0.24f, Distance = 0.08f },
        ],
        Fallback = MonsterRank.Elite,
    };

    /// <summary>Gets the roll of every other non-boss species.</summary>
    [JsonInclude]
    public MonsterRankRollConfig Normal { get; internal set; } = new()
    {
        Chances =
        [
            new() { Rank = MonsterRank.Mythic, Base = 0.008f, Distance = 0.022f, Night = 0.008f },
            new() { Rank = MonsterRank.Champion, Base = 0.030f, Distance = 0.050f, Night = 0.020f },
            new() { Rank = MonsterRank.Elite, Base = 0.075f, Distance = 0.075f, Night = 0.035f },
            new() { Rank = MonsterRank.Veteran, Base = 0.160f, Distance = 0.060f, Night = 0.040f },
        ],
        Fallback = MonsterRank.Normal,
    };

    /// <summary>Gets the champion affixes (none by default).</summary>
    [JsonInclude]
    public IReadOnlyList<MonsterAffixConfig> Affixes { get; internal set; } = [];
}
