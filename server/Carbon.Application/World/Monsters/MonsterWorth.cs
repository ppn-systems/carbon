// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Progression;
using Carbon.Creatures;
using Carbon.Creatures.Events;
using Carbon.Creatures.Scaling;

namespace Carbon.Application.World.Monsters;

/// <summary>What killing a new monster will pay: its health, level and rank, by day, night and blood moon.</summary>
internal sealed class MonsterWorth(DerivedStats derived, CreatureSystems creatures)
{
    public ulong RewardOf(float maxHealth, in MonsterSpawnedEvent born)
    {
        float rankExpMult = MonsterRankPolicy.GetExperienceMultiplier(creatures.Spawner.Ranks, born.Rank);
        ulong reward = derived.Config.KillReward.ComputeRankedKillReward(maxHealth, born.Level, rankExpMult, born.IsNight);
        if (born.IsNight && creatures.Spawner.IsBloodMoon)
        {
            float nightMult = MathF.Max(1f, derived.Config.Experience.Kill.NightMultiplier);
            reward = (ulong)Math.Round(reward * (double)(creatures.Spawner.BloodMoon.ExperienceMultiplier / nightMult));
        }

        return reward;
    }
}
