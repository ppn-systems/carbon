// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Config;

/// <summary>
/// Monster kill experience: <c>clamp(MaxHealthFactor * maxHp + LevelFactor * level, MinXp, MaxXp)</c>, times
/// <see cref="NightMultiplier"/> for night spawns, the level-difference multiplier and the growth of the far stages.
/// </summary>
public sealed class KillExperienceConfig
{
    /// <summary>Gets the experience per point of the monster's scaled max health.</summary>
    [JsonInclude]
    public float MaxHealthFactor { get; internal set; } = 0.45f;

    /// <summary>Gets the experience per monster level.</summary>
    [JsonInclude]
    public float LevelFactor { get; internal set; } = 4f;

    /// <summary>Gets the lower clamp of the base reward.</summary>
    [JsonInclude]
    public float MinXp { get; internal set; } = 25f;

    /// <summary>Gets the upper clamp of the base reward (0 = uncapped, ADR-080).</summary>
    public float MaxXp { get; init; }

    /// <summary>Gets the night-spawn multiplier.</summary>
    [JsonInclude]
    public float NightMultiplier { get; internal set; } = 1.35f;

    /// <summary>Gets the level-difference scaling.</summary>
    [JsonRequired, JsonInclude]
    public LevelDifferenceConfig LevelDifference { get; internal set; } = new();

    /// <summary>Gets what kills far up the way pay.</summary>
    [JsonRequired, JsonInclude]
    public FarStagesConfig FarStages { get; internal set; } = new();
}
