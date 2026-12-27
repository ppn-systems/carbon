// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Scaling;
using Carbon.Progression.Config;

namespace Carbon.BalanceSim;

/// <summary>The one place that turns a kill into combat Power (SM), as the server pays it.</summary>
internal sealed class KillPower(MonsterRanksConfig ranks, ProgressionConfig progression)
{
    /// <summary>Gets the Power one hero earns for a whole kill.</summary>
    /// <param name="monster">Stats of the monster killed.</param>
    /// <param name="rank">Its rank.</param>
    /// <param name="isNight">Whether it was night.</param>
    /// <param name="heroStage">Equivalent stage of the hero's Power.</param>
    /// <returns>The reward.</returns>
    public ulong Of(in ScaledMonsterStats monster, MonsterRank rank, bool isNight, int heroStage)
    {
        float rankExperience = MonsterRankPolicy.GetExperienceMultiplier(ranks, rank);
        ulong ranked = progression.KillReward.ComputeRankedKillReward(monster.MaxHealth, monster.Level, rankExperience, isNight);
        return progression.KillReward.ScaleKillReward(ranked, monster.Level, heroStage);
    }
}
