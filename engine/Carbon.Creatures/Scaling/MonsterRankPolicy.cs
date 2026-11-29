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

    /// <summary>Applies stat multipliers for <paramref name="rank"/> on top of distance/night scaling.</summary>
    public static ScaledMonsterStats ApplyRank(in ScaledMonsterStats stats, MonsterRank rank)
    {
        (float hpMul, float dmgMul, float armMul, float spdMul) = rank switch
        {
            MonsterRank.Veteran => (1.35f, 1.15f, 1.10f, 1.03f),
            MonsterRank.Elite => (1.85f, 1.32f, 1.20f, 1.07f),
            MonsterRank.Champion => (2.60f, 1.52f, 1.32f, 1.11f),
            MonsterRank.Mythic => (3.60f, 1.80f, 1.50f, 1.16f),
            MonsterRank.Normal or MonsterRank.Boss or _ => (1f, 1f, 1f, 1f),
        };

        return stats with
        {
            MaxHealth = stats.MaxHealth * hpMul,
            Damage = stats.Damage * dmgMul,
            Armor = stats.Armor * armMul,
            MoveSpeed = stats.MoveSpeed * spdMul,
        };
    }

    /// <summary>XP reward multiplier per monster rank.</summary>
    public static float GetExperienceMultiplier(MonsterRank rank) => rank switch
    {
        MonsterRank.Veteran => 1.45f,
        MonsterRank.Elite => 2.20f,
        MonsterRank.Champion => 3.40f,
        MonsterRank.Mythic => 5.00f,
        MonsterRank.Boss => 2.00f,
        MonsterRank.Normal or _ => 1f,
    };

    /// <summary>Bonus loot table rolls granted when slain.</summary>
    public static int GetBonusLootRolls(MonsterRank rank) => rank switch
    {
        MonsterRank.Elite => 1,
        MonsterRank.Champion => 2,
        MonsterRank.Mythic => 3,
        MonsterRank.Normal or MonsterRank.Veteran or MonsterRank.Boss or _ => 0,
    };

    /// <summary>Extra status effect level added to monster procs for higher ranks.</summary>
    public static int GetStatusProcLevelBonus(MonsterRank rank) => rank switch
    {
        MonsterRank.Elite => 1,
        MonsterRank.Champion => 1,
        MonsterRank.Mythic => 2,
        MonsterRank.Boss => 1,
        MonsterRank.Normal or MonsterRank.Veteran or _ => 0,
    };

    /// <summary>Localization key for the rank title badge (empty for <see cref="MonsterRank.Normal"/>).</summary>
    public static string GetTitleKey(MonsterRank rank) => rank switch
    {
        MonsterRank.Veteran => "monster.rank.veteran",
        MonsterRank.Elite => "monster.rank.elite",
        MonsterRank.Champion => "monster.rank.champion",
        MonsterRank.Mythic => "monster.rank.mythic",
        MonsterRank.Boss => "monster.rank.boss",
        MonsterRank.Normal or _ => string.Empty,
    };
}
