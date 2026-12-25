// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.BalanceSim.Tests;

/// <summary>
/// Whole-game ADR-080 balance simulation: the simulated average character plays the shipped config from stage 1
/// (<c>100 SM</c>) across the Dark Fantasy Power Realms, climbing all 6 gear tiers sequentially without skipping or
/// missing a tier, training 7-rank timed skills, and keeping boss TTK, tier ladder and gold inflation within design bounds.
/// </summary>
public sealed class BalanceSimTests(ITestOutputHelper output)
{
    private static readonly System.Lazy<BalanceContent> s_content = new(() => BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory));

    [Fact]
    public void BalanceSim_StandardProfile_NoCriticalViolations_AndCoversAllTwelvePowerRealms()
    {
        BalanceReportData data = BalanceAnalysis.Analyze(s_content.Value, BalanceProfile.Fast);

        output.WriteLine($"{data.Run.TotalHours:0.0} h to stage {data.Run.Profile.TargetLevel} ({data.Run.FinalPower:N0} SM, realm {data.Run.FinalRealmTier} {data.Run.FinalRealmCode}), {data.Run.Levels.Sum(l => l.Kills)} kills");
        foreach (Violation violation in data.Violations)
        {
            output.WriteLine($"{violation.Severity} {violation.Kind} {violation.Subject}: {violation.Detail}");
        }

        data.Realms.Should().HaveCount(12, "all 12 Dark Fantasy Power Realms (ADR-080) must be modeled");
        data.Realms.Select(r => r.HoursAtReach).Should().BeInAscendingOrder("higher Power Realms require strictly more play time");
        data.Run.GearTiers.Should().OnlyContain(g => g.CompleteLevel > 0 && g.SkippedSlots == 0, "ADR-080 supersedes ADR-056: every gear tier 1..6 completes in order without skips");
        data.Critical.Should().BeEmpty("ADR-081 resolves #281 and #285: zero critical balance violations remain");
        data.Unresolved.Should().BeEmpty("no unresolved critical violations exist");
        data.Run.Levels.Sum(l => l.Kills).Should().BeLessThan(200_000, "the CI profile stays a bounded simulation");
    }

    [Fact]
    public void BalanceSim_StandardProfile_EarlyBandsMeetSinkShare_AndCopperOreIsUsed()
    {
        BalanceReportData data = BalanceAnalysis.Analyze(s_content.Value, BalanceProfile.Fast);

        data.Violations.Where(v => v.Kind == "gold-sinks").Should().BeEmpty("every band's sinks reach designTargets.sinkShare");
        data.Materials.Single(m => m.Code == "copper_ore").Consumed.Should().BeGreaterThan(3, "the first ore keeps a use beyond the starter sword's three ingots");
    }

    [Fact]
    public void PendingOwnerDecision_IsEmpty_AfterAdr081Closure()
    {
        BalanceAnalysis.PendingOwnerDecision.Should().BeEmpty(
            "ADR-080 superseded ADR-056 and ADR-081 resolved #281/#285, leaving zero pending owner decisions");
    }

    [Fact]
    public void Simulate_SameRunKey_IsDeterministic()
    {
        BalanceProfile profile = BalanceProfile.Fast with { TargetLevel = 30 };
        SimulationResult first = new ProgressionSimulator(s_content.Value, profile).Run();
        SimulationResult second = new ProgressionSimulator(s_content.Value, profile).Run();

        second.TotalHours.Should().Be(first.TotalHours);
        second.FinalPower.Should().Be(first.FinalPower);
        second.FinalSpentPotential.Should().Be(first.FinalSpentPotential);
        second.Levels.Select(l => l.Kills).Should().Equal(first.Levels.Select(l => l.Kills));
        second.GoldBands.Select(b => b.GoldAtEnd).Should().Equal(first.GoldBands.Select(b => b.GoldAtEnd));
    }

    [Fact]
    public void Simulate_StandardProfile_ReachesTargetStageAndTrainsSkills()
    {
        SimulationResult run = new ProgressionSimulator(s_content.Value, BalanceProfile.Fast).Run();

        run.Levels[^1].Level.Should().Be(BalanceProfile.Fast.TargetLevel);
        run.GearTiers.Should().HaveCount(6);
        run.FinalRealmTier.Should().BeGreaterThanOrEqualTo(7);
        run.SkillsTrained.Should().BeGreaterThan(0);
        run.TotalHours.Should().BeGreaterThan(0d);
    }
}
