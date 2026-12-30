// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Scaling;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>Judges the <c>ranks</c> block: one tier per rank, the two rolls and the affixes.</summary>
internal static class MonsterRankRules
{
    public static void Require(MonsterRanksConfig ranks)
    {
        if (!(ranks.DistanceScale > 0f))
        {
            throw SpawningCompiler.Refuse("ranks.distanceScale must be positive.");
        }

        if (ranks.Tiers.Count != (int)MonsterRank.Boss + 1)
        {
            throw SpawningCompiler.Refuse($"ranks.tiers needs one tier per rank ({(int)MonsterRank.Boss + 1}), found {ranks.Tiers.Count}.");
        }

        for (int i = 0; i < ranks.Tiers.Count; i++)
        {
            MonsterRankTierConfig tier = ranks.Tiers[i] ?? throw SpawningCompiler.RefuseNull($"ranks.tiers[{i}]");
            if (tier.Rank != (MonsterRank)i)
            {
                throw SpawningCompiler.Refuse($"ranks.tiers[{i}] must be '{(MonsterRank)i}', found '{tier.Rank}'.");
            }

            if (!(tier.HealthMultiplier > 0f && tier.DamageMultiplier > 0f && tier.ArmorMultiplier > 0f && tier.MoveSpeedMultiplier > 0f &&
                  tier.ExperienceMultiplier >= 0f) || tier.BonusLootRolls < 0 || tier.StatusProcLevelBonus < 0 ||
                tier.AffixCount < 0 || tier.AffixCount > ranks.Affixes.Count)
            {
                throw SpawningCompiler.Refuse($"ranks.tiers '{tier.Rank}' needs positive multipliers, non-negative rolls and bonus, and 0 <= affixCount <= the affix count.");
            }
        }

        RequireRoll(ranks.EliteSpecies, "eliteSpecies");
        RequireRoll(ranks.Normal, "normal");

        if (ranks.Affixes.Count > MonsterRanksConfig.MaxAffixes)
        {
            throw SpawningCompiler.Refuse($"ranks.affixes allows at most {MonsterRanksConfig.MaxAffixes} affixes.");
        }

        RequireAffixes(ranks.Affixes);
    }

    private static void RequireAffixes(IReadOnlyList<MonsterAffixConfig> affixes)
    {
        HashSet<string> ids = new(StringComparer.Ordinal);
        for (int i = 0; i < affixes.Count; i++)
        {
            MonsterAffixConfig affix = affixes[i] ?? throw SpawningCompiler.RefuseNull($"ranks.affixes[{i}]");
            if (string.IsNullOrWhiteSpace(affix.Id) || !ids.Add(affix.Id) || !(affix.MoveSpeedMultiplier > 0f) || !(affix.ArmorMultiplier > 0f) ||
                affix.LifeStealFraction is < 0f or > 1f || affix.ProcChance is < 0f or > 1f ||
                (affix.ProcEffectKey is null) != (affix.ProcChance == 0f) || affix.ProcLevel == 0)
            {
                throw SpawningCompiler.Refuse($"ranks.affixes '{affix.Id}' needs a unique id, positive multipliers, lifeStealFraction and procChance in [0, 1], a procEffectKey exactly when procChance > 0, and procLevel >= 1.");
            }
        }
    }

    private static void RequireRoll(MonsterRankRollConfig roll, string name)
    {
        if (roll.Fallback == MonsterRank.Boss)
        {
            throw SpawningCompiler.Refuse($"ranks.{name} needs a fallback rank below Boss.");
        }

        for (int i = 0; i < roll.Chances.Count; i++)
        {
            MonsterRankChanceConfig chance = roll.Chances[i] ?? throw SpawningCompiler.RefuseNull($"ranks.{name}.chances[{i}]");
            if (chance.Rank == MonsterRank.Boss || chance.Base < 0f || chance.Distance < 0f || chance.Night < 0f ||
                chance.Base + chance.Distance + chance.Night > 1f)
            {
                throw SpawningCompiler.Refuse($"ranks.{name} chance '{chance.Rank}' must be below Boss with non-negative parts summing to at most 1.");
            }
        }
    }
}
