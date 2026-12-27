// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Scaling;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>The hours above the kill-by-kill run: counted stage by stage, each kill paid what the server pays for it.</summary>
public sealed class EndgamePaceTests
{
    private static readonly Lazy<BalanceContent> s_content = new(() => BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory));

    [Theory]
    [InlineData(156)]
    [InlineData(240)]
    public void Kills_AboveTheRun_PayWhatTheServerPaysAHeroOfThatStage(int stage)
    {
        BalanceContent content = s_content.Value;
        EndgamePace pace = Pace(content, BalanceProfile.Fast, out _);

        IReadOnlyList<EndgameKill> kills = pace.Kills(stage);

        kills.Should().Contain(k => k.Rank == MonsterRank.Champion, "the ranks are rolled as in the run");
        kills.Where(k => !k.IsNight).Sum(k => k.Chance).Should().BeApproximately(1d, 1e-6);
        kills.Where(k => k.IsNight).Sum(k => k.Chance).Should().BeApproximately(1d, 1e-6);
        foreach (EndgameKill kill in kills)
        {
            // As MonsterWorth prices the monster's pool and a killing blow takes all of it, from a hero of the stage.
            ScaledMonsterStats monster = kill.Monster;
            float rankExperience = MonsterRankPolicy.GetExperienceMultiplier(content.Creatures.Spawning.Ranks, kill.Rank);
            ulong pool = content.Progression.KillReward.ComputeRankedKillReward(monster.MaxHealth, monster.Level, rankExperience, kill.IsNight);
            monster.Level.Should().Be(stage);
            kill.Power.Should().Be(content.Progression.KillReward.ScaleKillReward(pool, monster.Level, stage), "{0} at stage {1}", kill.Rank, stage);
        }
    }

    [Fact]
    public void Hours_OfTheFirstStageAboveTheRun_AreCloseToTheLastStageInIt()
    {
        BalanceContent content = s_content.Value;
        BalanceProfile profile = BalanceProfile.Fast;
        SimulationResult run = new ProgressionSimulator(content, profile).Run();
        EndgamePace pace = Pace(content, profile, out _);
        Carbon.Progression.Characters.PowerStageCurve curve = content.Progression.StagePower;

        double above = pace.Hours(curve.GetStagePowerThreshold(profile.TargetLevel), curve.GetStagePowerThreshold(profile.TargetLevel + 1)) * run.HoursPerHuntingHour;

        double last = run.Levels.Last(l => l.Level == profile.TargetLevel - 1).HoursInLevel;
        above.Should().BeInRange(last * 0.75d, last * 1.25d);
    }

    [Fact]
    public void Hours_OverTwoStages_AreTheSumOfEach()
    {
        BalanceContent content = s_content.Value;
        EndgamePace pace = Pace(content, BalanceProfile.Fast, out _);
        Carbon.Progression.Characters.PowerStageCurve curve = content.Progression.StagePower;
        ulong from = curve.GetStagePowerThreshold(200);
        ulong middle = curve.GetStagePowerThreshold(201);
        ulong to = curve.GetStagePowerThreshold(202);

        pace.Hours(from, to).Should().BeApproximately(pace.Hours(from, middle) + pace.Hours(middle, to), 1e-6);
    }

    private static EndgamePace Pace(BalanceContent content, BalanceProfile profile, out ProgressionSimulator simulator)
    {
        simulator = new ProgressionSimulator(content, profile);
        BuildSearch search = new(content, profile, simulator.Combat, simulator.Ladder);
        KillPower killPower = new(content.Creatures.Spawning.Ranks, content.Progression);
        return new EndgamePace(content, profile, simulator.Combat, search, killPower, simulator.Ladder.TierCount);
    }
}
