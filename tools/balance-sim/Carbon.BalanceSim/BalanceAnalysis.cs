// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Economy.Config.Modeling;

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
        WayUpTargets targets = content.Economy.Config.DesignTargets.WayUp
            ?? throw new InvalidDataException("economy.json: designTargets.wayUp is missing.");
        ProgressionSimulator simulator = new(content, profile);
        ProgressionSimulator[] others = [.. profile.OtherJudgedKeys.Select(k => new ProgressionSimulator(content, profile with { RunKey = k }))];
        SimulationResult run = null!;
        SimulationResult[] otherRuns = new SimulationResult[others.Length];
        _ = Parallel.For(-1, others.Length, i =>
        {
            if (i < 0)
            {
                run = simulator.Run();
            }
            else
            {
                otherRuns[i] = others[i].Run();
            }
        });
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
        IReadOnlyList<WorldBossRow> worldBoss = WorldBossRewardModel.Measure(content.Economy);
        WorldBossRewardModel.Check(worldBoss, violations);
        IReadOnlyList<RiftRow> rifts = RiftRewardModel.Measure(content, simulator.Combat, search, ladder, run);
        RiftRewardModel.Check(rifts, violations);
        IReadOnlyList<SignatureRow> signatures = SignatureItemModel.Measure(content, simulator.Combat, search, ladder);
        SignatureItemModel.Check(signatures, violations);
        IReadOnlyList<GreatRockRow> greatRocks = GreatRockRewardModel.Measure(content, profile);
        GreatRockRewardModel.Check(greatRocks, violations);
        GearTimingModel.Check(run, violations);
        PowerRealmModel.Check(realms, violations);
        GoldInflationModel.Check(content.Economy.Config, run, violations);
        BossBuildModel.Check(builds, violations);
        TierLadderModel.Check(ladderRows, violations);
        OutlierModel.Check(outliers, violations);
        IReadOnlyList<DefenceRewardRow> defence = DefenceRewardModel.Measure(content.Economy, run);
        DefenceRewardModel.Check(defence, violations);
        IReadOnlyList<DefenceRewardRow> outpostChests = DefenceRewardModel.MeasureOutpostChest(content.Economy, run);
        DefenceRewardModel.Check(outpostChests, violations, "outpost-chest");
        IReadOnlyList<DefenceRewardRow> seaChests = DefenceRewardModel.MeasureSeaChest(content.Economy, run);
        DefenceRewardModel.Check(seaChests, violations, "sea-chest");
        IReadOnlyList<StageMedian> stages = WayUpModel.Stages([run, .. otherRuns]);
        WayUpModel.CheckStages(targets, stages, violations);
        WayUpModel.CheckRealms(targets, [realms, .. otherRuns.Select(r => PowerRealmModel.Measure(content, simulator.Combat, ladder, search, pace, r))], violations);
        VeinField veins = new(content, profile);
        KitOre kitOre = new(ladder, new OreDemand(content.Economy, veins), veins);
        WayUpModel.CheckKits(targets, [.. Enumerable.Range(1, ladder.TierCount).Select(kitOre.Hours)], violations);
        MaterialUseModel.Check(materials, violations);
        UpgradeCostModel.Check(upgrades, violations);
        IReadOnlyList<SeasonShopRow> seasons = SeasonShopModel.Measure(content.Economy, run);
        SeasonShopModel.Check(seasons, violations);
        double ticketValue = LuckyWheelRewardModel.SpinValue(content.Economy);
        IReadOnlyList<TowerRow> tower = TowerRewardModel.Measure(
            content, new TowerFloorClock(content, simulator.Combat), search, ladder, run, ticketValue);
        TowerRewardModel.Check(tower, violations);
        IReadOnlyList<IncomeSourceRow> income =
        [
            .. QuestRewardModel.Measure(content.Economy, content.Quests, run),
            .. TreasureRewardModel.Measure(content, profile, simulator.Combat, run),
            .. FishingRewardModel.Measure(content.Economy, run),
            .. ChargeMiningModel.Measure(content, profile, run),
            .. BountyRewardModel.Measure(content, profile, simulator.Combat, run, ticketValue),
        ];
        IncomeSourceRow.Check(income, violations);
        IReadOnlyList<UnderworldRow> underworld = UnderworldModel.Measure(content, profile, simulator.Combat, run);
        UnderworldModel.Check(underworld, violations);
        IReadOnlyList<BelowRow> below = BelowGatheringModel.Measure(content, profile);
        BelowGatheringModel.Check(below, violations);
        violations.Sort(static (a, b) => a.Severity != b.Severity ? b.Severity.CompareTo(a.Severity) : string.CompareOrdinal(a.Kind, b.Kind));
        return new BalanceReportData(run, realms, upgrades, builds, ladderRows, combat, outliers, materials, violations, tower)
        {
            Stages = stages,
            BestFarStageGrowth = GrowthFit.Best(targets, content.Progression, pace, [run, .. otherRuns]).GrowthPerStage,
            Defence = defence,
            OutpostChests = outpostChests,
            SeaChests = seaChests,
            Below = below,
            WorldBoss = worldBoss,
            SeasonShops = seasons,
            TicketValue = ticketValue,
            Income = income,
            Rifts = rifts,
            Underworld = underworld,
            UnderworldLevelOffset = content.Creatures.Spawning.ForUnderworld().LevelOffset,
            RuinReachTiles = profile.RuinReachTiles,
            Signatures = signatures,
            GreatRocks = greatRocks,
        };
    }
}
