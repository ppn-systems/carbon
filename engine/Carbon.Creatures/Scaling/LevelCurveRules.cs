// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Scaling;

/// <summary>Judges how levels rise with distance, and how stats rise with levels.</summary>
internal static class LevelCurveRules
{
    public static void Require(SpawningConfig config)
    {
        IReadOnlyList<LevelBand> bands = config.Level.Bands;
        if (bands.Count > 0 && bands[0] is null)
        {
            throw SpawningCompiler.RefuseNull("level.bands[0]");
        }

        if (bands.Count == 0 || bands[0].StartDistance != 0f || config.Level.MaxLevel < 1 || config.Level.LevelsPerUnitBeyond < 0f)
        {
            throw SpawningCompiler.Refuse("Level curve needs at least one band starting at distance 0 and a positive max level.");
        }

        for (int i = 0; i < bands.Count; i++)
        {
            LevelBand band = bands[i] ?? throw SpawningCompiler.RefuseNull($"level.bands[{i}]");
            if (band.EndDistance <= band.StartDistance || band.EndLevel < band.StartLevel || band.StartLevel < 1f)
            {
                throw SpawningCompiler.Refuse($"Level band '{band.Name}' must have increasing distance and non-decreasing level >= 1.");
            }

            if (i > 0 && (band.StartDistance != bands[i - 1].EndDistance || band.StartLevel != bands[i - 1].EndLevel))
            {
                throw SpawningCompiler.Refuse($"Level band '{band.Name}' must start where '{bands[i - 1].Name}' ends (distance and level).");
            }
        }

        RequireCurve(config.StatCurves.Hp, "hp");
        RequireCurve(config.StatCurves.Damage, "damage");
        RequireCurve(config.StatCurves.Armor, "armor");
        RequireCurve(config.StatCurves.Speed, "speed");
    }

    private static void RequireCurve(StatCurve curve, string name)
    {
        if (curve.PerLevel < 0f || curve.Exponent <= 0f || curve.MaxMultiplier < 1f)
        {
            throw SpawningCompiler.Refuse($"Stat curve '{name}' must have perLevel >= 0, exponent > 0, maxMultiplier >= 1.");
        }
    }
}
