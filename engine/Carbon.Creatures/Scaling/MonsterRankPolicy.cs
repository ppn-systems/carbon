// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities;

namespace Carbon.Creatures.Scaling;

/// <summary>
/// Deterministic monster elite/rarity rolling and rank-based combat/reward scaling (ADR-048).
/// </summary>
public static class MonsterRankPolicy
{
    /// <summary>Rolls a threat rank for a monster spawn based on species flags, world distance, and time of day.</summary>
    public static MonsterRank RollRank(bool isBoss, bool isEliteSpecies, float originDistance, bool isNight, float roll01)
    {
        if (isBoss)
        {
            return MonsterRank.Boss;
        }

        float distT = Math.Clamp(originDistance / 3200f, 0f, 1f);
        float nightBoost = isNight ? 1f : 0f;
        float r = Math.Clamp(roll01, 0f, 0.999999f);

        if (isEliteSpecies)
        {
            float mythicCut = 0.08f + (0.07f * distT) + (0.04f * nightBoost);
            float champCut = mythicCut + 0.24f + (0.08f * distT);
            return r < mythicCut
                ? MonsterRank.Mythic
                : (r < champCut ? MonsterRank.Champion : MonsterRank.Elite);
        }

        float mythicChance = 0.008f + (0.022f * distT) + (0.008f * nightBoost);
        float champChance = 0.030f + (0.050f * distT) + (0.020f * nightBoost);
        float eliteChance = 0.075f + (0.075f * distT) + (0.035f * nightBoost);
        float veteranChance = 0.160f + (0.060f * distT) + (0.040f * nightBoost);

        if (r < mythicChance)
        {
            return MonsterRank.Mythic;
        }

        r -= mythicChance;
        if (r < champChance)
        {
            return MonsterRank.Champion;
        }

        r -= champChance;
        if (r < eliteChance)
        {
            return MonsterRank.Elite;
        }

        r -= eliteChance;
        return r < veteranChance ? MonsterRank.Veteran : MonsterRank.Normal;
    }

    private readonly record struct RankSpec(
        float HealthMultiplier,
        float DamageMultiplier,
        float ArmorMultiplier,
        float MoveSpeedMultiplier,
        float ExperienceMultiplier,
        int BonusLootRolls,
        int StatusProcLevelBonus,
        string TitleKey);

    private static readonly RankSpec s_defaultSpec = new(1f, 1f, 1f, 1f, 1f, 0, 0, string.Empty);

    private static readonly RankSpec[] s_rankSpecs =
    [
        s_defaultSpec,                                                    // Normal (0)
        new(1.35f, 1.15f, 1.10f, 1.03f, 1.45f, 0, 0, "monster.rank.veteran"),  // Veteran (1)
        new(1.85f, 1.32f, 1.20f, 1.07f, 2.20f, 1, 1, "monster.rank.elite"),    // Elite (2)
        new(2.60f, 1.52f, 1.32f, 1.11f, 3.40f, 2, 1, "monster.rank.champion"), // Champion (3)
        new(3.60f, 1.80f, 1.50f, 1.16f, 5.00f, 3, 2, "monster.rank.mythic"),   // Mythic (4)
        new(1.00f, 1.00f, 1.00f, 1.00f, 2.00f, 0, 1, "monster.rank.boss"),     // Boss (5)
    ];

    private static ref readonly RankSpec SpecFor(MonsterRank rank)
    {
        uint idx = (uint)rank;
        return ref idx < (uint)s_rankSpecs.Length ? ref s_rankSpecs[idx] : ref s_defaultSpec;
    }

    /// <summary>Applies stat multipliers for <paramref name="rank"/> on top of distance/night scaling.</summary>
    public static ScaledMonsterStats ApplyRank(in ScaledMonsterStats stats, MonsterRank rank)
    {
        ref readonly RankSpec spec = ref SpecFor(rank);
        return stats with
        {
            MaxHealth = stats.MaxHealth * spec.HealthMultiplier,
            Damage = stats.Damage * spec.DamageMultiplier,
            Armor = stats.Armor * spec.ArmorMultiplier,
            MoveSpeed = stats.MoveSpeed * spec.MoveSpeedMultiplier,
        };
    }

    /// <summary>XP reward multiplier per monster rank.</summary>
    public static float GetExperienceMultiplier(MonsterRank rank) => SpecFor(rank).ExperienceMultiplier;

    /// <summary>Bonus loot table rolls granted when slain.</summary>
    public static int GetBonusLootRolls(MonsterRank rank) => SpecFor(rank).BonusLootRolls;

    /// <summary>Extra status effect level added to monster procs for higher ranks.</summary>
    public static int GetStatusProcLevelBonus(MonsterRank rank) => SpecFor(rank).StatusProcLevelBonus;

    /// <summary>Localization key for the rank title badge (empty for <see cref="MonsterRank.Normal"/>).</summary>
    public static string GetTitleKey(MonsterRank rank) => SpecFor(rank).TitleKey;
}
