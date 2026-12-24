// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy.Config;
using Carbon.Economy.Config.Modeling;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Progression.Quests;

namespace Carbon.BalanceSim;

/// <summary>
/// Runs the ADR-080 simulation and every table and check of the report: 12 Dark Fantasy Power Realms, sequential gear
/// ladder, upgrade costs, legal builds, per-biome time-to-kill outliers, unused materials and the violation list.
/// </summary>
internal static class BalanceAnalysis
{
    /// <summary>
    /// Critical rules whose fix needs an owner decision because two owner targets contradict each other, with the record
    /// that holds the decision. Empty after ADR-080 (superseding ADR-056) and ADR-081 (closing #281 and #285): every critical
    /// rule is an active zero-exception CI guard.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> PendingOwnerDecision = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>A legal build killing a same-stage boss faster than this is overpowered.</summary>
    public const double MinBossKillSeconds = 60d;

    /// <summary>TTK above this multiple of the stage's median is an outlier (and below its inverse).</summary>
    public const double OutlierRatio = 2.5d;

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
        IReadOnlyList<PowerRealmRow> realms = MeasurePowerRealms(content, profile, simulator.Combat, ladder, search, run);
        IReadOnlyList<UpgradeCostRow> upgrades = new UpgradeCostModel(content, profile).Measure(ladder, run);
        IReadOnlyList<BuildRow> builds = search.Measure();
        IReadOnlyList<LadderRow> ladderRows = TierLadder(search, ladder);
        IReadOnlyList<CombatRow> combat = CombatBands(content, simulator.Combat, run, ladder, search);
        IReadOnlyList<OutlierRow> outliers = Outliers(content, simulator.Combat, run, ladder);
        IReadOnlyList<MaterialRow> materials = Materials(content, run);
        IReadOnlyList<TowerRow> tower = TowerRewardModel.Measure(content, simulator.Combat, search, ladder, run);
        List<Violation> violations = [];
        TowerRewardModel.Check(tower, violations);
        IReadOnlyList<WorldBossRow> worldBoss = WorldBossRewardModel.Measure(content.Economy);
        WorldBossRewardModel.Check(worldBoss, violations);
        IReadOnlyList<RiftRow> rifts = RiftRewardModel.Measure(content, simulator.Combat, search, ladder, run);
        RiftRewardModel.Check(rifts, violations);
        IReadOnlyList<SignatureRow> signatures = SignatureItemModel.Measure(content, simulator.Combat, search, ladder);
        SignatureItemModel.Check(signatures, violations);
        CheckGearTiming(run, violations);
        CheckRealms(realms, violations);
        CheckInflation(content.Economy.Config, run, violations);
        CheckBuilds(builds, ladderRows, MinLairLevel(content), violations);
        CheckOutliers(outliers, violations);
        CheckPacing(run, violations);
        CheckMaterials(materials, violations);
        CheckUpgrades(upgrades, violations);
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

