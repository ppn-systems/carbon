// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;
using Carbon.Progression.Characters;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>Regression guards for boss lair minimum stage evaluation, boss TTK floor, and base defence reward ratios.</summary>
public sealed class BossBuildAndDefenceTests
{
    private static readonly Lazy<BalanceContent> s_content = new(() => BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory));

    [Fact]
    public void BuildSearch_Assess_NeverEvaluatesLandBossBelowMinimumLairStage()
    {
        BalanceContent content = s_content.Value;
        BalanceProfile profile = BalanceProfile.Fast;
        GearLadder ladder = new(content.Economy.Items, profile.TargetLevel, content.Economy.ItemRules.ItemSets);
        CombatModel combat = new(content);
        BuildSearch search = new(content, profile, combat, ladder);

        CharacterLoadout hero = search.Dress(1, 1, 10, true);
        Power power = search.Assess(hero);
        BossLairConfig lair = content.Creatures.Spawning.LandBossLairs.Single(l => l.Monster == power.Boss);
        int minStage = BossBuildModel.MinimumLairStage(content, lair);

        minStage.Should().BeGreaterThan(1, "land boss lairs cannot exist at stage 1");

        MonsterDefinition def = content.Creatures.Catalog.GetDefinition(content.Creatures.Catalog.GetIndex(lair.Monster));
        DerivedCharacterStats stats = combat.Stats(hero);
        ScaledMonsterStats atMinStage = combat.Monster(def, minStage, isNight: false, MonsterRank.Boss);
        ScaledMonsterStats atStageOne = combat.Monster(def, 1, isNight: false, MonsterRank.Boss);
        double ttkAtMinStage = combat.TimeToKill(hero, in stats, def, in atMinStage);
        double ttkAtStageOne = combat.TimeToKill(hero, in stats, def, in atStageOne);

        power.BossTimeToKill.Should().BeApproximately(ttkAtMinStage, 1e-6);
        power.BossTimeToKill.Should().BeGreaterThan(ttkAtStageOne);
    }

    [Fact]
    public void BossBuildModel_Check_FlagsAnyBuildUnderMinKillSeconds()
    {
        BuildRow under = new(1, 1, 10, true, new Power(100d, 1d, 10d, "gnoll_warchief", BossBuildModel.MinKillSeconds - 0.1d, 15d, 3d));
        BuildRow atFloor = new(1, 1, 10, false, new Power(100d, 1d, 10d, "gnoll_warchief", BossBuildModel.MinKillSeconds, 15d, 3d));
        List<Violation> violations = [];

        BossBuildModel.Check([under, atFloor], violations);

        violations.Should().ContainSingle(v => v.Severity == Severity.Critical && v.Kind == "op-boss" && v.Subject == under.Name);
    }

    [Theory]
    [InlineData(0.79d, true)]
    [InlineData(0.80d, false)]
    [InlineData(1.00d, false)]
    [InlineData(1.25d, false)]
    [InlineData(1.26d, true)]
    public void DefenceRewardModel_Check_FlagsOnlyOutOfBandRatios(double ratio, bool flagged)
    {
        List<Violation> violations = [];

        DefenceRewardModel.Check([new DefenceRewardRow(1, 7, ratio * 100d, 0d, 100d)], violations);

        violations.Should().HaveCount(flagged ? 1 : 0);
        if (flagged)
        {
            violations[0].Severity.Should().Be(Severity.Warning);
            violations[0].Kind.Should().Be("defence-reward");
        }
    }

    [Fact]
    public void ShippedConfig_HasNoTtkOutlierOrDefenceRewardViolations_AndAllBuildsMeetBossFloor()
    {
        BalanceReportData data = BalanceAnalysis.Analyze(s_content.Value, BalanceProfile.Fast);

        data.Violations.Where(v => v.Kind is "ttk-outlier" or "defence-reward").Should().BeEmpty();
        data.Builds.Should().NotBeEmpty().And.OnlyContain(b => b.Power.BossTimeToKill >= BossBuildModel.MinKillSeconds);
        data.Defence.Should().NotBeEmpty().And.OnlyContain(d => d.Ratio >= DefenceRewardModel.MinRatio && d.Ratio <= DefenceRewardModel.MaxRatio);
    }
}
