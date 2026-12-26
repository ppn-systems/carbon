// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Scaling;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>The hours above the kill-by-kill run pay a kill what the server pays for it.</summary>
public sealed class EndgamePaceTests
{
    private static readonly Lazy<BalanceContent> s_content = new(() => BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory));

    [Theory]
    [InlineData(250_000_000UL, 1_500_000_000UL)]
    [InlineData(50_000_000_000UL, 200_000_000_000UL)]
    public void Encounters_AboveTheRun_PayEachKillWhatTheServerPays(ulong fromPower, ulong toPower)
    {
        BalanceContent content = s_content.Value;
        BalanceProfile profile = BalanceProfile.Fast;
        ProgressionSimulator simulator = new(content, profile);
        BuildSearch search = new(content, profile, simulator.Combat, simulator.Ladder);
        EndgamePace pace = new(content, profile, simulator.Combat, search, new KillPower(content.Creatures.Spawning.Ranks, content.Progression), simulator.Ladder.TierCount);

        IReadOnlyList<EndgameEncounter> encounters = pace.Encounters(fromPower, toPower);

        int heroStage = content.Progression.StagePower.GetEquivalentStage(fromPower + ((toPower - fromPower) / 2UL));
        encounters.Should().NotBeEmpty();
        encounters.Should().OnlyContain(e => e.Day.Rank == MonsterRank.Normal && !e.Day.IsNight && e.Night.Rank == MonsterRank.Elite && e.Night.IsNight);
        foreach (EndgameKill kill in encounters.SelectMany(e => new[] { e.Day, e.Night }))
        {
            // As MonsterSpawnService prices the monster's pool and a killing blow takes all of it.
            ScaledMonsterStats monster = kill.Monster;
            float rankExperience = MonsterRankPolicy.GetExperienceMultiplier(content.Creatures.Spawning.Ranks, kill.Rank);
            ulong pool = content.Progression.KillReward.ComputeRankedKillReward(monster.MaxHealth, monster.Level, rankExperience, kill.IsNight);
            kill.Power.Should().Be(content.Progression.KillReward.ScaleKillReward(pool, monster.Level, heroStage), "{0} at stage {1}", kill.Rank, monster.Level);
        }
    }
}