    private static IReadOnlyList<PowerRealmRow> MeasurePowerRealms(
        BalanceContent content,
        BalanceProfile profile,
        CombatModel combat,
        GearLadder ladder,
        BuildSearch search,
        SimulationResult run)
    {
        ProgressionConfig progression = content.Progression;
        IReadOnlyList<PowerRealmTierConfig> tiers = progression.PowerRealms.Tiers;
        List<PowerRealmRow> rows = new(tiers.Count);
        double projectedHours = run.TotalHours;
        ulong projectedPower = run.FinalPower;

        for (int i = 0; i < tiers.Count; i++)
        {
            PowerRealmTierConfig realm = tiers[i];
            ulong targetPower = Math.Max(100UL, realm.MinPower);
            int stage = progression.GetEquivalentStage(targetPower);
            bool isSimulated = realm.Tier <= run.FinalRealmTier && realm.Tier < run.RealmSnapshots.Count && run.RealmSnapshots[realm.Tier] is not null;

            CharacterLoadout hero;
            double hours;
            int skillRank;
            if (isSimulated)
            {
                hero = run.RealmSnapshots[realm.Tier]!;
                hours = run.RealmReachHours[realm.Tier];
                skillRank = run.RealmSkillRanks[realm.Tier];
            }
            else
            {
                if (targetPower > projectedPower)
                {
                    projectedHours += EstimateEndgameHours(content, profile, combat, search, ladder.TierCount, projectedPower, targetPower);
                    projectedPower = targetPower;
                }

                hero = search.Dress(ladder.TierCount, stage, ItemEnhancementPolicy.MaxUpgradeLevel, enchant: true, explicitPower: targetPower);
                hours = projectedHours;
                skillRank = ResolveSkillRankAtPower(progression, targetPower);
            }

            DerivedCharacterStats stats = combat.Stats(hero);
            Power strength = search.Assess(hero);
            rows.Add(new PowerRealmRow(
                realm.Tier,
                realm.Code,
                realm.MinPower,
                stage,
                realm.MaxCoreSteps,
                realm.MaxSpecialSteps,
                hours,
                isSimulated,
                hero.TotalCoreSteps,
                hero.TotalSpecialSteps,
                skillRank,
                stats.MaxHealth,
                combat.DamagePerSecond(hero, in stats, 0f),
                strength.NormalTimeToKill,
                strength.NormalTimeToDie));
        }

        return rows;
    }

    private static double EstimateEndgameHours(
        BalanceContent content,
        BalanceProfile profile,
        CombatModel combat,
        BuildSearch search,
        int topGearTier,
        ulong fromPower,
        ulong toPower)
    {
        ProgressionConfig progression = content.Progression;
        int startStage = Math.Max(1, progression.GetEquivalentStage(fromPower));
        int endStage = Math.Max(startStage, progression.GetEquivalentStage(toPower));
        int sampleStage = (startStage + endStage) / 2;
        ulong samplePower = fromPower + ((toPower - fromPower) / 2UL);

        CharacterLoadout hero = search.Dress(topGearTier, sampleStage, ItemEnhancementPolicy.MaxUpgradeLevel, enchant: true, explicitPower: samplePower);
        DerivedCharacterStats stats = combat.Stats(hero);
        MonsterCatalog catalog = content.Creatures.Catalog;

        double rewardPerSecondSum = 0d;
        int count = 0;
        foreach (SpawnTable table in content.Creatures.Spawning.SpawnTables)
        {
            foreach (SpawnTableEntry entry in table.Entries)
            {
                MonsterDefinition def = catalog.GetDefinition(catalog.GetIndex(entry.Monster));
                if (!def.IsSpawnableAt(sampleStage))
                {
                    continue;
                }

                ScaledMonsterStats dayMonster = combat.Monster(def, sampleStage, isNight: false, MonsterRank.Normal);
                ScaledMonsterStats nightMonster = combat.Monster(def, sampleStage, isNight: true, MonsterRank.Elite);
                double dayTtk = combat.TimeToKill(hero, in stats, def, in dayMonster);
                double nightTtk = combat.TimeToKill(hero, in stats, def, in nightMonster);
                double dayCycle = (dayTtk + profile.SecondsBetweenKills) / profile.CombatShare;
                double nightCycle = (nightTtk + profile.SecondsBetweenKills) / profile.CombatShare;
                ulong dayReward = progression.ComputeRankedKillReward(dayMonster.MaxHealth, sampleStage, 1.35f, isNight: false);
                ulong nightReward = progression.ComputeRankedKillReward(nightMonster.MaxHealth, sampleStage, 1.85f, isNight: true);
                double rate = ((1d - profile.NightShare) * dayReward / dayCycle) + (profile.NightShare * nightReward / nightCycle);
                rewardPerSecondSum += rate;
                count++;
            }
        }

        double meanPowerPerHour = count == 0 ? 1d : Math.Max(1d, rewardPerSecondSum / count * 3600d);
        return (toPower - fromPower) / meanPowerPerHour;
    }

