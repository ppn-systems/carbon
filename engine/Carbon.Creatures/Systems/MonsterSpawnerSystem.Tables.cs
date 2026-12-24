// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Hydrology;

namespace Carbon.Creatures.Systems;

public sealed partial class MonsterSpawnerSystem
{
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

    private sealed class SpawnTableData
    {
        private readonly ushort[] _monsters;
        private readonly float[] _dayWeights;
        private readonly float[] _nightWeights;
        private readonly float[] _bloodMoonWeights;
        private readonly int[] _minLevels;
        private readonly int[] _maxLevels;

        private SpawnTableData(ushort[] monsters, float[] dayWeights, float[] nightWeights, float[] bloodMoonWeights, int[] minLevels, int[] maxLevels)
        {
            _monsters = monsters;
            _dayWeights = dayWeights;
            _nightWeights = nightWeights;
            _bloodMoonWeights = bloodMoonWeights;
            _minLevels = minLevels;
            _maxLevels = maxLevels;
        }

        public static SpawnTableData Create(MonsterCatalog catalog, IReadOnlyList<SpawnTableEntry> entries, string name)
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

            return new SpawnTableData(monsters, day, night, bloodMoon, minLevels, maxLevels);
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
