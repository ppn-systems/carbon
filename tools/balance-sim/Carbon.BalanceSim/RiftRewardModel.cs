// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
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
/// Party rifts (ADR-106): the reward of a tier against 20 minutes of hunting at its level, and whether two members, the
/// smallest party, clear it under the slowest pair of rules with time to spare. The clock with deaths is an upper bound:
/// they are estimated without potions, food or dodging, so only beginners are held to it.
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

    /// <summary>One row per tier.</summary>
    public static IReadOnlyList<RiftRow> Measure(BalanceContent content, CombatModel combat, BuildSearch search, GearLadder ladder, SimulationResult run)
    {
        if (content.Economy.Rift is not { } table)
        {
            return [];
        }

        double perShard = ShardSaleValue(content.Economy);
        List<RiftRow> rows = new(RiftRules.MaxTier);
        for (int tier = 1; tier <= RiftRules.MaxTier; tier++)
        {
            int level = RiftRules.LevelOf(tier);
            CharacterLoadout hero = level < run.Snapshots.Count && run.Snapshots[level] is { } snapshot
                ? snapshot
                : search.Dress(ladder.TierAt(level), level, forge: 0, enchant: false);
            DerivedCharacterStats stats = combat.Stats(hero);

            double worst = 0d;
            double slowestFight = 0d;
            (RiftModifier First, RiftModifier Second) pair = default;
            for (RiftModifier first = RiftModifier.Volatile; first <= RiftModifier.Swarming; first++)
            {
                for (RiftModifier second = first + 1; second <= RiftModifier.Swarming; second++)
                {
                    (double fought, double seconds) = Clock(content, combat, hero, in stats, table, tier, first, second);
                    slowestFight = Math.Max(slowestFight, fought);
                    if (seconds > worst)
                    {
                        worst = seconds;
                        pair = (first, second);
                    }
                }
            }

            double hunting = HuntingHours * content.Economy.EstimateBandKillGoldPerHour(level, level);
            rows.Add(new RiftRow(tier, level, table.GetGold(tier, 0), hunting, pair.First, pair.Second, slowestFight, worst, table.RunSeconds)
            {
                ShardValue = perShard * RiftRules.ShardsFor(tier),
            });
        }

        return rows;
    }

    /// <summary>Flags a tier whose reward or clock is off target.</summary>
    public static void Check(IReadOnlyList<RiftRow> rows, List<Violation> violations)
    {
        foreach (RiftRow row in rows)
        {
            string subject = string.Create(CultureInfo.InvariantCulture, $"tier {row.Tier}");
            if (row.Share < 1d - Tolerance || row.Share > 1d + Tolerance)
            {
                violations.Add(new Violation(Severity.Critical, "rift-reward", subject, string.Create(CultureInfo.InvariantCulture, $"{row.Gold:N0} gold is {row.Share:P0} of 20 minutes of hunting at level {row.Level} ({row.HuntingValue:N0})")));
            }

            if (row.ShardValue > row.Gold * ShardShareLimit)
            {
                violations.Add(new Violation(Severity.Critical, "rift-shards", subject, string.Create(CultureInfo.InvariantCulture, $"the shards of a paid run sell for {row.ShardValue:N0}, over {ShardShareLimit:P0} of its {row.Gold:N0} gold")));
            }

            double fightLimit = row.LimitSeconds * (1d - ClockMargin);
            if (row.FightSeconds > fightLimit)
            {
                violations.Add(new Violation(Severity.Critical, "rift-clock", subject, string.Create(CultureInfo.InvariantCulture, $"two members fight for {row.FightSeconds:0} s under the slowest pair of rules, over {fightLimit:0} s of the {row.LimitSeconds} s clock")));
            }

            if (row.Tier == 1 && row.WorstSeconds > row.LimitSeconds)
            {
                violations.Add(new Violation(Severity.Critical, "rift-clock", subject, string.Create(CultureInfo.InvariantCulture, $"two members under {row.First} and {row.Second} need {row.WorstSeconds:0} s with their deaths, over the {row.LimitSeconds} s clock")));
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

    // The fighting two members need, and the clock they spend once each death is charged (penalty and wait to stand again).
    private static (double Fight, double Clock) Clock(
        BalanceContent content,
        CombatModel combat,
        CharacterLoadout hero,
        in DerivedCharacterStats stats,
        RiftTable table,
        int tier,
        RiftModifier first,
        RiftModifier second)
    {
        const int Members = RiftRules.MinMembers;
        DerivedCharacterStats sheet = stats;
        bool Has(RiftModifier rule) => first == rule || second == rule;

        RiftBandEntry band = table.GetBand(tier);
        int level = RiftRules.LevelOf(tier);
        MonsterCatalog catalog = content.Creatures.Catalog;
        double healthScale = RiftRules.HealthFor(Members) * (Has(RiftModifier.Fortified) ? RiftRules.FortifiedHealth : 1f);
        double damageScale = Has(RiftModifier.Frenzied) ? RiftRules.FrenziedDamage : 1d;
        double swarm = Has(RiftModifier.Swarming) ? RiftRules.SwarmingCount : 1d;

        double fight = 0d;
        double taken = 0d;
        double kills = 0d;

        // A room of `count` monsters of one kind, killed one after another, both members on the same one.
        void Fight(MonsterDefinition def, MonsterRank rank, double count, double alive, float bandHealth = 1f)
        {
            ScaledMonsterStats monster = combat.Monster(def, level, isNight: false, rank);
            double solo = combat.TimeToKill(hero, in sheet, def, in monster);
            double dps = Members * monster.MaxHealth / Math.Max(1e-3, solo);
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
            taken += Members * fight * PoolShareOfTime * RiftRules.PoolShare * stats.MaxHealth;
        }

        if (Has(RiftModifier.Volatile))
        {
            // The member who struck the last blow stands beside it.
            taken += kills * RiftRules.ExplosionShare * stats.MaxHealth;
        }

        // Without potions or food: a full health bar is one death. Withering halves what would have been healed back.
        double healed = stats.HealthRegenPerSecond * Members * fight * 0.25d * (Has(RiftModifier.Withering) ? RiftRules.WitheredHealing : 1d);
        double deaths = Math.Max(0d, taken - healed) / Math.Max(1d, stats.MaxHealth);
        double lost = deaths * (table.DeathPenaltySeconds + (table.RespawnSeconds / (double)Members));
        return (fight, fight + lost);
    }
}

/// <summary>One rift tier.</summary>
/// <param name="Tier">Tier.</param>
/// <param name="Level">Monster level.</param>
/// <param name="Gold">Reward without the clock bonus.</param>
/// <param name="HuntingValue">Kill gold of 20 minutes of hunting at the level.</param>
/// <param name="First">First rule of the slowest pair.</param>
/// <param name="Second">Second rule of the slowest pair.</param>
/// <param name="FightSeconds">Longest fighting time of any pair.</param>
/// <param name="WorstSeconds">Clock under that pair with the estimated deaths charged.</param>
/// <param name="LimitSeconds">The run's clock.</param>
internal sealed record RiftRow(int Tier, int Level, long Gold, double HuntingValue, RiftModifier First, RiftModifier Second, double FightSeconds, double WorstSeconds, int LimitSeconds)
{
    /// <summary>Gets what the shards of one paid run sell for.</summary>
    public double ShardValue { get; init; }

    /// <summary>Gets the reward as a share of the hunting value.</summary>
    public double Share => this.HuntingValue <= 0d ? 0d : this.Gold / this.HuntingValue;
}
