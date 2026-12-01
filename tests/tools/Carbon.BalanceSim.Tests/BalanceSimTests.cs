// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Linq;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.BalanceSim.Tests;

/// <summary>
/// Whole-game balance (prompt #22): the simulated average character plays the shipped config from level 1 to 99 and
/// no owner rule breaks — no tier skipped or worn early, no legal build that kills a same-level boss in under a minute
/// or matches a player two tiers up, and no unbounded gold growth.
/// </summary>
public sealed class BalanceSimTests(ITestOutputHelper output)
{
    private static readonly Lazy<BalanceContent> s_content = new(() => BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory));

    [Fact]
    public void BalanceSim_StandardProfile_NoCriticalViolations()
    {
        Stopwatch clock = Stopwatch.StartNew();
        BalanceReportData data = BalanceAnalysis.Analyze(s_content.Value, BalanceProfile.Fast);
        clock.Stop();

        output.WriteLine($"{data.Run.TotalHours:0} h to level {data.Run.Profile.TargetLevel} in {clock.Elapsed.TotalSeconds:0.0} s");
        foreach (Violation violation in data.Violations)
        {
            output.WriteLine($"{violation.Severity} {violation.Kind} {violation.Subject}: {violation.Detail}");
        }

        data.Critical.Should().BeEmpty("the shipped config keeps the owner rules: long grind, nothing OP, no tier skipping");
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(30), "the CI profile stays fast");
    }

    [Fact]
    public void Simulate_SameRunKey_IsDeterministic()
    {
        BalanceProfile profile = BalanceProfile.Fast with { TargetLevel = 30 };
        SimulationResult first = new ProgressionSimulator(s_content.Value, profile).Run();
        SimulationResult second = new ProgressionSimulator(s_content.Value, profile).Run();

        second.TotalHours.Should().Be(first.TotalHours);
        second.Levels.Select(l => l.Kills).Should().Equal(first.Levels.Select(l => l.Kills));
        second.GoldBands.Select(b => b.GoldAtEnd).Should().Equal(first.GoldBands.Select(b => b.GoldAtEnd));
    }

    [Fact]
    public void Simulate_StandardProfile_ReachesTargetLevelWithEveryGearTier()
    {
        SimulationResult run = new ProgressionSimulator(s_content.Value, BalanceProfile.Fast).Run();

        run.Levels[^1].Level.Should().Be(BalanceProfile.Fast.TargetLevel);
        run.GearTiers.Should().OnlyContain(t => t.CompleteLevel >= t.RequiredLevel && t.CompleteLevel <= t.BandEndLevel, "every tier's kit is worn inside its own band");
        run.TotalHours.Should().BeGreaterThan(300d, "level 99 is a long grind");
    }
}