    private static int ResolveSkillRankAtPower(ProgressionConfig progression, ulong power)
    {
        int best = 0;
        foreach (SkillTrainingRankConfig rank in progression.SkillTraining.Ranks)
        {
            if (power >= rank.RequiredPower && rank.TargetRank > best)
            {
                best = rank.TargetRank;
            }
        }

        return best;
    }

    private static IReadOnlyList<LadderRow> TierLadder(BuildSearch search, GearLadder ladder)
    {
        // At the reference stage of tier N+2: tier N maxed (+10, best enchants) against tier N+1 and N+2 at +0.
        List<LadderRow> rows = [];
        for (int tier = 1; tier + 2 <= ladder.TierCount; tier++)
        {
            int level = ladder.RequiredLevel[tier + 2];
            CharacterLoadout maxed = search.Dress(tier, level, ItemEnhancementPolicy.MaxUpgradeLevel, enchant: true);
            Power maxedPower = search.Assess(maxed);
            Power next = search.Assess(search.Dress(tier + 1, level, 0, enchant: false));
            Power twoUp = search.Assess(search.Dress(tier + 2, level, 0, enchant: false));
            rows.Add(new LadderRow(tier, level, maxedPower, next, twoUp));
        }

        return rows;
    }

    private static IReadOnlyList<CombatRow> CombatBands(BalanceContent content, CombatModel combat, SimulationResult run, GearLadder ladder, BuildSearch search)
    {
        List<CombatRow> rows = [];
        for (int level = 5; level <= run.Profile.TargetLevel; level += 5)
        {
            if (level >= run.Snapshots.Count || run.Snapshots[level] is not { } hero)
            {
                continue;
            }

            DerivedCharacterStats stats = combat.Stats(hero);
            Power power = search.Assess(hero);
            double ehp = stats.MaxHealth / Math.Max(0.01d, 1d - content.Progression.Mitigation.Physical.Evaluate(stats.Defense, level));
            rows.Add(new CombatRow(
                level,
                ladder.TierAt(level),
                run.Levels.FirstOrDefault(l => l.Level == level)?.Gear ?? string.Empty,
                stats.MaxHealth,
                ehp,
                combat.DamagePerSecond(hero, in stats, 0f),
                power));
        }

        return rows;
    }

    private static IReadOnlyList<OutlierRow> Outliers(BalanceContent content, CombatModel combat, SimulationResult run, GearLadder ladder)
    {
        List<OutlierRow> rows = [];
        MonsterCatalog catalog = content.Creatures.Catalog;
        for (int tier = 1; tier <= ladder.TierCount; tier++)
        {
            int level = Math.Min(run.Profile.TargetLevel, (ladder.RequiredLevel[tier] + Math.Min(99, ladder.BandEnd(tier))) / 2);
            if (level >= run.Snapshots.Count || run.Snapshots[level] is not { } hero)
            {
                continue;
            }

            DerivedCharacterStats stats = combat.Stats(hero);
            List<(string Biome, MonsterDefinition Def, double Ttk, double Ttd)> fights = [];
            foreach (SpawnTable table in content.Creatures.Spawning.SpawnTables)
            {
                foreach (SpawnTableEntry entry in table.Entries)
                {
                    MonsterDefinition def = catalog.GetDefinition(catalog.GetIndex(entry.Monster));
                    if (def.IsSpawnableAt(level))
                    {
                        ScaledMonsterStats monster = combat.Monster(def, level, isNight: false, MonsterRank.Normal);
                        fights.Add((table.Biome.ToString(), def, combat.TimeToKill(hero, in stats, def, in monster), combat.TimeToDie(def, in monster, MonsterRank.Normal, in stats)));
                    }
                }
            }

            if (fights.Count == 0)
            {
                continue;
            }

            double[] sorted = [.. fights.Select(f => f.Ttk).Distinct().Order()];
            double median = sorted[sorted.Length / 2];
            foreach (IGrouping<string, (string Biome, MonsterDefinition Def, double Ttk, double Ttd)> monster in fights.GroupBy(f => f.Def.Id).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                (string _, MonsterDefinition def, double ttk, double ttd) = monster.First();
                rows.Add(new OutlierRow(level, def.Id, string.Join(' ', monster.Select(m => m.Biome)), ttk, ttd, ttk / median));
            }
        }

        return rows;
    }

