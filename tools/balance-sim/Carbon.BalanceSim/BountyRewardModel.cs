// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Bounties;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Maps.Biomes;
using Carbon.Progression.Characters;

namespace Carbon.BalanceSim;

/// <summary>
/// Daily bounties (ADR-077, ADR-224): the income of the tier that pays most an hour, from the run's hero of the stage: its
/// gold under the stage's cap of the rank (<c>economy.json → bounty</c>) and the worth of its tickets. The kills are
/// hunted where the species is weakest; loot of those kills is hunting and not counted. A contract waits for its
/// hunter however long it takes, and a world day lasts ten minutes, so the daily turn limit never binds.
/// </summary>
internal static class BountyRewardModel
{
    public static IReadOnlyList<IncomeSourceRow> Measure(BalanceContent content, BalanceProfile profile, CombatModel combat, SimulationResult run, double ticketValue)
    {
        List<IncomeSourceRow> rows = [];
        HashSet<string> underworld =
        [
            .. content.Creatures.Spawning.SpawnTables.Where(t => BiomeLand.IsDeep(t.Biome)).SelectMany(t => t.Entries).Select(e => e.Monster),
        ];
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
                int below = 0;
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
                    below += underworld.Contains(def.Id) ? 1 : 0;
                }

                if (beatable == 0)
                {
                    continue;
                }

                // Only the contracts the hero can finish pay; the others cost nothing but the turn.
                double perContract = (count * seconds / beatable) + profile.BountyTripSeconds +
                    (profile.UnderworldTripSeconds * below / beatable);
                // ADR-224: the gold is sure, and a ticket comes on top of it. Minutes of training have no gold price.
                double gold = MeanCapped(spec.MinGold, spec.MaxGold, content.Economy.Config.Bounty.GetGoldCap(level, slot));
                double tickets = spec.TicketChancePercent / 100d * (spec.MinTickets + spec.MaxTickets) * 0.5d;
                double value = gold + (tickets * ticketValue);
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

    /// <summary>The species a tier may name (<see cref="BountyPools"/>), in the order of the catalog.</summary>
    public static IReadOnlyList<MonsterDefinition> Pool(BalanceContent content, BountyTier tier)
    {
        ImmutableArray<ushort> named = BountyPools.From(content.Creatures.Catalog, content.Creatures.Spawning).For(tier);
        return [.. content.Creatures.Catalog.Definitions.ToArray().Where(d => named.Contains(d.ArchetypeId))];
    }
}
