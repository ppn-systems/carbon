// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Application.World.Progression;

/// <summary>
/// In singleplayer a kill shortens the skill in training (ADR-080). Call under the world lock.
/// </summary>
internal sealed class KillTrainingTrim(DerivedStats derived, SkillTrainingService training, TimeProvider time, bool singleplayerMode)
{
    /// <summary>A monster fell to <paramref name="player"/>, alone or in a party.</summary>
    public void OnKillLocked(PlayerState player, ushort monsterLevel, MonsterRank rank)
    {
        if (!singleplayerMode || !player.Progression.IsTrainingSkill)
        {
            return;
        }

        int stage = derived.Config.StagePower.GetEquivalentStage(player.Power);
        this.Trim(player, derived.Config.SkillTraining.ComputeSingleplayerKillTrimSeconds(stage, monsterLevel, rank));
    }

    /// <summary>A world boss fell, and <paramref name="player"/> qualified for a share at <paramref name="stage"/>.</summary>
    public void OnWorldBossKillLocked(PlayerState player, int stage, int bossLevel)
    {
        if (!singleplayerMode || !player.Progression.IsTrainingSkill)
        {
            return;
        }

        this.Trim(player, derived.Config.SkillTraining.ComputeSingleplayerKillTrimSeconds(stage, bossLevel, MonsterRank.Boss, isWorldBoss: true));
    }

    private void Trim(PlayerState player, long trimSeconds)
    {
        if (trimSeconds > 0L)
        {
            _ = training.TryShortenSkillTraining(player, trimSeconds, time.GetUtcNow().ToUnixTimeMilliseconds());
        }
    }
}
