// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Hydrology;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>Judges what spawns where: the land and water tables, the boss lairs and the dungeon's numbers.</summary>
internal static class SpawnTableRules
{
    public static void Require(SpawningConfig config)
    {
        for (int t = 0; t < config.SpawnTables.Count; t++)
        {
            SpawnTable table = config.SpawnTables[t] ?? throw SpawningCompiler.RefuseNull($"spawnTables[{t}]");
            if (!Enum.IsDefined(table.Biome))
            {
                throw SpawningCompiler.Refuse($"Spawn table #{t} references unknown biome '{table.Biome}'.");
            }

            for (int e = 0; e < table.Entries.Count; e++)
            {
                SpawnTableEntry entry = table.Entries[e] ?? throw SpawningCompiler.RefuseNull($"spawnTables[{t}].entries[{e}]");
                if (string.IsNullOrWhiteSpace(entry.Monster) || entry.Weight < 0f || entry.NightWeight < 0f)
                {
                    throw SpawningCompiler.Refuse($"Spawn table '{table.Biome}' entry #{e} is invalid.");
                }
            }
        }

        for (int t = 0; t < config.WaterSpawnTables.Count; t++)
        {
            WaterSpawnTable table = config.WaterSpawnTables[t] ?? throw SpawningCompiler.RefuseNull($"waterSpawnTables[{t}]");
            if (table.Tier is < WaterDepthTier.Shore or > WaterDepthTier.Abyss)
            {
                throw SpawningCompiler.Refuse($"Water spawn table #{t} must name a water tier (Shore..Abyss), not '{table.Tier}'.");
            }

            for (int e = 0; e < table.Entries.Count; e++)
            {
                SpawnTableEntry entry = table.Entries[e] ?? throw SpawningCompiler.RefuseNull($"waterSpawnTables[{t}].entries[{e}]");
                if (string.IsNullOrWhiteSpace(entry.Monster) || entry.Weight < 0f || entry.NightWeight < 0f)
                {
                    throw SpawningCompiler.Refuse($"Water spawn table '{table.Tier}' entry #{e} is invalid.");
                }
            }
        }

        if (config.BossLairs is { } lairs)
        {
            RequireBossLair(lairs, "bossLairs");
        }

        for (int b = 0; b < config.LandBossLairs.Count; b++)
        {
            RequireBossLair(config.LandBossLairs[b] ?? throw SpawningCompiler.RefuseNull($"landBossLairs[{b}]"), $"landBossLairs[{b}]");
        }

        if (config.Underworld?.BossLair is { } underworldLair)
        {
            RequireBossLair(underworldLair, "underworld.bossLair");
        }

        if (config.CavernBossLairs is { } cavernLairs)
        {
            RequireBossLair(cavernLairs, "cavernBossLairs");
        }

        if (config.Dungeon is { } dungeon &&
            (dungeon.ExitSafeMarginTiles < 0 || dungeon.PlayerBudget < 0 || dungeon.FillHalfTicks == 0 ||
             dungeon.RefillPerMinute < 0f || dungeon.RefillBurst < 1 || !SpawningCompiler.IsProbability(dungeon.PackSpawnChance) || dungeon.MaxPackExtra < 0))
        {
            throw SpawningCompiler.Refuse("Dungeon spawning overrides need a non-negative budget, margin and pack values, a positive fill time and burst.");
        }

        if (config.Underworld is { } under &&
            (under.LevelOffset < 0 || under.ExperienceMultiplier <= 0f || under.ExitSafeMarginTiles < 0 || under.PlayerBudget < 0 || under.FillHalfTicks == 0 ||
             under.RefillPerMinute < 0f || under.RefillBurst < 1 || !SpawningCompiler.IsProbability(under.PackSpawnChance) || under.MaxPackExtra < 0))
        {
            throw SpawningCompiler.Refuse("The underworld block needs a non-negative level offset, budget, margin and pack values, a positive fill time and burst.");
        }

        if (config.Underworld?.Lake is { } lake)
        {
            if (lake.ShoreTiles < 1 || lake.ApartDistance <= 0f)
            {
                throw SpawningCompiler.Refuse("underworld.lake needs a positive shoreTiles and apartDistance.");
            }

            for (int e = 0; e < lake.Entries.Count; e++)
            {
                _ = lake.Entries[e] ?? throw SpawningCompiler.RefuseNull($"underworld.lake.entries[{e}]");
            }
        }
    }

    private static void RequireBossLair(BossLairConfig lairs, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(lairs.Monster) || !SpawningCompiler.IsProbability(lairs.LairChance) || lairs.ActivationRadius <= 0f ||
            lairs.RespawnTicks == 0 || lairs.IdleDespawnTicks == 0)
        {
            throw SpawningCompiler.Refuse($"{fieldName} needs a monster, a lairChance in [0, 1], a positive activationRadius, respawnTicks and idleDespawnTicks.");
        }

        for (int i = 0; i < lairs.Biomes.Count; i++)
        {
            if (lairs.Biomes[i] is null)
            {
                throw SpawningCompiler.RefuseNull($"{fieldName}.biomes[{i}]");
            }
        }
    }
}
