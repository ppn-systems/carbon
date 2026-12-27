// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Economy;
using Carbon.Economy.Rift;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Rift;
using Carbon.Progression.Characters;

namespace Carbon.BalanceSim;

/// <summary>
/// Rifts (ADR-106, ADR-189): the reward of a tier against 20 minutes of hunting at its level, and whether one member and
/// two clear it under the slowest pair of rules with time to spare. The clock with deaths is an upper bound: they are
/// estimated without potions, food or dodging, so only beginners are held to it.
/// </summary>
internal static class RiftRewardModel
{
    /// <summary>Hours of same-level hunting a reward should be worth.</summary>
    public const double HuntingHours = 1d / 3d;

    /// <summary>A reward may differ from the hunting value by this share either way, the clock bonus aside.</summary>
    public const double Tolerance = 0.15d;

    /// <summary>The most a paid run's shards may sell for, as a share of its gold (ADR-120 D6).</summary>
    public const double ShardShareLimit = 0.6d;

    /// <summary>The share of the clock the fighting of a tier must leave.</summary>
    public const double ClockMargin = 0.05d;

    /// <summary>Seconds lost walking from one monster to the next.</summary>
    private const double SecondsBetweenTargets = 3d;

    /// <summary>Share of a fight a player spends in a poison pool: they can see it and step out.</summary>
    private const double PoolShareOfTime = 0.15d;

    /// <summary>Share of a swift monster's extra speed that costs the party time, chasing and being chased.</summary>
    private const double SwiftCost = 0.1d;

    private const int Alone = 1;

    // Alone, and the smallest party that can go: the two sizes whose clock is tightest.
    private static readonly int[] s_sizes = [Alone, RiftRules.PartyAgreed];

    /// <summary>One row per tier and measured size.</summary>
    public static IReadOnlyList<RiftRow> Measure(BalanceContent content, CombatModel combat, BuildSearch search, GearLadder ladder, SimulationResult run)
    {
        if (content.Economy.Rift is not { } table)
        {
            return [];
        }

        double perShard = ShardSaleValue(content.Economy);
        List<RiftRow> rows = new(RiftRules.MaxTier * s_sizes.Length);
        for (int tier = 1; tier <= RiftRules.MaxTier; tier++)
        {
            int level = RiftRules.LevelOf(tier);
            CharacterLoadout hero = level < run.Snapshots.Count && run.Snapshots[level] is { } snapshot
                ? snapshot
                : search.Dress(ladder.TierAt(level), level, forge: 0, enchant: false);
            DerivedCharacterStats stats = combat.Stats(hero);

            double hunting = HuntingHours * content.Economy.HunterIncome.GoldPerHour(level, level);
            foreach (int members in s_sizes)
            {
                double worst = 0d;
                double slowestFight = 0d;
                (RiftModifier First, RiftModifier Second) pair = default;
                for (RiftModifier first = RiftModifier.Volatile; first <= RiftModifier.Swarming; first++)
                {
                    for (RiftModifier second = first + 1; second <= RiftModifier.Swarming; second++)
                    {
                        (double fought, double seconds) = Clock(content, combat, hero, in stats, table, tier, members, first, second);
                        slowestFight = Math.Max(slowestFight, fought);
                        if (seconds > worst)
                        {
                            worst = seconds;
                            pair = (first, second);
                        }
                    }
                }

                rows.Add(new RiftRow(tier, members, level, table.GetGold(tier, 0), hunting, pair.First, pair.Second, slowestFight, worst, table.RunSeconds)
                {
                    ShardValue = perShard * RiftRules.ShardsFor(tier),
                });
            }
        }

        return rows;
    }

    /// <summary>Flags a tier whose reward or clock is off target.</summary>
    public static void Check(IReadOnlyList<RiftRow> rows, List<Violation> violations)
    {
        foreach (RiftRow row in rows)
        {
            // Every size is paid the same, so the pay is judged once a tier.
            bool pays = row.Members == Alone;
            string subject = string.Create(CultureInfo.InvariantCulture, $"tier {row.Tier}");
            string who = string.Create(CultureInfo.InvariantCulture, $"{row.Members} member(s)");
            if (pays && (row.Share < 1d - Tolerance || row.Share > 1d + Tolerance))
            {
                violations.Add(new Violation(Severity.Critical, "rift-reward", subject, string.Create(CultureInfo.InvariantCulture, $"{row.Gold:N0} gold is {row.Share:P0} of 20 minutes of hunting at level {row.Level} ({row.HuntingValue:N0})")));
            }

            if (pays && row.ShardValue > row.Gold * ShardShareLimit)
            {
                violations.Add(new Violation(Severity.Critical, "rift-shards", subject, string.Create(CultureInfo.InvariantCulture, $"the shards of a paid run sell for {row.ShardValue:N0}, over {ShardShareLimit:P0} of its {row.Gold:N0} gold")));
            }

            double fightLimit = row.LimitSeconds * (1d - ClockMargin);
            if (row.FightSeconds > fightLimit)
            {
                violations.Add(new Violation(Severity.Critical, "rift-clock", subject, string.Create(CultureInfo.InvariantCulture, $"{who} fight for {row.FightSeconds:0} s under the slowest pair of rules, over {fightLimit:0} s of the {row.LimitSeconds} s clock")));
            }

            if (row.Tier == 1 && row.WorstSeconds > row.LimitSeconds)
            {
                violations.Add(new Violation(Severity.Critical, "rift-clock", subject, string.Create(CultureInfo.InvariantCulture, $"{who} under {row.First} and {row.Second} need {row.WorstSeconds:0} s with their deaths, over the {row.LimitSeconds} s clock")));
            }
        }
    }