    private static IReadOnlyList<MaterialRow> Materials(BalanceContent content, SimulationResult run)
    {
        List<MaterialRow> rows = [];
        foreach (uint id in run.Stock.ObtainedItems)
        {
            if (content.Economy.Items.TryGet(id, out ItemCatalogEntry? item) && item.Category == ItemCategory.Resource)
            {
                rows.Add(new MaterialRow(item.Code, item.Tier, run.Stock.Obtained(id), run.Stock.Consumed(id), run.Stock.Sold(id), run.Stock.Count(id)));
            }
        }

        rows.Sort(static (a, b) => a.UsedShare.CompareTo(b.UsedShare));
        return rows;
    }

    private static void CheckGearTiming(SimulationResult run, List<Violation> violations)
    {
        double previousHours = 0d;
        foreach (GearTierRow tier in run.GearTiers)
        {
            if (tier.RequiredLevel > run.Profile.TargetLevel)
            {
                continue;
            }

            if (tier.CompleteLevel == 0)
            {
                violations.Add(new Violation(Severity.Critical, "gear-missed", Invariant($"tier {tier.Tier}"), Invariant($"kit never completed before target stage {run.Profile.TargetLevel}")));
                continue;
            }

            if (tier.SkippedSlots > 0)
            {
                violations.Add(new Violation(Severity.Critical, "tier-skip", Invariant($"tier {tier.Tier}"), Invariant($"{tier.SkippedSlots} slot(s) went from a lower tier straight past tier {tier.Tier}")));
            }

            if (tier.Tier >= 2 && tier.CompleteHours < previousHours)
            {
                violations.Add(new Violation(Severity.Critical, "gear-order", Invariant($"tier {tier.Tier}"), Invariant($"completed at {tier.CompleteHours:0.0} h before tier {tier.Tier - 1} ({previousHours:0.0} h)")));
            }

            previousHours = tier.CompleteHours;
        }
    }

    private static void CheckRealms(IReadOnlyList<PowerRealmRow> realms, List<Violation> violations)
    {
        double previousHours = -1d;
        foreach (PowerRealmRow realm in realms)
        {
            if (realm.HoursAtReach < previousHours)
            {
                violations.Add(new Violation(Severity.Critical, "realm-order", realm.Code, Invariant($"reached at {realm.HoursAtReach:0.0} h before tier {realm.Tier - 1} ({previousHours:0.0} h)")));
            }

            if (realm.NormalTimeToDie <= realm.NormalTimeToKill)
            {
                violations.Add(new Violation(Severity.Warning, "realm-survival", realm.Code, Invariant($"normal TTK {realm.NormalTimeToKill:0.0} s >= TTD {realm.NormalTimeToDie:0.0} s at stage {realm.EquivalentStage}")));
            }

            previousHours = realm.HoursAtReach;
        }
    }

