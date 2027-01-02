// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Creatures.Definitions;

/// <summary>
/// Judges what a monster is: its names, its stats, its ranges, and the traits it spawns with. Each method answers
/// with the sentence that refuses the monster, or <see langword="null"/>.
/// </summary>
internal static class MonsterBodyRules
{
    /// <summary>The names, the stats and the ranges; judged before the behaviour.</summary>
    public static string? FaultOfFrame(MonsterDefinition def)
    {
        string id = def.Id;
        if (string.IsNullOrWhiteSpace(id))
        {
            return "Monster id must be non-empty.";
        }

        if (def.ArchetypeId == 0)
        {
            return $"Monster '{id}' must declare a non-zero archetypeId.";
        }

        if (string.IsNullOrWhiteSpace(def.VisualArchetype))
        {
            return $"Monster '{id}' must declare a visualArchetype.";
        }

        if (string.IsNullOrWhiteSpace(def.LootTableId))
        {
            return $"Monster '{id}' must declare a lootTableId.";
        }

        MonsterBaseStats stats = def.Stats;
        if (stats.Hp <= 0f || stats.Damage < 0f || stats.Armor < 0f || stats.Speed <= 0f)
        {
            return $"Monster '{id}' has invalid base stats.";
        }

        if (def.Radius <= 0f || def.AggroRange <= 0f || def.LeashRange < def.AggroRange || def.PatrolRadius < 0f)
        {
            return $"Monster '{id}' has invalid radius / aggro / leash / patrol ranges.";
        }

        return def.EngageRange <= 0f || def.RetreatRange < 0f || def.RetreatRange >= def.EngageRange
            ? $"Monster '{id}' must satisfy 0 <= retreatRange < engageRange."
            : null;
    }

    /// <summary>The rare trait, the enrage, the habitat, the levels, the number of attacks and the biomes.</summary>
    public static string? FaultOfTraits(MonsterDefinition def)
    {
        string id = def.Id;
        if (def.RareProc is { } rareProc &&
            (float.IsNaN(rareProc.SpawnChance) || rareProc.SpawnChance <= 0f || rareProc.SpawnChance > 1f ||
             float.IsNaN(rareProc.HitChance) || rareProc.HitChance <= 0f || rareProc.HitChance > 1f ||
             string.IsNullOrWhiteSpace(rareProc.EffectKey) || rareProc.Level == 0))
        {
            return $"Monster '{id}' rareProc must have spawnChance/hitChance in (0, 1], a non-empty effectKey, and level >= 1.";
        }

        if (def.Enrage.SpeedMultiplier < 1f || def.Enrage.DamageMultiplier < 1f ||
            def.Enrage.SpeedMultiplier > 2f || def.Enrage.DamageMultiplier > 2f)
        {
            return $"Monster '{id}' enrage multipliers must lie in [1, 2].";
        }

        if (def.Habitat is { IsValid: false })
        {
            return $"Monster '{id}' habitat must run from a shallower to a deeper water tier (Shore..Abyss).";
        }

        if (def.WalksInLava && def.Habitat is not null)
        {
            return $"Monster '{id}' lives in water, so it cannot walk in lava.";
        }

        if (def.Behavior.LurksInLava && (!def.WalksInLava || def.Behavior.EmergeTicks == 0 || !string.IsNullOrEmpty(def.Behavior.Pack)))
        {
            return $"Monster '{id}' lurks in lava, so it walks in lava, takes time to emerge and has no pack.";
        }

        if (def.MinLevel < 1 || def.MaxLevel < def.MinLevel)
        {
            return $"Monster '{id}' must satisfy 1 <= minLevel <= maxLevel.";
        }

        if (def.Attacks.Count == 0 || def.Attacks.Count > byte.MaxValue)
        {
            return $"Monster '{id}' must declare between 1 and 255 attacks.";
        }

        if (def.PreferredBiomes.Count == 0)
        {
            return $"Monster '{id}' must declare at least one preferred biome.";
        }

        for (int i = 0; i < def.PreferredBiomes.Count; i++)
        {
            if (!Enum.IsDefined(def.PreferredBiomes[i]))
            {
                return $"Monster '{id}' references unknown biome '{def.PreferredBiomes[i]}'.";
            }
        }

        return null;
    }
}
