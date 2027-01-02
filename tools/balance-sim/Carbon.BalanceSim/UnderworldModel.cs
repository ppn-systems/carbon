// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;
using Carbon.Economy.Loot;
using Carbon.Maps.Biomes;
using Carbon.Primitives.Random;
using Carbon.Progression.Characters;

namespace Carbon.BalanceSim;

/// <summary>
/// The underworld (ADR-227), which the run does not walk: what an hour of hunting gives there against an hour on the
/// surface, for the run's hero of a level against monsters of that level. The species and their chances are those of the
/// underworld's habitats, and a kill pays what the block <c>underworld</c> of <c>spawning.json</c> says.
/// </summary>
internal static class UnderworldModel
{
    /// <summary>The least an hour below may be worth, in hours above.</summary>
    public const double Least = 1.2d;

    /// <summary>The most an hour below may be worth, in hours above.</summary>
    public const double Most = 1.4d;

    // Kills rolled for the mean loot of one species at one rank and level.
    private const int LootSamples = 4000;

    private static readonly int[] s_levels = [20, 30, 40, 50, 60, 70, 80, 90, 100];

    /// <summary>One row per level the run reached.</summary>
    public static IReadOnlyList<UnderworldRow> Measure(BalanceContent content, BalanceProfile profile, CombatModel combat, SimulationResult run)
    {
        SpawningConfig below = content.Creatures.Spawning.ForUnderworld();
        List<SpawnTable> deep = [.. content.Creatures.Spawning.SpawnTables.Where(t => BiomeLand.IsDeep(t.Biome))];
        if (deep.Count == 0)
        {
            return [];
        }

        LandSpawns surface = new(content, combat);
        LandSpawns underworld = new(content, combat, deep, below.LevelOffset);
        List<UnderworldRow> rows = [];
        foreach (int level in s_levels)
        {
            if (level >= run.Snapshots.Count || run.Snapshots[level] is not { } hero)
            {
                continue;
            }

            DerivedCharacterStats stats = combat.Stats(hero);
            HuntingHour above = Hour(content, profile, combat, hero, in stats, level, 1d, (surface, false, 1d - profile.NightShare), (surface, true, profile.NightShare));
            HuntingHour deeper = Hour(content, profile, combat, hero, in stats, level, below.ExperienceMultiplier, (underworld, false, 1d - profile.NightShare), (underworld, true, profile.NightShare));
            rows.Add(new UnderworldRow(level, above, deeper));
        }

        return rows;
    }

    /// <summary>Flags a level whose hour below is off target.</summary>
    public static void Check(IReadOnlyList<UnderworldRow> rows, List<Violation> violations)
    {
        foreach (UnderworldRow row in rows)
        {
            if (row.Worth < Least || row.Worth > Most)
            {
                violations.Add(new Violation(Severity.Critical, "underworld-worth", string.Create(CultureInfo.InvariantCulture, $"level {row.Level}"), string.Create(CultureInfo.InvariantCulture, $"an hour below is worth {row.Worth:0.00} above (SM {row.PowerShare:0.00}, gold {row.GoldShare:0.00}), target {Least:0.0#}-{Most:0.0#}")));
            }
        }
    }

    private static HuntingHour Hour(
        BalanceContent content,
        BalanceProfile profile,
        CombatModel combat,
        CharacterLoadout hero,
        in DerivedCharacterStats stats,
        int level,
        double experience,
        params ReadOnlySpan<(LandSpawns Spawns, bool IsNight, double Share)> parts)
    {
        KillPower killPower = new(content.Creatures.Spawning.Ranks, content.Progression);
        int stage = content.Progression.StagePower.GetEquivalentStage(hero.Power);
        double seconds = 0d;
        double power = 0d;
        double gold = 0d;
        double danger = 0d;
        foreach ((LandSpawns spawns, bool isNight, double share) in parts)
        {
            foreach ((MonsterDefinition def, MonsterRank rank, double chance) in spawns.Odds(level, isNight))
            {
                double weight = chance * share;
                ScaledMonsterStats monster = combat.Monster(def, level, isNight, rank);
                double ttk = combat.TimeToKill(hero, in stats, def, in monster);
                double ttd = combat.TimeToDie(def, in monster, rank, in stats);
                seconds += weight * (ttk + profile.SecondsBetweenKills) / profile.CombatShare;
                power += weight * experience * killPower.Of(in monster, rank, isNight, stage);
                gold += weight * Loot(content, def, in monster, rank, stage);
                danger += double.IsPositiveInfinity(ttd) ? 0d : weight * ttk / ttd;
            }
        }

        // Deaths as the run charges them, and the walk back from each.
        double deaths = profile.BaseDeathsPerHour * Math.Clamp(danger / 0.5d, 0.25d, 3d);
        double kills = (3600d - (deaths * profile.DeathDowntimeSeconds)) / seconds;
        return new HuntingHour(kills, kills * power, kills * gold);
    }

    private static double Loot(BalanceContent content, MonsterDefinition def, in ScaledMonsterStats monster, MonsterRank rank, int stage)
    {
        if (!content.Economy.Loot.TryGet(def.LootTableId, out LootTable? table))
        {
            return 0d;
        }

        LootContext context = new(monster.Level, stage, table.IsElite, table.IsBoss);
        DeterministicRandom random = new(((ulong)def.ArchetypeId << 16) | (uint)monster.Level);
        LootPityState pity = default;
        Span<LootDrop> drops = stackalloc LootDrop[32];
        double total = 0d;
        for (int i = 0; i < LootSamples; i++)
        {
            LootRollOutcome outcome = LootRoller.Roll(table, context, ref random, ref pity, drops);
            total += outcome.Gold;
            for (int d = 0; d < outcome.ItemCount; d++)
            {
                total += drops[d].Quantity * (double)content.Economy.Prices.GetMaxSellPrice(drops[d].ItemId);
            }
        }

        return total / LootSamples * (1 + MonsterRankPolicy.GetBonusLootRolls(content.Creatures.Spawning.Ranks, rank));
    }
}
