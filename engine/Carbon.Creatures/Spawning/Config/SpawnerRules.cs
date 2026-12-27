// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Spawning.Config;

/// <summary>Judges the spawner's own numbers: packs, budgets, despawning, the night and the Blood Moon.</summary>
internal static class SpawnerRules
{
    public static void Require(SpawningConfig config)
    {
        if (config.SafeZoneRadius < 0f || config.VillageSafeMarginTiles < 0 || config.PlacementAttempts < 1 ||
            config.MaxPackExtra < 0 || config.PackMinRadius < 0f || config.PackMaxRadius < config.PackMinRadius)
        {
            throw SpawningCompiler.Refuse("Spawner safe zone, village margin and pack values must be non-negative; placement attempts must be positive.");
        }

        if (config.PlayerBudget < 0 || config.WorldBudget < 0 || config.GroupBudgetShare < 0f || config.GroupBudgetMaxMultiplier < 1f ||
            config.FirstFillMinDistance < 0f || config.SpawnRadius <= config.FirstFillMinDistance ||
            config.FillHalfTicks == 0 || config.RefillPerMinute < 0f || config.RefillBurst < 1)
        {
            throw SpawningCompiler.Refuse(
                "Spawner budget needs playerBudget >= 0, worldBudget >= 0, groupBudgetShare >= 0, groupBudgetMaxMultiplier >= 1, spawnRadius > " +
                "firstFillMinDistance >= 0, fillHalfTicks > 0, refillPerMinute >= 0 and refillBurst >= 1.");
        }

        if (config.DespawnNearDistance < 0f || config.DespawnFarDistance < config.DespawnNearDistance || config.DespawnMeanTicks == 0)
        {
            throw SpawningCompiler.Refuse("Spawner despawn distances need 0 <= despawnNearDistance <= despawnFarDistance and despawnMeanTicks > 0.");
        }

        if (config.SpawnRadius <= SpawningConfig.SentHalfExtent)
        {
            throw SpawningCompiler.Refuse($"spawnRadius must be beyond the {SpawningConfig.SentHalfExtent} a player is sent, or nothing could appear out of sight.");
        }

        if (config.DespawnFarDistance < config.SpawnRadius)
        {
            throw SpawningCompiler.Refuse("despawnFarDistance must be at least spawnRadius, or monsters would leave as fast as they appear.");
        }

        if (!SpawningCompiler.IsProbability(config.PackSpawnChance))
        {
            throw SpawningCompiler.Refuse("PackSpawnChance must lie in [0, 1].");
        }

        if (config.MotherlodePack.Size < 1 || config.MotherlodePack.PerExtraPlayer < 0 ||
            config.MotherlodePack.Max < config.MotherlodePack.Size || config.MotherlodePack.WarningSeconds < 0f)
        {
            throw SpawningCompiler.Refuse("motherlodePack needs size >= 1, perExtraPlayer >= 0, max >= size and warningSeconds >= 0.");
        }

        if (config.ScanIntervalTicks == 0)
        {
            throw SpawningCompiler.Refuse("Spawner scan interval must be positive.");
        }

        if (!SpawningCompiler.IsProbability(config.DayEliteChance) || !SpawningCompiler.IsProbability(config.Night.EliteChance))
        {
            throw SpawningCompiler.Refuse("Elite chances must lie in [0, 1].");
        }

        if (config.Night.StatMultiplier < 1f || config.Night.DensityMultiplier < 1f)
        {
            throw SpawningCompiler.Refuse("Night stat and density multipliers must be >= 1 (night is never weaker).");
        }

        if (config.BloodMoon.MinDayNumber < 1 || config.BloodMoon.CooldownDays < 0 || config.BloodMoon.PityMaxDays < 1 ||
            !SpawningCompiler.IsProbability(config.BloodMoon.FullMoonChance) || !SpawningCompiler.IsProbability(config.BloodMoon.OtherMoonChance) ||
            !SpawningCompiler.IsProbability(config.BloodMoon.EliteChance) ||
            config.BloodMoon.StatMultiplier < 1f || config.BloodMoon.MoveSpeedMultiplier < 1f ||
            config.BloodMoon.DensityMultiplier < 1f || config.BloodMoon.AggroMultiplierBonus < 1f ||
            config.BloodMoon.ExperienceMultiplier < 1f || config.BloodMoon.BonusLootRolls < 0)
        {
            throw SpawningCompiler.Refuse("BloodMoon configuration values must be non-negative, probabilities in [0, 1], and multipliers >= 1.");
        }
    }
}
