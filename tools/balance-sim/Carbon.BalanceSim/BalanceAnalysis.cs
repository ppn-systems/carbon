// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Progression.Quests;

namespace Carbon.BalanceSim;

/// <summary>
/// Runs the ADR-080 simulation and every table and check of the report: 12 Dark Fantasy Power Realms, sequential gear
/// ladder, upgrade costs, legal builds, per-biome time-to-kill outliers, unused materials and the violation list.
/// </summary>
internal static class BalanceAnalysis
{
    /// <summary>Runs everything.</summary>
    /// <param name="content">Config.</param>
    /// <param name="profile">Player profile.</param>
    /// <returns>The analysis.</returns>
    public static BalanceReportData Analyze(BalanceContent content, BalanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(profile);
        ProgressionSimulator simulator = new(content, profile);
        SimulationResult run = simulator.Run();
        GearLadder ladder = simulator.Ladder;
        BuildSearch search = new(content, profile, simulator.Combat, ladder);
        KillPower killPower = new(content.Creatures.Spawning.Ranks, content.Progression);
        EndgamePace pace = new(content, profile, simulator.Combat, search, killPower, ladder.TierCount);
        IReadOnlyList<PowerRealmRow> realms = PowerRealmModel.Measure(content, simulator.Combat, ladder, search, pace, run);
        IReadOnlyList<UpgradeCostRow> upgrades = new UpgradeCostModel(content, profile).Measure(ladder);
        IReadOnlyList<BuildRow> builds = search.Measure();
        IReadOnlyList<LadderRow> ladderRows = TierLadderModel.Measure(search, ladder);
        IReadOnlyList<CombatRow> combat = CombatBandModel.Measure(content, simulator.Combat, run, ladder, search);
        IReadOnlyList<OutlierRow> outliers = OutlierModel.Measure(content, simulator.Combat, run, ladder);
        IReadOnlyList<MaterialRow> materials = MaterialUseModel.Measure(content, run);
        List<Violation> violations = [];
        IReadOnlyList<TowerRow> tower = TowerRewardModel.Measure(content, simulator.Combat, search, ladder, run);
        TowerRewardModel.Check(tower, violations);
        IReadOnlyList<WorldBossRow> worldBoss = WorldBossRewardModel.Measure(content.Economy);
        WorldBossRewardModel.Check(worldBoss, violations);
        IReadOnlyList<RiftRow> rifts = RiftRewardModel.Measure(content, simulator.Combat, search, ladder, run);
        RiftRewardModel.Check(rifts, violations);
        IReadOnlyList<SignatureRow> signatures = SignatureItemModel.Measure(content, simulator.Combat, search, ladder);
        SignatureItemModel.Check(signatures, violations);
        GearTimingModel.Check(run, violations);
        PowerRealmModel.Check(realms, violations);
        GoldInflationModel.Check(content.Economy.Config, run, violations);
        BossBuildModel.Check(content, builds, violations);
        TierLadderModel.Check(ladderRows, violations);
        OutlierModel.Check(outliers, violations);
        PacingModel.Check(run, violations);
        MaterialUseModel.Check(materials, violations);
        UpgradeCostModel.Check(upgrades, violations);
        IReadOnlyList<SeasonShopRow> seasons = SeasonShopModel.Measure(content.Economy, run);
        SeasonShopModel.Check(seasons, violations);
        IReadOnlyList<LuckyWheelRow> wheel = LuckyWheelRewardModel.Measure(content.Economy, run);
        LuckyWheelRewardModel.Check(wheel, violations);
        IReadOnlyList<IncomeSourceRow> income =
        [
            .. QuestRewardModel.Measure(content.Economy, QuestCatalog.LoadFromJson(content.Text("quests")), run),
            .. TreasureRewardModel.Measure(content, profile, simulator.Combat, run),
            .. FishingRewardModel.Measure(content.Economy, run),
            .. BountyRewardModel.Measure(content, profile, simulator.Combat, run, wheel.Count > 0 ? wheel[0].ExpectedValue : 0d),
        ];
        IncomeSourceRow.Check(income, violations);
        violations.Sort(static (a, b) => a.Severity != b.Severity ? b.Severity.CompareTo(a.Severity) : string.CompareOrdinal(a.Kind, b.Kind));
        return new BalanceReportData(run, realms, upgrades, builds, ladderRows, combat, outliers, materials, violations, tower)
        {
            Defence = DefenceRewardModel.Measure(content.Economy, run),
            WorldBoss = worldBoss,
            SeasonShops = seasons,
            Wheel = wheel,
            Income = income,
            Rifts = rifts,
            Signatures = signatures,
        };
    }
}
