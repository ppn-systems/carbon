// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Economy.Config.Modeling;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>The three rules of the way up (ADR-186): each fires on targets nothing meets and none on targets all meet.</summary>
public sealed class WayUpRulesTests
{
    private static readonly string[] s_kinds = ["pacing", "realm-hours", "kit-ore"];

    [Fact]
    public void Analyze_TargetsNothingMeets_EveryRuleIsCritical()
    {
        Violation[] found = Judge(hours: 1d, judged: 0.001d, neighbours: 1d, veins: 0.001d, kit: 0.001d);

        found.Should().Contain(v => v.Kind == "pacing" && v.Detail.Contains("neighbours", StringComparison.Ordinal));
        found.Should().Contain(v => v.Kind == "pacing" && v.Detail.Contains("veins", StringComparison.Ordinal));
        found.Should().Contain(v => v.Kind == "realm-hours");
        found.Should().Contain(v => v.Kind == "kit-ore" && v.Subject == "tier 6");
        found.Should().OnlyContain(v => v.Severity == Severity.Critical);
    }

    [Fact]
    public void Analyze_TargetsEverythingMeets_NoRuleSpeaks()
    {
        BalanceReportData probe = BalanceAnalysis.Analyze(Edit(1d, 1000d, 1000d, 1d, 1000d, tolerance: 0.99d), BalanceProfile.Fast);
        double reached = probe.Realms.Single(r => r.Tier == 9).HoursAtReach;

        Violation[] found = Judge(reached, judged: 1000d, neighbours: 1000d, veins: 1d, kit: 1000d);

        found.Should().BeEmpty();
    }

    [Fact]
    public void CheckStages_StageUnderTheJudgedHours_IsNotJudged()
    {
        WayUpTargets targets = new() { RealmHours = new Dictionary<int, double>(), JudgedStageHours = 1d, StageOverNeighbours = 2d, VeinShare = 0.5d };
        List<Violation> violations = [];

        WayUpModel.CheckStages(targets, [new StageMedian(1, 0.1d, 0d), new StageMedian(2, 0.9d, 1d), new StageMedian(3, 0.1d, 0d)], violations);

        violations.Should().BeEmpty();
    }

    [Theory]
    [InlineData(2.0d, 0)]
    [InlineData(2.01d, 1)]
    public void CheckStages_AgainstTheMeanOfBothNeighbours_AllowsTheNamedMultiple(double hours, int found)
    {
        WayUpTargets targets = new() { RealmHours = new Dictionary<int, double>(), JudgedStageHours = 1d, StageOverNeighbours = 2d, VeinShare = 0.5d };
        List<Violation> violations = [];

        WayUpModel.CheckStages(targets, [new StageMedian(1, 0.5d, 0d), new StageMedian(2, hours, 0.5d), new StageMedian(3, 1.5d, 0d)], violations);

        violations.Should().HaveCount(found);
    }

    [Fact]
    public void Stages_TheStageTheRunStoppedOn_IsNotAmongThem()
    {
        BalanceContent content = BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory);
        SimulationResult run = new ProgressionSimulator(content, BalanceProfile.Fast).Run();

        IReadOnlyList<StageMedian> stages = WayUpModel.Stages([run]);

        stages[^1].Level.Should().Be(BalanceProfile.Fast.TargetLevel - 1);
        stages[^1].Hours.Should().BePositive();
    }

    private static Violation[] Judge(double hours, double judged, double neighbours, double veins, double kit) =>
    [
        .. BalanceAnalysis.Analyze(Edit(hours, judged, neighbours, veins, kit, tolerance: 0.15d), BalanceProfile.Fast)
            .Violations.Where(v => s_kinds.Contains(v.Kind, StringComparer.Ordinal)),
    ];

    private static BalanceContent Edit(double hours, double judged, double neighbours, double veins, double kit, double tolerance) =>
        EditedConfig.Load("economy.json", json =>
        {
            System.Text.Json.Nodes.JsonNode wayUp = json["designTargets"]!["wayUp"]!;
            wayUp["realmHours"] = new System.Text.Json.Nodes.JsonObject { ["9"] = hours };
            wayUp["realmHoursTolerance"] = tolerance;
            wayUp["judgedStageHours"] = judged;
            wayUp["stageOverNeighbours"] = neighbours;
            wayUp["veinShare"] = veins;
            wayUp["kitOreHours"] = kit;
        });
}
