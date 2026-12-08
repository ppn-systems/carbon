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
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Progression.Characters;
using Carbon.Economy.Config.Modeling;

namespace Carbon.BalanceSim;

/// <summary>
/// Runs the simulation and every table and check of the report: upgrade costs, legal builds, per-biome time-to-kill
/// outliers, unused materials and the violation list (prompt #22 task 3).
/// </summary>
internal static class BalanceAnalysis
{
    /// <summary>Gear tier timing tolerance: a tier may be complete up to 30 % of its band late (or affordable that early).</summary>
    public const double TierTimingTolerance = 0.30d;

    /// <summary>
    /// Critical rules whose fix needs an owner decision because two owner targets contradict each other, with the record
    /// that holds the decision. They stay critical in the report; CI fails only on critical violations outside this list.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> PendingOwnerDecision = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["gear-missed"] = "ADR-056",
        ["gear-late"] = "ADR-056",
        ["tier-skip"] = "ADR-056",
        ["forge-grind"] = "#285",
        ["enchant-grind"] = "#285",
    };

    /// <summary>Smallest timing tolerance in levels, so a narrow band (tier 1: 7 levels) does not reduce it below 2 levels.</summary>
    public const double MinTimingLevels = 2d;

    /// <summary>A legal build killing a same-level boss faster than this is overpowered.</summary>
    public const double MinBossKillSeconds = 60d;

    /// <summary>TTK above this multiple of the level's median is an outlier (and below its inverse).</summary>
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
        IReadOnlyList<UpgradeCostRow> upgrades = new UpgradeCostModel(content, profile).Measure(ladder, run);
        BuildSearch search = new(content, profile, simulator.Combat, ladder);
        IReadOnlyList<BuildRow> builds = search.Measure();
        IReadOnlyList<LadderRow> ladderRows = TierLadder(search, ladder);
        IReadOnlyList<CombatRow> combat = CombatBands(content, simulator.Combat, run, ladder, search);
        IReadOnlyList<OutlierRow> outliers = Outliers(content, simulator.Combat, run, ladder);
        IReadOnlyList<MaterialRow> materials = Materials(content, run);
        List<Violation> violations = [];
        CheckGearTiming(run, ladder, violations);
        CheckInflation(content.Economy.Config, run, violations);
        CheckBuilds(builds, ladderRows, MinLairLevel(content), violations);
        CheckOutliers(outliers, violations);
        CheckPacing(run, violations);
        CheckMaterials(materials, violations);
        CheckUpgrades(upgrades, violations);
        violations.Sort(static (a, b) => a.Severity != b.Severity ? b.Severity.CompareTo(a.Severity) : string.CompareOrdinal(a.Kind, b.Kind));
        return new BalanceReportData(run, upgrades, builds, ladderRows, combat, outliers, materials, violations);
    }

    private static IReadOnlyList<LadderRow> TierLadder(BuildSearch search, GearLadder ladder)
    {
        // At the level a tier N+2 kit is first worn: tier N maxed (+10, best enchants) against tier N+1 and N+2 at +0.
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
            if (run.Snapshots[level] is not { } hero)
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
            int level = Math.Min(run.Profile.TargetLevel, (ladder.RequiredLevel[tier] + ladder.BandEnd(tier)) / 2);
            if (run.Snapshots[level] is not { } hero)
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

    private static void CheckGearTiming(SimulationResult run, GearLadder ladder, List<Violation> violations)
    {
        foreach (GearTierRow tier in run.GearTiers)
        {
            int width = ladder.RequiredLevel[tier.Tier + 1] - tier.RequiredLevel;
            double lateBy = tier.RequiredLevel + Math.Max(MinTimingLevels, TierTimingTolerance * width);
            string band = Invariant($"levels {tier.RequiredLevel}–{tier.BandEndLevel}");
            // A kit finished only after its band is a tier the player skipped; one finished more than 30 % into its band
            // (at least 2 levels) is late. Both break the prompt's timing rule.
            if (tier.CompleteLevel == 0 || tier.CompleteLevel > tier.BandEndLevel)
            {
                string when = tier.CompleteLevel == 0 ? "never completed" : Invariant($"completed only at level {tier.CompleteLevel}");
                violations.Add(new Violation(Severity.Critical, "gear-missed", Invariant($"tier {tier.Tier}"), $"kit {when}, after its band ({band}): the tier is skipped"));
            }
            else if (tier.CompleteLevel > lateBy)
            {
                violations.Add(new Violation(Severity.Critical, "gear-late", Invariant($"tier {tier.Tier}"), Invariant($"kit complete at level {tier.CompleteLevel}, more than 30 % (min 2 levels) into {band} (limit {lateBy:0.#})")));
            }

            if (tier.Tier < 2)
            {
                continue;
            }

            int previousWidth = tier.RequiredLevel - ladder.RequiredLevel[tier.Tier - 1];
            double earlyBy = tier.RequiredLevel - Math.Max(MinTimingLevels, TierTimingTolerance * previousWidth);
            if (tier.FirstPieceLevel != 0 && tier.FirstPieceLevel < earlyBy)
            {
                violations.Add(new Violation(Severity.Critical, "gear-early", Invariant($"tier {tier.Tier}"), Invariant($"first piece worn at level {tier.FirstPieceLevel}, more than 30 % before {band} (limit {earlyBy:0.#}): a piece's requiredLevel is below its tier")));
            }

            if (tier.AffordableLevel != 0 && tier.AffordableLevel < earlyBy)
            {
                violations.Add(new Violation(Severity.Warning, "gear-early", Invariant($"tier {tier.Tier}"), Invariant($"whole kit affordable at level {tier.AffordableLevel}, more than 30 % before {band} (only the level gate holds it back)")));
            }

            if (tier.SkippedSlots > 0)
            {
                violations.Add(new Violation(Severity.Critical, "tier-skip", Invariant($"tier {tier.Tier}"), Invariant($"{tier.SkippedSlots} slot(s) went from a lower tier straight past tier {tier.Tier}")));
            }
        }
    }

    private static void CheckInflation(EconomyConfig economy, SimulationResult run, List<Violation> violations)
    {
        IReadOnlyList<GoldBandRow> bands = run.GoldBands;
        foreach (GoldBandRow band in bands)
        {
            LevelRange? target = economy.DesignTargets.SinkShare.FirstOrDefault(r => r.MinLevel <= band.MaxLevel && band.MaxLevel <= r.MaxLevel);
            if (target is not null && band.SinkShare < target.Min)
            {
                violations.Add(new Violation(Severity.Warning, "gold-sinks", Invariant($"levels {band.MinLevel}–{band.MaxLevel}"), Invariant($"sinks remove {band.SinkShare:P0} of income (design minimum {target.Min:P0})")));
            }
        }

        // Unbounded: the wallet keeps growing band after band while the last band's sinks fall below the design share.
        if (bands.Count >= 3)
        {
            GoldBandRow last = bands[^1];
            bool rising = bands[^1].GoldAtEnd > bands[^2].GoldAtEnd && bands[^2].GoldAtEnd > bands[^3].GoldAtEnd;
            LevelRange? target = economy.DesignTargets.SinkShare.FirstOrDefault(r => r.MinLevel <= last.MaxLevel && last.MaxLevel <= r.MaxLevel);
            if (rising && target is not null && last.SinkShare < target.Min)
            {
                violations.Add(new Violation(Severity.Critical, "gold-inflation", "endgame", Invariant($"wallet {bands[^3].GoldAtEnd:N0} → {bands[^2].GoldAtEnd:N0} → {last.GoldAtEnd:N0} with only {last.SinkShare:P0} of income sunk at levels {last.MinLevel}–{last.MaxLevel}")));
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
        // Any legal build that kills a same-level land boss in under a minute, whether or not it survives the fight
        // solo (a party member can hold the boss), at every level a lair can exist.
        foreach (BuildRow build in builds)
        {
            if (build.Level >= minLairLevel && build.Power.BossTimeToKill < MinBossKillSeconds)
            {
                string survives = build.Power.BossTimeToDie > build.Power.BossTimeToKill ? "survives" : Invariant($"would die solo in {build.Power.BossTimeToDie:0} s");
                violations.Add(new Violation(Severity.Critical, "op-boss", build.Name, Invariant($"kills a level {build.Level} {build.Power.Boss} in {build.Power.BossTimeToKill:0} s (floor {MinBossKillSeconds:0} s; {survives})")));
            }
        }

        foreach (LadderRow row in ladder)
        {
            if (row.Maxed.Index >= row.TwoUp.Index)
            {
                violations.Add(new Violation(Severity.Critical, "op-ladder", Invariant($"tier {row.Tier} +10 enchanted"), Invariant($"power {row.Maxed.Index:0.000} ≥ a +0 tier {row.Tier + 2} player ({row.TwoUp.Index:0.000}) at level {row.Level}")));
            }
        }
    }

    private static void CheckOutliers(IReadOnlyList<OutlierRow> outliers, List<Violation> violations)
    {
        foreach (OutlierRow row in outliers)
        {
            if (row.Ratio > OutlierRatio || row.Ratio < 1d / OutlierRatio)
            {
                violations.Add(new Violation(Severity.Warning, "ttk-outlier", Invariant($"{row.Monster} @ L{row.Level}"), Invariant($"TTK {row.TimeToKill:0.0} s = {row.Ratio:0.00}× the level median ({row.Biomes})")));
            }
        }
    }

    private static void CheckPacing(SimulationResult run, List<Violation> violations)
    {
        // A level that takes three times the previous one, or under a third of it, is a cliff in the XP curve or the gear.
        // The last row is the target level, where the run stops: it has no hours of its own.
        for (int i = 2; i < run.Levels.Count - 1; i++)
        {
            LevelRow previous = run.Levels[i - 1];
            LevelRow current = run.Levels[i];
            if (previous.HoursInLevel > 0.05d && (current.HoursInLevel > 3d * previous.HoursInLevel || current.HoursInLevel < previous.HoursInLevel / 3d))
            {
                violations.Add(new Violation(Severity.Warning, "pacing", Invariant($"level {current.Level}"), Invariant($"{current.HoursInLevel:0.00} h after {previous.HoursInLevel:0.00} h at level {previous.Level}")));
            }
        }
    }

    private static void CheckMaterials(IReadOnlyList<MaterialRow> materials, List<Violation> violations)
    {
        foreach (MaterialRow row in materials)
        {
            if (row.Obtained >= 100 && row.UsedShare < 0.05d)
            {
                violations.Add(new Violation(Severity.Warning, "dead-material", row.Code, Invariant($"{row.Obtained:N0} obtained, {row.UsedShare:P1} used by the simulated gear path (gear, forge, enchant, repair); its other uses are recipes the simulated player does not make")));
            }
        }
    }

    // The owner's forge (prompt #19) and enchant (prompt #16) grind targets, priced like their unit tests: the expected
    // gold against the kill gold per hour, here the kill gold the simulated character actually earned in the band.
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
/// <param name="Upgrades">Forge and enchant costs per tier.</param>
/// <param name="Builds">Legal builds, strongest first.</param>
/// <param name="Ladder">Tier N maxed vs tier N+1 and N+2.</param>
/// <param name="Combat">Damage and survival per level band.</param>
/// <param name="Outliers">Per-monster time-to-kill per band.</param>
/// <param name="Materials">Material use.</param>
/// <param name="Violations">Flagged problems, critical first.</param>
internal sealed record BalanceReportData(
    SimulationResult Run,
    IReadOnlyList<UpgradeCostRow> Upgrades,
    IReadOnlyList<BuildRow> Builds,
    IReadOnlyList<LadderRow> Ladder,
    IReadOnlyList<CombatRow> Combat,
    IReadOnlyList<OutlierRow> Outliers,
    IReadOnlyList<MaterialRow> Materials,
    IReadOnlyList<Violation> Violations)
{
    /// <summary>Gets the critical violations.</summary>
    public IEnumerable<Violation> Critical => this.Violations.Where(v => v.Severity == Severity.Critical);

    /// <summary>Gets the critical violations no pending owner decision covers: CI fails on any of them.</summary>
    public IEnumerable<Violation> Unresolved => this.Critical.Where(v => !BalanceAnalysis.PendingOwnerDecision.ContainsKey(v.Kind));
}

/// <summary>Tier N at +10 with its best enchants against tiers N+1 and N+2 at +0.</summary>
/// <param name="Tier">Tier N.</param>
/// <param name="Level">Level compared at (tier N+2's required level).</param>
/// <param name="Maxed">Tier N maxed.</param>
/// <param name="Next">Tier N+1 at +0.</param>
/// <param name="TwoUp">Tier N+2 at +0.</param>
internal sealed record LadderRow(int Tier, int Level, Power Maxed, Power Next, Power TwoUp);

/// <summary>The simulated character's fight figures at a level.</summary>
/// <param name="Level">Level.</param>
/// <param name="Band">Gear tier band.</param>
/// <param name="Gear">Equipped tiers.</param>
/// <param name="MaxHealth">Max health.</param>
/// <param name="EffectiveHealth">Max health over physical damage taken from a same-level attacker.</param>
/// <param name="RawDps">Damage per second against no armor.</param>
/// <param name="Power">Against same-level content.</param>
internal sealed record CombatRow(int Level, int Band, string Gear, double MaxHealth, double EffectiveHealth, double RawDps, Power Power);

/// <summary>One monster's fight against the simulated character mid-band.</summary>
/// <param name="Level">Level.</param>
/// <param name="Monster">Monster id.</param>
/// <param name="Biomes">Biomes it spawns in.</param>
/// <param name="TimeToKill">Seconds to kill.</param>
/// <param name="TimeToDie">Seconds to die.</param>
/// <param name="Ratio">TTK over the level median.</param>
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
