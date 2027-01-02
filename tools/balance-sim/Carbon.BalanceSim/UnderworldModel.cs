// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Maps.Topography;
using Carbon.Maps.Settlements;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Generators;
using Carbon.Economy.Chests;
using Carbon.Contracts.Maps.Building;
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
/// underworld's habitats, and a kill pays what the block <c>underworld</c> of <c>spawning.json</c> says. The hour below also
/// holds the chests of the ruins round the hunting ground, as the generator lays them.
/// </summary>
internal static class UnderworldModel
{
    /// <summary>The least an hour below may be worth, in hours above.</summary>
    public const double Least = 1.2d;

    /// <summary>The most an hour below may be worth, in hours above.</summary>
    public const double Most = 1.4d;

    // Kills rolled for the mean loot of one species at one rank and level.
    private const int LootSamples = 4000;

    // Where ruins are counted: squares of this side, spread round the ring of the level.
    private const int SurveyTiles = 640;
    private const int SurveyPoints = 6;
    private const ulong SurveySeed = 1337UL;

    // A miner's cache holds one to three stacks (MinerCacheFill), so two in the mean.
    private const double StacksPerChest = 2d;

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
        UnderworldWorldGenerator ground = new(new ProceduralWorldGenerator(SurveySeed));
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
            (double chests, double chestGold) = Chests(content, profile, ground, level - below.LevelOffset);
            rows.Add(new UnderworldRow(level, above, deeper with { Gold = deeper.Gold + chestGold }, chests, chestGold));
        }

        return rows;
    }

    /// <summary>
    /// Gets the ruin chests a hero opens in an hour where the surface overhead is of <paramref name="surfaceLevel"/>, and
    /// what they hold: every chest within the reach of the hunting ground, once each time it fills.
    /// </summary>
    public static (double Chests, double Gold) Chests(
        BalanceContent content, BalanceProfile profile, UnderworldWorldGenerator generator, int surfaceLevel)
    {
        if (content.Economy.Treasure is not { } treasure)
        {
            return (0d, 0d);
        }

        float tileSize = generator.Settings.TileSize;
        float distance = 0f;
        while (content.Scaling.LevelAt(distance, out _) < surfaceLevel)
        {
            distance += 16f * tileSize;
        }

        double radius = distance / tileSize;
        int found = 0;
        double worth = 0d;
        List<VillagePlacement> pieces = [];
        for (int point = 0; point < SurveyPoints; point++)
        {
            double angle = Math.Tau * point / SurveyPoints;
            int left = (int)(radius * Math.Cos(angle)) - (SurveyTiles / 2);
            int top = (int)(radius * Math.Sin(angle)) - (SurveyTiles / 2);
            foreach (PlaceSites sites in generator.Places)
            {
                int cell = sites.Grid.CellTiles;
                for (int cy = Floor(top, cell); cy <= Floor(top + SurveyTiles - 1, cell); cy++)
                {
                    for (int cx = Floor(left, cell); cx <= Floor(left + SurveyTiles - 1, cell); cx++)
                    {
                        PlaceSite site = sites.GetCell(cx, cy);
                        if (!site.Exists || site.TileX < left || site.TileX >= left + SurveyTiles || site.TileY < top || site.TileY >= top + SurveyTiles)
                        {
                            continue;
                        }

                        pieces.Clear();
                        sites.Expand(in site, pieces);
                        foreach (VillagePlacement piece in pieces.Where(static p => p.Type is StructureKind.OldChest or StructureKind.MinerCache))
                        {
                            found++;
                            double tiles = Math.Sqrt(((double)piece.X * piece.X) + ((double)piece.Y * piece.Y));
                            ChestLootPool cache = treasure.MineLoot.For(ZoneProgression.GetZoneTier(generator.Seed, piece.X, piece.Y), tiles).Cache;
                            worth += StacksPerChest * StackWorth(content, cache);
                        }
                    }
                }
            }
        }

        if (found == 0)
        {
            return (0d, 0d);
        }

        double area = (double)SurveyPoints * SurveyTiles * SurveyTiles;
        double chests = found / area * Math.PI * profile.RuinReachTiles * profile.RuinReachTiles / treasure.Settings.CryptRefillHours;
        return (chests, chests * (worth / found));
    }

    private static int Floor(int tile, int cell) => (int)Math.Floor((double)tile / cell);

    private static double StackWorth(BalanceContent content, ChestLootPool pool)
    {
        double weights = 0d;
        double total = 0d;
        foreach (ChestLootEntry entry in pool.Entries)
        {
            weights += entry.Weight;
            total += entry.Weight * (entry.Min + entry.Max) * 0.5d * content.Economy.Prices.GetMaxSellPrice(entry.Item.Id);
        }

        return weights <= 0d ? 0d : total / weights;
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
