// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// Deterministic difficulty scaling: level from distance to the world origin (first player spawn point), stats from
/// per-level curves, plus night empowerment. Pure and allocation-free.
/// </summary>
public sealed class MonsterScaling
{
    private readonly SpawningConfig _config;

    /// <summary>
    /// Initializes a new instance of the <see cref="MonsterScaling"/> class.
    /// </summary>
    /// <param name="config">Validated spawning configuration.</param>
    public MonsterScaling(SpawningConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _config = config;
    }

    /// <summary>Gets the configuration.</summary>
    public SpawningConfig Config => _config;

    /// <summary>
    /// Evaluates the continuous (fractional) level at <paramref name="distance"/> world units from the origin.
    /// Non-decreasing in distance and continuous across band boundaries. The underworld adds
    /// <see cref="SpawningConfig.LevelOffset"/> here, where the choice of species and the numbers both end (ADR-227 D9).
    /// </summary>
    /// <param name="distance">Distance from the world origin.</param>
    /// <param name="bandIndex">Index of the containing band (band count beyond the last band).</param>
    /// <returns>Continuous level clamped to <c>[1, MaxLevel]</c>.</returns>
    public float EvaluateLevel(float distance, out int bandIndex)
    {
        float d = float.IsNaN(distance) ? 0f : MathF.Max(0f, distance);
        IReadOnlyList<LevelBand> bands = _config.Level.Bands;
        float level;
        bandIndex = bands.Count;

        LevelBand last = bands[^1];
        if (d >= last.EndDistance)
        {
            level = last.EndLevel + ((d - last.EndDistance) * _config.Level.LevelsPerUnitBeyond);
        }
        else
        {
            level = last.EndLevel;
            for (int i = 0; i < bands.Count; i++)
            {
                LevelBand band = bands[i];
                if (d < band.EndDistance)
                {
                    float t = (d - band.StartDistance) / (band.EndDistance - band.StartDistance);
                    float eased = t * t * (3f - (2f * t));
                    level = band.StartLevel + ((band.EndLevel - band.StartLevel) * eased);
                    bandIndex = i;
                    break;
                }
            }
        }

        return Math.Clamp(level + _config.LevelOffset, 1f, _config.Level.MaxLevel);
    }

    /// <summary>
    /// Gets the whole level of the area <paramref name="distance"/> world units from the origin: the level a monster
    /// spawned there has, and that its species must hold.
    /// </summary>
    /// <param name="distance">Distance from the world origin.</param>
    /// <param name="bandIndex">Index of the containing band (band count beyond the last band).</param>
    public int LevelAt(float distance, out int bandIndex) => (int)MathF.Floor(this.EvaluateLevel(distance, out bandIndex));

    /// <summary>
    /// Computes the level and scaled stats of <paramref name="def"/> spawned <paramref name="distance"/> world units
    /// from the world origin, optionally empowered by night and active Blood Moon (ADR-068).
    /// </summary>
    /// <param name="distance">Distance from the world origin.</param>
    /// <param name="isNight">Whether the spawn happens at night (from the simulation time-of-day input).</param>
    /// <param name="def">Monster definition.</param>
    /// <param name="isBloodMoon">Whether a Blood Moon event is currently active.</param>
    /// <returns>Scaled stats.</returns>
    public ScaledMonsterStats Compute(float distance, bool isNight, MonsterDefinition def, bool isBloodMoon = false)
    {
        ArgumentNullException.ThrowIfNull(def);

        int level = this.LevelAt(distance, out int bandIndex);
        return this.ComputeAtLevel(level, bandIndex, isNight, def, isBloodMoon);
    }

    /// <summary>Scales a monster to a chosen level, wherever it stands (base defence waves, ADR-096 D5).</summary>
    public ScaledMonsterStats ComputeAtLevel(int level, int bandIndex, bool isNight, MonsterDefinition def, bool isBloodMoon = false)
    {
        ArgumentNullException.ThrowIfNull(def);
        level = (int)Math.Clamp(level, 1f, _config.Level.MaxLevel);
        StatCurvesConfig curves = _config.StatCurves;
        float statMult = !isNight
            ? 1f
            : isBloodMoon
                ? MathF.Max(_config.Night.StatMultiplier, _config.BloodMoon.StatMultiplier)
                : _config.Night.StatMultiplier;
        float speedMult = isNight && isBloodMoon ? _config.BloodMoon.MoveSpeedMultiplier : 1f;
        MonsterBaseStats stats = def.Stats;

        return new ScaledMonsterStats(
            level,
            bandIndex,
            MaxHealth: stats.Hp * curves.Hp.Evaluate(level) * statMult,
            Damage: stats.Damage * curves.Damage.Evaluate(level) * statMult,
            Armor: stats.Armor * curves.Armor.Evaluate(level) * statMult,
            MoveSpeed: stats.Speed * curves.Speed.Evaluate(level) * speedMult,
            isNight);
    }

    /// <summary>
    /// The stats of a monster in an arena (ADR-095): the curves at its level, without the distance from the spawn or the
    /// night. The level is taken as given; the scales are the arena's own.
    /// </summary>
    public ScaledMonsterStats ComputeInArena(int level, MonsterDefinition def, float healthScale = 1f, float damageScale = 1f, float speedScale = 1f)
    {
        ArgumentNullException.ThrowIfNull(def);
        StatCurvesConfig curves = _config.StatCurves;
        MonsterBaseStats stats = def.Stats;

        return new ScaledMonsterStats(
            level,
            BandIndex: 0,
            MaxHealth: stats.Hp * curves.Hp.Evaluate(level) * healthScale,
            Damage: stats.Damage * curves.Damage.Evaluate(level) * damageScale,
            Armor: stats.Armor * curves.Armor.Evaluate(level),
            MoveSpeed: stats.Speed * curves.Speed.Evaluate(level) * speedScale,
            IsNight: false);
    }
}