    /// <summary>What one rift shard sells for through the recipe that pays most for it.</summary>
    public static double ShardSaleValue(GameEconomy economy)
    {
        if (!economy.Items.TryGetByCode(RiftRules.ShardItem, out ItemCatalogEntry? shard))
        {
            return 0d;
        }

        double best = 0d;
        foreach (CraftingRecipe recipe in economy.Recipes.All)
        {
            int shards = 0;
            foreach (RecipeIngredient ingredient in recipe.Ingredients)
            {
                shards += ingredient.ItemId == shard.Id ? ingredient.Quantity : 0;
            }

            if (shards == 0)
            {
                continue;
            }

            double value = 0d;
            for (int i = 0; i < recipe.OutputCount; i++)
            {
                ItemSlot output = recipe.GetOutput(i);
                value += (double)economy.Prices.GetSellPrice(output.ItemId) * output.Quantity;
            }

            best = Math.Max(best, value / shards);
        }

        return best;
    }

    // The fighting that many members need, and the clock they spend once each death is charged (penalty and wait to stand again).
    private static (double Fight, double Clock) Clock(
        BalanceContent content,
        CombatModel combat,
        CharacterLoadout hero,
        in DerivedCharacterStats stats,
        RiftTable table,
        int tier,
        int members,
        RiftModifier first,
        RiftModifier second)
    {
        DerivedCharacterStats sheet = stats;
        bool Has(RiftModifier rule) => first == rule || second == rule;

        RiftBandEntry band = table.GetBand(tier);
        int level = RiftRules.LevelOf(tier);
        MonsterCatalog catalog = content.Creatures.Catalog;
        double healthScale = RiftRules.HealthFor(members) * (Has(RiftModifier.Fortified) ? RiftRules.FortifiedHealth : 1f);
        double damageScale = RiftRules.DamageFor(members) * (Has(RiftModifier.Frenzied) ? RiftRules.FrenziedDamage : 1d);
        double swarm = Has(RiftModifier.Swarming) ? RiftRules.SwarmingCount : 1d;

        double fight = 0d;
        double taken = 0d;
        double kills = 0d;

        // A room of `count` monsters of one kind, killed one after another, every member on the same one.
        void Fight(MonsterDefinition def, MonsterRank rank, double count, double alive, float bandHealth = 1f)
        {
            ScaledMonsterStats monster = combat.Monster(def, level, isNight: false, rank);
            double solo = combat.TimeToKill(hero, in sheet, def, in monster);
            double dps = members * monster.MaxHealth / Math.Max(1e-3, solo);
            double health = monster.MaxHealth * healthScale * bandHealth;
            double incoming = combat.IncomingDamagePerSecond(def, in monster, rank, in sheet) * damageScale;
            if (Has(RiftModifier.Regenerating))
            {
                dps -= health * (rank == MonsterRank.Boss ? RiftRules.BossRegenShare : RiftRules.RegenShare);
            }

            if (Has(RiftModifier.Vampiric))
            {
                dps -= incoming * RiftRules.VampiricShare;
            }

            // A monster the party cannot wear down never dies: the clock runs out.
            double seconds = dps <= 0d ? table.RunSeconds : health / dps;
            fight += count * (seconds + SecondsBetweenTargets);
            taken += count * seconds * incoming * alive;
            kills += count;
        }

        // The mean of the band's monsters stands for each one the server draws.
        void Room(double count)
        {
            foreach (string id in band.Monsters)
            {
                // Half the room is still standing on average while it is cleared.
                Fight(catalog.GetDefinition(catalog.GetIndex(id)), MonsterRank.Normal, count / band.Monsters.Count, (count + 1d) / 2d);
            }
        }

        for (int room = 0; room < RiftRules.MonsterRooms; room++)
        {
            Room(Math.Ceiling(band.Count * swarm));
        }

        double escort = Math.Ceiling(band.BossEscort * swarm);
        Room(escort);
        if (Has(RiftModifier.Bodyguards))
        {
            foreach (string id in band.Monsters)
            {
                Fight(catalog.GetDefinition(catalog.GetIndex(id)), MonsterRank.Elite, (double)RiftRules.Bodyguards / band.Monsters.Count, 1d);
            }
        }

        MonsterDefinition boss = catalog.GetDefinition(catalog.GetIndex(band.Boss));
        double beforeBoss = fight;
        Fight(boss, MonsterRank.Boss, 1d, 1d, band.HealthScale);
        foreach ((string id, int count) in BossSummons.Called(boss, fight - beforeBoss))
        {
            Fight(catalog.GetDefinition(catalog.GetIndex(id)), MonsterRank.Normal, count, 1d);
        }

        if (Has(RiftModifier.Swift))
        {
            fight *= 1d + SwiftCost;
        }

        if (Has(RiftModifier.ToxicFloor))
        {
            taken += members * fight * PoolShareOfTime * RiftRules.PoolShare * stats.MaxHealth;
        }

        if (Has(RiftModifier.Volatile))
        {
            // The member who struck the last blow stands beside it.
            taken += kills * RiftRules.ExplosionShare * stats.MaxHealth;
        }

        // Without potions or food: a full health bar is one death. Withering halves what would have been healed back.
        double healed = stats.HealthRegenPerSecond * members * fight * 0.25d * (Has(RiftModifier.Withering) ? RiftRules.WitheredHealing : 1d);
        double deaths = Math.Max(0d, taken - healed) / Math.Max(1d, stats.MaxHealth);
        double lost = deaths * (table.DeathPenaltySeconds + (table.RespawnSeconds / (double)members));
        return (fight, fight + lost);
    }
}
