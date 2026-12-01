// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.BalanceSim.Tests;

/// <summary>
/// Whole-game balance (prompt #22): the simulated average character plays the shipped config from level 1 to 99. No
/// tier is worn early, no legal build kills a same-level boss in under a minute or matches a player two tiers up, and
/// gold never grows unbounded. Gear timing and forge/enchant hours wait on owner decisions (ADR-055, #285).
/// </summary>
public sealed class BalanceSimTests(ITestOutputHelper output)
{
    private static readonly Lazy<BalanceContent> s_content = new(() => BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory));

    [Fact]
    public void BalanceSim_StandardProfile_NoCriticalViolations()
    {
        BalanceReportData data = BalanceAnalysis.Analyze(s_content.Value, BalanceProfile.Fast);

        output.WriteLine($"{data.Run.TotalHours:0} h to level {data.Run.Profile.TargetLevel}, {data.Run.Levels.Sum(l => l.Kills)} kills");
        foreach (Violation violation in data.Violations)
        {
            output.WriteLine($"{violation.Severity} {violation.Kind} {violation.Subject}: {violation.Detail}");
        }

        // Rules in PendingOwnerDecision contradict another owner target (ADR-055, #285) and stay critical in the report
        // until the owner decides; every other critical rule (OP builds, early gear, inflation) must hold.
        data.Unresolved.Should().BeEmpty("the shipped config keeps the owner rules that no pending decision covers");
        data.Run.Levels.Sum(l => l.Kills).Should().BeLessThan(200_000, "the CI profile stays a bounded simulation");
    }

    [Fact]
    public void PendingOwnerDecision_CoversOnlyTargetConflicts()
    {
        BalanceAnalysis.PendingOwnerDecision.Keys.Should().BeEquivalentTo(
            ["gear-missed", "gear-late", "tier-skip", "forge-grind", "enchant-grind"],
            "only the documented owner-target conflicts may wait on a decision; OP, early-gear and inflation rules never do");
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
    public void Simulate_StandardProfile_ReachesTargetLevel()
    {
        SimulationResult run = new ProgressionSimulator(s_content.Value, BalanceProfile.Fast).Run();

        run.Levels[^1].Level.Should().Be(BalanceProfile.Fast.TargetLevel);
        run.GearTiers.Should().HaveCount(6);
        run.TotalHours.Should().BeGreaterThan(0d);
    }
}
