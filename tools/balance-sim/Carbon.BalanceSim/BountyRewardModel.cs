// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;
using Carbon.Progression.Characters;

namespace Carbon.BalanceSim;

/// <summary>
/// Daily bounties (ADR-077): the gold of the tier that pays most an hour, from the run's hero of the stage, under the
/// per-stage cap of <c>economy.json → bounty</c>. The kills
/// are hunted where the species is weakest; loot of those kills is hunting and not counted. A contract waits for its
/// hunter however long it takes, and a world day lasts ten minutes, so the daily turn limit never binds.
/// </summary>
internal static class BountyRewardModel
{
    public static IReadOnlyList<IncomeSourceRow> Measure(BalanceContent content, BalanceProfile profile, CombatModel combat, SimulationResult run, double ticketValue)
    {
        List<IncomeSourceRow> rows = [];
        foreach ((int min, int max, int level, double hunting) in IncomeSourceRow.Bands(run))
        {
            if (level >= run.Snapshots.Count || run.Snapshots[level] is not { } hero)
            {
                continue;
            }

            DerivedCharacterStats stats = combat.Stats(hero);
            double best = 0d;
            BountyTier bestTier = BountyTier.Wood;
            for (int slot = 0; slot < BountyTierCatalog.TierCount; slot++)
            {
                BountyTierSpec spec = BountyTierCatalog.ForSlot(slot);
                double count = (spec.MinCount + spec.MaxCount) * 0.5d;

                // The target is drawn from the pool, so the mean time over the species the hero can beat stands for it.
                double seconds = 0d;
                int beatable = 0;
                IReadOnlyList<MonsterDefinition> pool = Pool(content, spec.Tier);
                foreach (MonsterDefinition def in pool)
                {
                    bool boss = def.IsBoss;
                    int at = boss ? level : def.MinLevel;
                    MonsterRank rank = boss ? MonsterRank.Boss : def.IsElite ? MonsterRank.Elite : MonsterRank.Normal;
                    ScaledMonsterStats monster = combat.Monster(def, at, isNight: false, rank);
                    double fight = combat.TimeToKill(hero, in stats, def, in monster);
                    if (fight > combat.TimeToDie(def, in monster, rank, in stats))
                    {
                        continue;
                    }

                    seconds += boss || def.IsElite
                        ? fight + profile.BossSearchSeconds
                        : (fight + profile.SecondsBetweenKills) / profile.CombatShare;
                    beatable++;
                }

                if (beatable == 0)
                {
                    continue;
                }

                // Only the contracts the hero can finish pay; the others cost nothing but the turn.
                double perContract = (count * seconds / beatable) + profile.BountyTripSeconds;
                double cappedMeanGold = MeanCapped(spec.MinGold, spec.MaxGold, content.Economy.Config.Bounty.GetGoldCap(level));
                double goldChance = (100 - spec.TicketChancePercent - spec.DiamondChancePercent) / 100d;
                double ticketSlice = level < content.Economy.Config.Bounty.MinTicketStage
                    ? spec.TicketChancePercent / 100d * cappedMeanGold
                    : spec.TicketChancePercent / 100d * (spec.MinTickets + spec.MaxTickets) * 0.5d * ticketValue;
                double value = (goldChance * cappedMeanGold) + ticketSlice;
                double perHour = value * 3600d / perContract;
                if (perHour > best)
                {
                    (best, bestTier) = (perHour, spec.Tier);
                }
            }

            rows.Add(new IncomeSourceRow("bounties", min, max, best, hunting, Repeatable: true, $"best tier {bestTier}"));
        }

        return rows;
    }

    // The mean of a uniform roll in [min, max] paid at most cap.
    internal static double MeanCapped(int min, int max, long cap)
    {
        double total = 0d;
        for (int gold = min; gold <= max; gold++)
        {
            total += Math.Min(gold, cap);
        }

        return total / (max - min + 1);
    }

    /// <summary>The species a tier may name; mirrors <c>BountyBoardPolicy</c>, pinned by <c>IncomeSourceTests</c>.</summary>
    public static IReadOnlyList<MonsterDefinition> Pool(BalanceContent content, BountyTier tier)
    {
        MonsterDefinition[] all = content.Creatures.Catalog.Definitions.ToArray();
        SpawningConfig spawning = content.Creatures.Spawning;
        static bool Common(MonsterDefinition d) => d is { IsBoss: false, IsElite: false, ArchetypeId: not 0 };
        return tier == BountyTier.Mythril
            ? Mythril(all, spawning)
            : [.. all.Where(d => tier switch
            {
                BountyTier.Wood => Common(d) && d.MinLevel <= 6,
                BountyTier.Bronze => Common(d) && d.MinLevel <= 12,
                BountyTier.Iron => Common(d) && d.MinLevel is >= 6 and <= 20,
                BountyTier.Silver => Common(d) && d.MinLevel is >= 12 and <= 30,
                BountyTier.Gold => Common(d) && d.MinLevel >= 18,
                BountyTier.Platinum => Common(d) && d.MinLevel >= 24,
                BountyTier.Mythril or BountyTier.Mythic or _ => d.IsBoss,
            })];
    }

    private static MonsterDefinition[] Mythril(MonsterDefinition[] all, SpawningConfig spawning)
    {
        const int Level = 35;
        MonsterDefinition[] bosses = [.. all.Where(d => d.IsBoss && d.ReachesLevel(Level) && spawning.LandBossLairs.Any(l => l.Monster == d.Id && l.LairChance > 0f))];
        return bosses.Length > 0 ? bosses : [.. all.Where(d => d.IsElite && d.ReachesLevel(Level))];
    }
}
