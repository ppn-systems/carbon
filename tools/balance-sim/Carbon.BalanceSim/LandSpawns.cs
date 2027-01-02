// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;
using Carbon.Primitives.Random;

namespace Carbon.BalanceSim;

/// <summary>
/// The land monsters a hero meets at a level, as the spawner picks them: a table that holds one of them, a species by its
/// weight, the elite-variant swap and the rank roll. One rule for the kill-by-kill run, which rolls it, and for the hours
/// above the run, which count its chances. The underworld gives its own tables, and how far above its tile its level is.
/// </summary>
internal sealed class LandSpawns(BalanceContent content, CombatModel combat, IEnumerable<SpawnTable>? tables = null, int levelsAboveTile = 0)
{
    // Enough rank rolls to stand for the chance of each rank.
    private const int RankSamples = 1000;

    private readonly List<SpawnTable> _tables = [.. tables ?? content.SurfaceTables];

    /// <summary>Picks the next monster.</summary>
    /// <param name="level">Level hunted.</param>
    /// <param name="isNight">Whether it is night.</param>
    /// <param name="random">The hunter's rolls.</param>
    /// <returns>The monster and its rank.</returns>
    public (MonsterDefinition Def, MonsterRank Rank) Pick(int level, bool isNight, ref DeterministicRandom random)
    {
        MonsterCatalog catalog = content.Creatures.Catalog;
        for (int attempt = 0; attempt < 64; attempt++)
        {
            SpawnTable table = _tables[random.NextInt(0, _tables.Count)];
            float total = this.TotalWeight(table, level, isNight);
            if (total <= 0f)
            {
                continue;
            }

            float roll = random.NextFloat() * total;
            ushort index = 0;
            foreach (SpawnTableEntry entry in table.Entries)
            {
                if (!Eligible(catalog, entry, level))
                {
                    continue;
                }

                index = catalog.GetIndex(entry.Monster);
                roll -= Weight(entry, isNight);
                if (roll < 0f)
                {
                    break;
                }
            }

            return this.Ranked(index, level, isNight, ref random);
        }

        throw new InvalidOperationException($"No land monster spawns at level {level}.");
    }

    /// <summary>Gives a picked species the elite-variant swap and the rank roll.</summary>
    /// <param name="index">Species index.</param>
    /// <param name="level">Level hunted.</param>
    /// <param name="isNight">Whether it is night.</param>
    /// <param name="random">The hunter's rolls.</param>
    /// <returns>The monster and its rank.</returns>
    public (MonsterDefinition Def, MonsterRank Rank) Ranked(ushort index, int level, bool isNight, ref DeterministicRandom random)
    {
        MonsterCatalog catalog = content.Creatures.Catalog;
        if (random.NextFloat() < this.EliteChance(isNight) && this.EliteVariant(index, level) is { } elite)
        {
            index = elite;
        }

        MonsterDefinition def = catalog.GetDefinition(index);
        return (def, this.Rank(def, level, isNight, random.NextFloat()));
    }

    /// <summary>Gets the chance of every monster and rank at a level; the chances add up to one.</summary>
    /// <param name="level">Level hunted.</param>
    /// <param name="isNight">Whether it is night.</param>
    /// <returns>The chances, in the order of the species.</returns>
    public IReadOnlyList<(MonsterDefinition Def, MonsterRank Rank, double Chance)> Odds(int level, bool isNight)
    {
        MonsterCatalog catalog = content.Creatures.Catalog;
        SortedDictionary<ushort, double> species = [];
        int tables = 0;
        foreach (SpawnTable table in _tables)
        {
            float total = this.TotalWeight(table, level, isNight);
            if (total <= 0f)
            {
                continue;
            }

            tables++;
            foreach (SpawnTableEntry entry in table.Entries)
            {
                if (!Eligible(catalog, entry, level))
                {
                    continue;
                }

                ushort index = catalog.GetIndex(entry.Monster);
                double chance = Weight(entry, isNight) / total;
                ushort? elite = this.EliteVariant(index, level);
                double swapped = elite is null ? 0d : chance * this.EliteChance(isNight);
                species[index] = species.GetValueOrDefault(index) + chance - swapped;
                if (elite is { } variant)
                {
                    species[variant] = species.GetValueOrDefault(variant) + swapped;
                }
            }
        }

        if (tables == 0)
        {
            throw new InvalidOperationException($"No land monster spawns at level {level}.");
        }

        List<(MonsterDefinition, MonsterRank, double)> odds = [];
        foreach ((ushort index, double chance) in species)
        {
            MonsterDefinition def = catalog.GetDefinition(index);
            SortedDictionary<MonsterRank, int> ranks = [];
            for (int i = 0; i < RankSamples; i++)
            {
                MonsterRank rank = this.Rank(def, level, isNight, (i + 0.5f) / RankSamples);
                ranks[rank] = ranks.GetValueOrDefault(rank) + 1;
            }

            foreach ((MonsterRank rank, int count) in ranks)
            {
                odds.Add((def, rank, chance / tables * count / RankSamples));
            }
        }

        return odds;
    }

    private static bool Eligible(MonsterCatalog catalog, SpawnTableEntry entry, int level) =>
        catalog.TryGetIndex(entry.Monster, out ushort index) && catalog.GetDefinition(index).IsSpawnableAt(level);

    private static float Weight(SpawnTableEntry entry, bool isNight) => isNight ? entry.NightWeight ?? entry.Weight : entry.Weight;

    private float TotalWeight(SpawnTable table, int level, bool isNight)
    {
        float total = 0f;
        foreach (SpawnTableEntry entry in table.Entries)
        {
            total += Eligible(content.Creatures.Catalog, entry, level) ? Weight(entry, isNight) : 0f;
        }

        return total;
    }

    private float EliteChance(bool isNight) =>
        isNight ? content.Creatures.Spawning.Night.EliteChance : content.Creatures.Spawning.DayEliteChance;

    private ushort? EliteVariant(ushort index, int level) =>
        content.Creatures.Catalog.TryGetEliteVariant(index, out ushort elite) && content.Creatures.Catalog.GetDefinition(elite).IsSpawnableAt(level)
            ? elite
            : null;

    private MonsterRank Rank(MonsterDefinition def, int level, bool isNight, float roll) =>
        MonsterRankPolicy.RollRank(content.Creatures.Spawning.Ranks, def.IsBoss, def.IsElite, combat.DistanceFor(level - levelsAboveTile), isNight, roll);
}
