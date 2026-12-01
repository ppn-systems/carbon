// Copyright (c) 2026 PPN Systems. All rights reserved.

using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>
/// Verifies the experience curve against the time-to-level targets in docs/progression.md §5, using the deterministic
/// <see cref="TimeToLevelSimulation"/> over the shipped configs.
/// </summary>
public sealed class TimeToLevelSimulationTests
{
    [Theory]
    [InlineData(1, 98f)]
    [InlineData(5, 290f)]
    [InlineData(9, 268f)]
    [InlineData(19, 382f)]
    [InlineData(29, 476f)]
    [InlineData(39, 717f)]
    [InlineData(49, 850f)]
    [InlineData(64, 897f)]
    [InlineData(79, 869f)]
    [InlineData(98, 1_025f)]
    public void Simulate_BalancedBuild_LevelTakesTargetMinutes(int level, float targetMinutes)
    {
        SimulatedLevel result = TimeToLevelSimulation.Simulate(level, TimeToLevelSimulation.Balanced);
        result.MinutesToNext.Should().BeInRange(
            targetMinutes * 0.7f,
            targetMinutes * 1.3f,
            $"level {level}->{level + 1} targets ~{targetMinutes} min of play (±30%)");
    }

    [Theory]
    [InlineData(1, 10, 1_990f)]
    [InlineData(10, 20, 2_530f)]
    [InlineData(20, 30, 4_520f)]
    [InlineData(30, 50, 13_900f)]
    [InlineData(50, 80, 26_900f)]
    [InlineData(80, 99, 19_000f)]
    public void MinutesBetween_BalancedBuild_BracketTakesTargetTime(int from, int to, float targetMinutes)
    {
        float minutes = TimeToLevelSimulation.MinutesBetween(from, to, TimeToLevelSimulation.Balanced);
        minutes.Should().BeInRange(targetMinutes * 0.8f, targetMinutes * 1.2f, $"levels {from}->{to} target ~{targetMinutes} min (±20%)");
    }

    [Fact]
    public void MinutesBetween_WholeCurve_TakesAboutElevenHundredRanklessHours()
    {
        // This model kills only normal-rank monsters; with the rank XP of ADR-048 the whole-game simulation
        // (tools/balance-sim, docs/balance) measures ~330 h, long enough for every gear tier inside its band (prompt #22).
        float hours = TimeToLevelSimulation.MinutesBetween(1, TimeToLevelSimulation.Config.MaxLevel, TimeToLevelSimulation.Balanced) / 60f;
        hours.Should().BeInRange(920f, 1_380f, "level 1->99 takes ~1,150 rank-less hours of play");
    }

    [Fact]
    public void Simulate_EveryLevel_KillRateMatchesEconomyModelAndFightsStaySurvivable()
    {
        for (int lv = 1; lv < TimeToLevelSimulation.Config.MaxLevel; lv++)
        {
            SimulatedLevel r = TimeToLevelSimulation.Simulate(lv, TimeToLevelSimulation.Balanced);
            r.KillsPerHour.Should().BeInRange(60f, 240f, $"economy.json assumes ~120 kills/hour (level {lv})");
            r.DayTimeToKillSeconds.Should().BeInRange(1f, 8f, $"a level-appropriate monster should die in seconds (level {lv})");
            r.HealthLostPerKill.Should().BeLessThan(0.5f, $"one on-level fight must not cost half the health bar (level {lv})");
        }
    }

    [Fact]
    public void Simulate_AlternativeBuilds_StayWithinSeventyPercentOfBalanced()
    {
        SimulatedBuild[] builds = [TimeToLevelSimulation.Tank, TimeToLevelSimulation.GlassCannon, TimeToLevelSimulation.Skirmisher];
        foreach (int lv in new[] { 5, 15, 30, 50, 70, 90 })
        {
            float balanced = TimeToLevelSimulation.Simulate(lv, TimeToLevelSimulation.Balanced).MinutesToNext;
            foreach (SimulatedBuild build in builds)
            {
                float minutes = TimeToLevelSimulation.Simulate(lv, build).MinutesToNext;
                (minutes / balanced).Should().BeInRange(0.6f, 1.7f, $"the {build.Name} build at level {lv} must stay viable without dominating");
            }
        }
    }
}