    private static void CheckInflation(EconomyConfig economy, SimulationResult run, List<Violation> violations)
    {
        IReadOnlyList<GoldBandRow> bands = run.GoldBands;
        foreach (GoldBandRow band in bands)
        {
            int lookupLevel = Math.Min(band.MaxLevel, economy.MaxLevel);
            LevelRange? target = economy.DesignTargets.SinkShare.FirstOrDefault(r => r.MinLevel <= lookupLevel && lookupLevel <= r.MaxLevel);
            if (target is not null && band.SinkShare < target.Min)
            {
                violations.Add(new Violation(Severity.Warning, "gold-sinks", Invariant($"stages {band.MinLevel}–{band.MaxLevel}"), Invariant($"sinks remove {band.SinkShare:P0} of income (design minimum {target.Min:P0})")));
            }
        }

        // Unbounded: the wallet keeps growing band after band while the last band's sinks fall below the design share.
        if (bands.Count >= 3)
        {
            GoldBandRow last = bands[^1];
            bool rising = bands[^1].GoldAtEnd > bands[^2].GoldAtEnd && bands[^2].GoldAtEnd > bands[^3].GoldAtEnd;
            int lookupLevel = Math.Min(last.MaxLevel, economy.MaxLevel);
            LevelRange? target = economy.DesignTargets.SinkShare.FirstOrDefault(r => r.MinLevel <= lookupLevel && lookupLevel <= r.MaxLevel);
            if (rising && target is not null && last.SinkShare < target.Min)
            {
                violations.Add(new Violation(Severity.Critical, "gold-inflation", "endgame", Invariant($"wallet {bands[^3].GoldAtEnd:N0} → {bands[^2].GoldAtEnd:N0} → {last.GoldAtEnd:N0} with only {last.SinkShare:P0} of income sunk at stages {last.MinLevel}–{last.MaxLevel}")));
            }
        }
    }

    // The lowest level a land boss lair can have: lairs never spawn closer to the origin than
    // max(1800, activationRadius × 1.4) (LandBossLairSource constructor, engine/Carbon.Creatures/Spawning/LandBossLairSource.cs).
    private static int MinLairLevel(BalanceContent content)
    {
        float nearest = float.MaxValue;
        foreach (BossLairConfig lair in content.Creatures.Spawning.LandBossLairs)
        {
            nearest = MathF.Min(nearest, MathF.Max(1800f, lair.ActivationRadius * 1.4f));
        }

        return (int)MathF.Floor(content.Scaling.EvaluateLevel(nearest, out _));
    }

    private static void CheckBuilds(IReadOnlyList<BuildRow> builds, IReadOnlyList<LadderRow> ladder, int minLairLevel, List<Violation> violations)
    {
        foreach (BuildRow build in builds)
        {
            if (build.Level >= minLairLevel && build.Power.BossTimeToKill < MinBossKillSeconds)
            {
                string survives = build.Power.BossTimeToDie > build.Power.BossTimeToKill ? "survives" : Invariant($"would die solo in {build.Power.BossTimeToDie:0} s");
                violations.Add(new Violation(Severity.Critical, "op-boss", build.Name, Invariant($"kills a stage {build.Level} {build.Power.Boss} in {build.Power.BossTimeToKill:0} s (floor {MinBossKillSeconds:0} s; {survives})")));
            }
        }

        foreach (LadderRow row in ladder)
        {
            if (row.Maxed.Index >= row.TwoUp.Index)
            {
                violations.Add(new Violation(Severity.Critical, "op-ladder", Invariant($"tier {row.Tier} +10 enchanted"), Invariant($"power {row.Maxed.Index:0.000} ≥ a +0 tier {row.Tier + 2} player ({row.TwoUp.Index:0.000}) at stage {row.Level}")));
            }
        }
    }

    private static void CheckOutliers(IReadOnlyList<OutlierRow> outliers, List<Violation> violations)
    {
        foreach (OutlierRow row in outliers)
        {
            if (row.Ratio > OutlierRatio || row.Ratio < 1d / OutlierRatio)
            {
                violations.Add(new Violation(Severity.Warning, "ttk-outlier", Invariant($"{row.Monster} @ S{row.Level}"), Invariant($"TTK {row.TimeToKill:0.0} s = {row.Ratio:0.00}× the stage median ({row.Biomes})")));
            }
        }
    }

    private static void CheckPacing(SimulationResult run, List<Violation> violations)
    {
        for (int i = 2; i < run.Levels.Count - 1; i++)
        {
            LevelRow previous = run.Levels[i - 1];
            LevelRow current = run.Levels[i];
            if (previous.HoursInLevel > 0.10d && (current.HoursInLevel > 3d * previous.HoursInLevel || current.HoursInLevel < previous.HoursInLevel / 3d))
            {
                violations.Add(new Violation(Severity.Warning, "pacing", Invariant($"stage {current.Level}"), Invariant($"{current.HoursInLevel:0.00} h after {previous.HoursInLevel:0.00} h at stage {previous.Level}")));
            }
        }
    }

