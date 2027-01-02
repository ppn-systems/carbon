// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Hydrology;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// Which species live in which biome and water depth, and the pick among those of an area level. Read only once built.
/// </summary>
internal sealed class SpeciesSpawnTables
{
    private readonly Table?[] _land = new Table?[byte.MaxValue + 1];
    private readonly Table?[] _water = new Table?[(int)WaterDepthTier.Abyss + 1];
    private readonly Table?[] _mines = new Table?[MineCatalog.Shipped.Rows.Length];

    /// <summary>Initializes a new instance of the <see cref="SpeciesSpawnTables"/> class from the configured tables.</summary>
    /// <exception cref="ArgumentException">
    /// Thrown for two tables of one place, an unknown monster, a boss, or a species listed where it does not live.
    /// </exception>
    public SpeciesSpawnTables(MonsterCatalog catalog, SpawningConfig config)
    {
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

        if (config.LavaLake is { Entries.Count: > 0 } lake)
        {
            this.Lake = Table.Create(catalog, lake.Entries, "lava lake");
            foreach (SpawnTableEntry entry in lake.Entries)
            {
                _ = catalog.TryGetIndex(entry.Monster, out ushort index);
                if (!catalog.GetDefinition(index).Behavior.LurksInLava)
                {
                    throw new ArgumentException($"Spawn table 'lava lake' lists '{entry.Monster}', which does not live there.", nameof(config));
                }
            }
        }

        this.BuildMines(catalog, config);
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

    /// <summary>Gets the table of the lakes of lava, or <see langword="null"/> where nothing lies in them.</summary>
    public Table? Lake { get; }

    /// <summary>Gets the table of a land biome, or <see langword="null"/> where nothing lives.</summary>
    public Table? Land(BiomeKind biome) => _land[(byte)biome];

    /// <summary>Gets the table of a kind of mine: what every cavern holds, with its own species weighed up (ADR-194 D3).</summary>
    public Table? Mine(MineKind kind) => _mines[(int)kind] ?? _land[(byte)BiomeKind.Cavern];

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

    private void BuildMines(MonsterCatalog catalog, SpawningConfig config)
    {
        SpawnTable? caverns = null;
        foreach (SpawnTable table in config.SpawnTables)
        {
            caverns = table.Biome == BiomeKind.Cavern ? table : caverns;
        }

        if (caverns is null)
        {
            return;
        }

        foreach (MineRow row in MineCatalog.Shipped.Rows)
        {
            List<SpawnTableEntry> entries = [.. caverns.Entries];
            foreach ((string monster, float weight) in row.Monsters)
            {
                // A mod or a test may ship without a species a mine favours; it then has nothing to weigh up.
                if (!catalog.TryGetIndex(monster, out _))
                {
                    continue;
                }

                int at = entries.FindIndex(e => string.Equals(e.Monster, monster, StringComparison.Ordinal));
                if (at < 0)
                {
                    entries.Add(new SpawnTableEntry { Monster = monster, Weight = weight });
                }
                else
                {
                    entries[at] = entries[at] with
                    {
                        Weight = entries[at].Weight + weight,
                        NightWeight = entries[at].NightWeight is { } night ? night + weight : null,
                    };
                }
            }

            string name = $"{row.Kind} mine";
            _mines[(int)row.Kind] = Table.Create(catalog, entries, name);
            RequireHabitat(catalog, entries, name, tier: null);
        }
    }

    // A land table (no tier) may hold only land monsters, and a water table only creatures living in its tier. None of
    // them holds one that lies under the lava.
    private static void RequireHabitat(MonsterCatalog catalog, IReadOnlyList<SpawnTableEntry> entries, string table, WaterDepthTier? tier)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            _ = catalog.TryGetIndex(entries[i].Monster, out ushort index);
            if (catalog.GetDefinition(index).IsBoss)
            {
                throw new ArgumentException($"Spawn table '{table}' lists the boss '{entries[i].Monster}', which rises only at its lair.");
            }

            if (catalog.GetDefinition(index).Behavior.LurksInLava)
            {
                throw new ArgumentException($"Spawn table '{table}' lists '{entries[i].Monster}', which lies only under the lava.");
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
        private readonly MonsterDefinition[] _definitions;

        private Table(ushort[] monsters, float[] dayWeights, float[] nightWeights, float[] bloodMoonWeights, MonsterDefinition[] definitions)
        {
            _monsters = monsters;
            _dayWeights = dayWeights;
            _nightWeights = nightWeights;
            _bloodMoonWeights = bloodMoonWeights;
            _definitions = definitions;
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
            MonsterDefinition[] definitions = new MonsterDefinition[count];
            for (int i = 0; i < count; i++)
            {
                SpawnTableEntry entry = entries[i];
                if (!catalog.TryGetIndex(entry.Monster, out monsters[i]))
                {
                    throw new ArgumentException($"Spawn table '{name}' references unknown monster '{entry.Monster}'.", nameof(entries));
                }

                definitions[i] = catalog.GetDefinition(monsters[i]);
                day[i] = entry.Weight;
                night[i] = entry.NightWeight ?? entry.Weight;
                bloodMoon[i] = night[i] > day[i] ? night[i] * 1.5f : night[i];
            }

            return new Table(monsters, day, night, bloodMoon, definitions);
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

        private bool IsEligible(int i, int level) => _definitions[i].IsSpawnableAt(level);
    }
}
