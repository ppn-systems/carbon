// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities;

namespace Carbon.Creatures.Scaling;

/// <summary>
/// Rank table, rank rolls and champion affixes (<c>spawning.json → ranks</c>, ADR-048). The defaults are the values
/// that used to be hard-coded in <see cref="MonsterRankPolicy"/>.
/// </summary>
public sealed class MonsterRanksConfig
{
    /// <summary>The most affixes a config may define (one bit each in <see cref="Components.MonsterComponent.AffixMask"/>).</summary>
    public const int MaxAffixes = 8;

    /// <summary>Gets the origin distance at which the distance part of every rank chance is complete.</summary>
    public float DistanceScale { get; set; } = 3200f;

    /// <summary>Gets one tier per <see cref="MonsterRank"/>, in rank order.</summary>
    public IReadOnlyList<MonsterRankTierConfig> Tiers { get; set; } =
    [
        new() { Rank = MonsterRank.Normal },
        new() { Rank = MonsterRank.Veteran, HealthMultiplier = 1.35f, DamageMultiplier = 1.15f, ArmorMultiplier = 1.10f, MoveSpeedMultiplier = 1.03f, ExperienceMultiplier = 1.45f },
        new() { Rank = MonsterRank.Elite, HealthMultiplier = 1.85f, DamageMultiplier = 1.32f, ArmorMultiplier = 1.20f, MoveSpeedMultiplier = 1.07f, ExperienceMultiplier = 2.20f, BonusLootRolls = 1, StatusProcLevelBonus = 1 },
        new() { Rank = MonsterRank.Champion, HealthMultiplier = 2.60f, DamageMultiplier = 1.52f, ArmorMultiplier = 1.32f, MoveSpeedMultiplier = 1.11f, ExperienceMultiplier = 3.40f, BonusLootRolls = 2, StatusProcLevelBonus = 1 },
        new() { Rank = MonsterRank.Mythic, HealthMultiplier = 3.60f, DamageMultiplier = 1.80f, ArmorMultiplier = 1.50f, MoveSpeedMultiplier = 1.16f, ExperienceMultiplier = 5.00f, BonusLootRolls = 3, StatusProcLevelBonus = 2 },
        new() { Rank = MonsterRank.Boss, ExperienceMultiplier = 2.00f, StatusProcLevelBonus = 1 },
    ];

    /// <summary>Gets the roll of an elite species (it is never below <see cref="MonsterRank.Elite"/>).</summary>
    public MonsterRankRollConfig EliteSpecies { get; set; } = new()
    {
        Chances =
        [
            new() { Rank = MonsterRank.Mythic, Base = 0.08f, Distance = 0.07f, Night = 0.04f },
            new() { Rank = MonsterRank.Champion, Base = 0.24f, Distance = 0.08f },
        ],
        Fallback = MonsterRank.Elite,
    };

    /// <summary>Gets the roll of every other non-boss species.</summary>
    public MonsterRankRollConfig Normal { get; set; } = new()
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
    public IReadOnlyList<MonsterAffixConfig> Affixes { get; set; } = [];

    /// <summary>Validates the table.</summary>
    /// <exception cref="ArgumentException">Thrown when a value is inconsistent.</exception>
    public void Validate()
    {
        if (!(this.DistanceScale > 0f))
        {
            throw new ArgumentException("ranks.distanceScale must be positive.");
        }

        if (this.Tiers.Count != (int)MonsterRank.Boss + 1)
        {
            throw new ArgumentException($"ranks.tiers needs one tier per rank ({(int)MonsterRank.Boss + 1}), found {this.Tiers.Count}.");
        }

        for (int i = 0; i < this.Tiers.Count; i++)
        {
            MonsterRankTierConfig tier = this.Tiers[i];
            if (tier.Rank != (MonsterRank)i)
            {
                throw new ArgumentException($"ranks.tiers[{i}] must be '{(MonsterRank)i}', found '{tier.Rank}'.");
            }

            if (!(tier.HealthMultiplier > 0f && tier.DamageMultiplier > 0f && tier.ArmorMultiplier > 0f && tier.MoveSpeedMultiplier > 0f &&
                  tier.ExperienceMultiplier >= 0f) || tier.BonusLootRolls < 0 || tier.StatusProcLevelBonus < 0 ||
                tier.AffixCount < 0 || tier.AffixCount > this.Affixes.Count)
            {
                throw new ArgumentException($"ranks.tiers '{tier.Rank}' needs positive multipliers, non-negative rolls and bonus, and 0 <= affixCount <= the affix count.");
            }
        }

        ValidateRoll(this.EliteSpecies, "eliteSpecies");
        ValidateRoll(this.Normal, "normal");

        if (this.Affixes.Count > MaxAffixes)
        {
            throw new ArgumentException($"ranks.affixes allows at most {MaxAffixes} affixes.");
        }

        HashSet<string> ids = new(StringComparer.Ordinal);
        foreach (MonsterAffixConfig affix in this.Affixes)
        {
            if (string.IsNullOrWhiteSpace(affix.Id) || !ids.Add(affix.Id) || !(affix.MoveSpeedMultiplier > 0f) || !(affix.ArmorMultiplier > 0f) ||
                affix.LifeStealFraction is < 0f or > 1f || affix.ProcChance is < 0f or > 1f ||
                (affix.ProcEffectKey is null) != (affix.ProcChance == 0f) || affix.ProcLevel == 0)
            {
                throw new ArgumentException($"ranks.affixes '{affix.Id}' needs a unique id, positive multipliers, lifeStealFraction and procChance in [0, 1], a procEffectKey exactly when procChance > 0, and procLevel >= 1.");
            }
        }
    }

    private static void ValidateRoll(MonsterRankRollConfig roll, string name)
    {
        if (roll is null || roll.Fallback == MonsterRank.Boss)
        {
            throw new ArgumentException($"ranks.{name} needs a fallback rank below Boss.");
        }

        foreach (MonsterRankChanceConfig chance in roll.Chances)
        {
            if (chance.Rank == MonsterRank.Boss || chance.Base < 0f || chance.Distance < 0f || chance.Night < 0f ||
                chance.Base + chance.Distance + chance.Night > 1f)
            {
                throw new ArgumentException($"ranks.{name} chance '{chance.Rank}' must be below Boss with non-negative parts summing to at most 1.");
            }
        }
    }
}