    private static void CheckMaterials(IReadOnlyList<MaterialRow> materials, List<Violation> violations)
    {
        foreach (MaterialRow row in materials)
        {
            if (row.Obtained >= 100 && row.UsedShare < 0.05d)
            {
                violations.Add(new Violation(Severity.Warning, "dead-material", row.Code, Invariant($"{row.Obtained:N0} obtained, {row.UsedShare:P1} used by crafts, upgrades, repairs and consumables")));
            }
        }
    }

    private static void CheckUpgrades(IReadOnlyList<UpgradeCostRow> upgrades, List<Violation> violations)
    {
        foreach (UpgradeCostRow row in upgrades)
        {
            (double min, double max) = row.Tier switch
            {
                <= 2 => (10d, 20d),
                <= 4 => (40d, 80d),
                _ => (120d, double.MaxValue),
            };
            if (row.ForgeHours < min || row.ForgeHours > max)
            {
                violations.Add(new Violation(Severity.Critical, "forge-grind", Invariant($"tier {row.Tier}"), Invariant($"+0 → +10 {row.Weapon} takes {row.ForgeHours:0.0} h of kill gold ({row.IncomePerHour:N0} g/h), target {min:0}–{(max == double.MaxValue ? "∞" : max.ToString("0", CultureInfo.InvariantCulture))} h")));
            }

            double minEnchant = row.Tier == 1 ? 17d : 20d;
            if (row.EnchantHours < minEnchant || row.EnchantHours > 40d)
            {
                violations.Add(new Violation(Severity.Critical, "enchant-grind", Invariant($"tier {row.Tier}"), Invariant($"a full {row.EnchantLines}-line enchant takes {row.EnchantHours:0.0} h of kill gold, target {minEnchant:0}–40 h")));
            }
        }
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Everything the report prints.</summary>
/// <param name="Run">The simulated run.</param>
/// <param name="Realms">Progression across all 12 Dark Fantasy Power Realms.</param>
/// <param name="Upgrades">Forge and enchant costs per tier.</param>
/// <param name="Builds">Legal builds, strongest first.</param>
/// <param name="Ladder">Tier N maxed vs tier N+1 and N+2.</param>
/// <param name="Combat">Damage and survival per stage band.</param>
/// <param name="Outliers">Per-monster time-to-kill per band.</param>
/// <param name="Materials">Material use.</param>
/// <param name="Violations">Flagged problems, critical first.</param>
/// <param name="Tower">Challenge tower milestones (ADR-095).</param>
internal sealed record BalanceReportData(
    SimulationResult Run,
    IReadOnlyList<PowerRealmRow> Realms,
    IReadOnlyList<UpgradeCostRow> Upgrades,
    IReadOnlyList<BuildRow> Builds,
    IReadOnlyList<LadderRow> Ladder,
    IReadOnlyList<CombatRow> Combat,
    IReadOnlyList<OutlierRow> Outliers,
    IReadOnlyList<MaterialRow> Materials,
    IReadOnlyList<Violation> Violations,
    IReadOnlyList<TowerRow> Tower)
{
    /// <summary>Gets the reward of a won base defence battle against 20 minutes of hunting (ADR-096 D6).</summary>
    public IReadOnlyList<DefenceRewardRow> Defence { get; init; } = [];

    /// <summary>Gets a world boss share against 15 minutes of hunting (ADR-102 D6).</summary>
    public IReadOnlyList<WorldBossRow> WorldBoss { get; init; } = [];
    /// <summary>Gets the hours each event's shop takes (ADR-109 D3).</summary>
    public IReadOnlyList<SeasonShopRow> SeasonShops { get; init; } = [];

    /// <summary>Gets the party rift tiers (ADR-106).</summary>
    public IReadOnlyList<RiftRow> Rifts { get; init; } = [];

    /// <summary>Gets the gold per hour of every income source other than hunting, by stage band.</summary>
    public IReadOnlyList<IncomeSourceRow> Income { get; init; } = [];

    /// <summary>Gets one spin of the lucky wheel against its stake.</summary>
    public IReadOnlyList<LuckyWheelRow> Wheel { get; init; } = [];

    /// <summary>Gets the boss signature items.</summary>
    public IReadOnlyList<SignatureRow> Signatures { get; init; } = [];

    /// <summary>Gets the critical violations.</summary>
    public IEnumerable<Violation> Critical => this.Violations.Where(v => v.Severity == Severity.Critical);

    /// <summary>Gets the critical violations no pending owner decision covers: CI fails on any of them.</summary>
    public IEnumerable<Violation> Unresolved => this.Critical.Where(v => !BalanceAnalysis.PendingOwnerDecision.ContainsKey(v.Kind));
}

/// <summary>Tier N at +10 with its best enchants against tiers N+1 and N+2 at +0.</summary>
/// <param name="Tier">Tier N.</param>
/// <param name="Level">Stage compared at (tier N+2's reference stage).</param>
/// <param name="Maxed">Tier N maxed.</param>
/// <param name="Next">Tier N+1 at +0.</param>
/// <param name="TwoUp">Tier N+2 at +0.</param>
internal sealed record LadderRow(int Tier, int Level, Power Maxed, Power Next, Power TwoUp);

/// <summary>The simulated character's fight figures at an equivalent stage.</summary>
/// <param name="Level">Equivalent monster stage.</param>
/// <param name="Band">Gear tier band.</param>
/// <param name="Gear">Equipped tiers.</param>
/// <param name="MaxHealth">Max health.</param>
/// <param name="EffectiveHealth">Max health over physical damage taken from a same-stage attacker.</param>
/// <param name="RawDps">Damage per second against no armor.</param>
/// <param name="Power">Against same-stage content.</param>
internal sealed record CombatRow(int Level, int Band, string Gear, double MaxHealth, double EffectiveHealth, double RawDps, Power Power);

/// <summary>One monster's fight against the simulated character mid-band.</summary>
/// <param name="Level">Equivalent monster stage.</param>
/// <param name="Monster">Monster id.</param>
/// <param name="Biomes">Biomes it spawns in.</param>
/// <param name="TimeToKill">Seconds to kill.</param>
/// <param name="TimeToDie">Seconds to die.</param>
/// <param name="Ratio">TTK over the stage median.</param>
internal sealed record OutlierRow(int Level, string Monster, string Biomes, double TimeToKill, double TimeToDie, double Ratio);

/// <summary>Material use over the run.</summary>
/// <param name="Code">Item code.</param>
/// <param name="Tier">Item tier.</param>
/// <param name="Obtained">Units obtained.</param>
/// <param name="Consumed">Units used by crafts and upgrades.</param>
/// <param name="Sold">Units sold.</param>
/// <param name="Held">Units held at the end.</param>
internal sealed record MaterialRow(string Code, int Tier, long Obtained, long Consumed, long Sold, long Held)
{
    /// <summary>Gets the used share.</summary>
    public double UsedShare => this.Obtained <= 0 ? 0d : (double)this.Consumed / this.Obtained;
}

/// <summary>Violation severity.</summary>
internal enum Severity
{
    /// <summary>Worth a look.</summary>
    Warning = 0,

    /// <summary>Breaks an owner rule (long grind, nothing OP, no tier skipping); CI fails.</summary>
    Critical = 1,
}

/// <summary>A flagged balance problem.</summary>
/// <param name="Severity">Severity.</param>
/// <param name="Kind">Rule id.</param>
/// <param name="Subject">What it is about.</param>
/// <param name="Detail">What was measured.</param>
internal sealed record Violation(Severity Severity, string Kind, string Subject, string Detail);
