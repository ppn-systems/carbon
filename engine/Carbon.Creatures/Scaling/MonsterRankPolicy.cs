// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities;
using Carbon.Primitives.Random;

namespace Carbon.Creatures.Scaling;

/// <summary>
/// Deterministic monster rank rolling, rank-based combat/reward scaling and champion affixes, read from
/// <see cref="MonsterRanksConfig"/> (ADR-048).
/// </summary>
public static class MonsterRankPolicy
{
    /// <summary>Rolls a threat rank for a monster spawn based on species flags, world distance, and time of day.</summary>
    public static MonsterRank RollRank(MonsterRanksConfig ranks, bool isBoss, bool isEliteSpecies, float originDistance, bool isNight, float roll01)
    {
        ArgumentNullException.ThrowIfNull(ranks);
        if (isBoss)
        {
            return MonsterRank.Boss;
        }

        float distT = Math.Clamp(originDistance / ranks.DistanceScale, 0f, 1f);
        float r = Math.Clamp(roll01, 0f, 0.999999f);
        MonsterRankRollConfig roll = isEliteSpecies ? ranks.EliteSpecies : ranks.Normal;
        IReadOnlyList<MonsterRankChanceConfig> chances = roll.Chances;
        for (int i = 0; i < chances.Count; i++)
        {
            float chance = chances[i].Evaluate(distT, isNight);
            if (r < chance)
            {
                return chances[i].Rank;
            }

            r -= chance;
        }

        return roll.Fallback;
    }

    /// <summary>
    /// Rolls <see cref="MonsterRankTierConfig.AffixCount"/> distinct affixes for <paramref name="rank"/> as a bit mask
    /// over <see cref="MonsterRanksConfig.Affixes"/>. Draws from <paramref name="rng"/> only when the rank has affixes.
    /// </summary>
    public static byte RollAffixes(MonsterRanksConfig ranks, MonsterRank rank, ref DeterministicRandom rng)
    {
        ArgumentNullException.ThrowIfNull(ranks);
        int count = TierFor(ranks, rank).AffixCount;
        int available = ranks.Affixes.Count;
        byte mask = 0;
        for (int k = 0; k < count; k++)
        {
            int index = Math.Min(available - 1, (int)(rng.NextFloat() * available));
            while ((mask & (1 << index)) != 0)
            {
                index = (index + 1) % available;
            }

            mask |= (byte)(1 << index);
        }

        return mask;
    }

    /// <summary>Applies stat multipliers for <paramref name="rank"/> on top of distance/night scaling.</summary>
    public static ScaledMonsterStats ApplyRank(MonsterRanksConfig ranks, in ScaledMonsterStats stats, MonsterRank rank)
    {
        MonsterRankTierConfig tier = TierFor(ranks, rank);
        return stats with
        {
            MaxHealth = stats.MaxHealth * tier.HealthMultiplier,
            Damage = stats.Damage * tier.DamageMultiplier,
            Armor = stats.Armor * tier.ArmorMultiplier,
            MoveSpeed = stats.MoveSpeed * tier.MoveSpeedMultiplier,
        };
    }

    /// <summary>Applies the spawn-time stat multipliers of every affix in <paramref name="affixMask"/>.</summary>
    public static ScaledMonsterStats ApplyAffixes(MonsterRanksConfig ranks, in ScaledMonsterStats stats, byte affixMask)
    {
        ArgumentNullException.ThrowIfNull(ranks);
        float armor = stats.Armor;
        float speed = stats.MoveSpeed;
        for (int i = 0; i < ranks.Affixes.Count; i++)
        {
            if ((affixMask & (1 << i)) != 0)
            {
                armor *= ranks.Affixes[i].ArmorMultiplier;
                speed *= ranks.Affixes[i].MoveSpeedMultiplier;
            }
        }

        return stats with { Armor = armor, MoveSpeed = speed };
    }

    /// <summary>XP reward multiplier per monster rank.</summary>
    public static float GetExperienceMultiplier(MonsterRanksConfig ranks, MonsterRank rank) => TierFor(ranks, rank).ExperienceMultiplier;

    /// <summary>Bonus loot table rolls granted when slain.</summary>
    public static int GetBonusLootRolls(MonsterRanksConfig ranks, MonsterRank rank) => TierFor(ranks, rank).BonusLootRolls;

    /// <summary>Extra status effect level added to monster procs for higher ranks.</summary>
    public static int GetStatusProcLevelBonus(MonsterRanksConfig ranks, MonsterRank rank) => TierFor(ranks, rank).StatusProcLevelBonus;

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

    private static MonsterRankTierConfig TierFor(MonsterRanksConfig ranks, MonsterRank rank)
    {
        ArgumentNullException.ThrowIfNull(ranks);
        int index = (int)rank;
        return (uint)index < (uint)ranks.Tiers.Count ? ranks.Tiers[index] : ranks.Tiers[0];
    }
}
