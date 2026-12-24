// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// Which species live in which biome and water depth, and the pick among those of an area level. Read only once built.
/// </summary>
internal sealed class SpeciesSpawnTables
{
    private readonly MonsterScaling _scaling;
    private readonly Table?[] _land = new Table?[byte.MaxValue + 1];
    private readonly Table?[] _water = new Table?[(int)WaterDepthTier.Abyss + 1];

    /// <summary>Initializes a new instance of the <see cref="SpeciesSpawnTables"/> class from the configured tables.</summary>
    /// <exception cref="ArgumentException">
    /// Thrown for two tables of one place, an unknown monster, a boss, or a species listed where it does not live.
    /// </exception>
    public SpeciesSpawnTables(MonsterCatalog catalog, SpawningConfig config, MonsterScaling scaling)
    {
        _scaling = scaling;
        for (int t = 0; t < config.SpawnTables.Count; t++)
        {
            SpawnTable table = config.SpawnTables[t];
            if (_land[(byte)table.Biome] is not null)
            {
                throw new ArgumentException($"Duplicate spawn table for biome '{table.Biome}'.", nameof(config));
            }

            _land[(byte)table.Biome] = Table.Create(catalog, table.Entries, table.Biome.ToString());
            RequireHabitat(catalog, table.Entries, table.Biome.ToString(), tier: null);
        }

        for (int t = 0; t < config.WaterSpawnTables.Count; t++)
        {
            WaterSpawnTable table = config.WaterSpawnTables[t];
            if (_water[(int)table.Tier] is not null)
            {
                throw new ArgumentException($"Duplicate water spawn table for tier '{table.Tier}'.", nameof(config));
            }

            _water[(int)table.Tier] = Table.Create(catalog, table.Entries, table.Tier.ToString());
            RequireHabitat(catalog, table.Entries, table.Tier.ToString(), table.Tier);
        }
    }

    /// <summary>Gets the area level <paramref name="originDistance"/> from the world origin, which species must hold.</summary>
    public int LevelAt(float originDistance) => (int)MathF.Floor(_scaling.EvaluateLevel(originDistance, out _));

    /// <summary>Gets the table of a land biome, or <see langword="null"/> where nothing lives.</summary>
    public Table? Land(BiomeKind biome) => _land[(byte)biome];

    /// <summary>Gets the table of a water depth (ADR-032 D14), or <see langword="null"/> where nothing lives.</summary>
    public Table? Water(WaterDepthTier tier) => _water[(int)tier];

    /// <summary>Picks from the first land table, in biome order, that has a species of the level.</summary>
    public bool TryPickAnyLand(float roll, bool isNight, bool isBloodMoon, int level, out ushort monsterIndex)
    {
        for (int i = 0; i < _land.Length; i++)
        {
            if (_land[i] is { } table && table.TryPick(roll, isNight, isBloodMoon, level, out monsterIndex, out _))
            {
                return true;
            }
        }

        monsterIndex = 0;
        return false;
    }

    // A land table (no tier) may hold only land monsters, and a water table only creatures living in its tier.
    private static void RequireHabitat(MonsterCatalog catalog, IReadOnlyList<SpawnTableEntry> entries, string table, WaterDepthTier? tier)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            _ = catalog.TryGetIndex(entries[i].Monster, out ushort index);
            if (catalog.GetDefinition(index).IsBoss)
            {
                throw new ArgumentException($"Spawn table '{table}' lists the boss '{entries[i].Monster}', which rises only at its lair.");
            }

            WaterHabitat? habitat = catalog.GetDefinition(index).Habitat;
            bool fits = tier is { } waterTier ? habitat is { } h && h.Contains(waterTier) : habitat is null;
            if (!fits)
            {
                throw new ArgumentException($"Spawn table '{table}' lists '{entries[i].Monster}', which does not live there.");
            }
        }
    }

    /// <summary>The weighted species of one place.</summary>
    public sealed class Table
    {
        private readonly ushort[] _monsters;
        private readonly float[] _dayWeights;
        private readonly float[] _nightWeights;
        private readonly float[] _bloodMoonWeights;
        private readonly int[] _minLevels;
        private readonly int[] _maxLevels;

        private Table(ushort[] monsters, float[] dayWeights, float[] nightWeights, float[] bloodMoonWeights, int[] minLevels, int[] maxLevels)
        {
            _monsters = monsters;
            _dayWeights = dayWeights;
            _nightWeights = nightWeights;
            _bloodMoonWeights = bloodMoonWeights;
            _minLevels = minLevels;
            _maxLevels = maxLevels;
        }

        /// <summary>Reads the entries of one table.</summary>
        /// <exception cref="ArgumentException">Thrown for an unknown monster.</exception>
        public static Table Create(MonsterCatalog catalog, IReadOnlyList<SpawnTableEntry> entries, string name)
        {
            int count = entries.Count;
            ushort[] monsters = new ushort[count];
            float[] day = new float[count];
            float[] night = new float[count];
            float[] bloodMoon = new float[count];
            int[] minLevels = new int[count];
            int[] maxLevels = new int[count];
            for (int i = 0; i < count; i++)
            {
                SpawnTableEntry entry = entries[i];
                if (!catalog.TryGetIndex(entry.Monster, out monsters[i]))
                {
                    throw new ArgumentException($"Spawn table '{name}' references unknown monster '{entry.Monster}'.", nameof(entries));
                }

                MonsterDefinition def = catalog.GetDefinition(monsters[i]);
                day[i] = entry.Weight;
                night[i] = entry.NightWeight ?? entry.Weight;
                bloodMoon[i] = night[i] > day[i] ? night[i] * 1.5f : night[i];
                minLevels[i] = def.MinLevel;
                maxLevels[i] = def.MaxLevel;
            }

            return new Table(monsters, day, night, bloodMoon, minLevels, maxLevels);
        }

        /// <summary>Weighted pick among entries whose monster level range contains <paramref name="level"/>.</summary>
        public bool TryPick(float roll, bool isNight, bool isBloodMoon, int level, out ushort monsterIndex, out bool nightOnly)
        {
            float[] weights = !isNight ? _dayWeights : isBloodMoon ? _bloodMoonWeights : _nightWeights;
            monsterIndex = 0;
            nightOnly = false;
            float total = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                if (this.IsEligible(i, level))
                {
                    total += weights[i];
                }
            }

            if (total <= 0f)
            {
                return false;
            }

            float threshold = roll * total;
            int last = -1;
            for (int i = 0; i < weights.Length; i++)
            {
                if (!this.IsEligible(i, level) || weights[i] <= 0f)
                {
                    continue;
                }

                last = i;
                threshold -= weights[i];
                if (threshold < 0f)
                {
                    monsterIndex = _monsters[i];
                    nightOnly = _dayWeights[i] <= 0f;
                    return true;
                }
            }

            monsterIndex = _monsters[last];
            nightOnly = _dayWeights[last] <= 0f;
            return true;
        }

        private bool IsEligible(int i, int level) => level >= _minLevels[i] && level <= _maxLevels[i];
    }
}
