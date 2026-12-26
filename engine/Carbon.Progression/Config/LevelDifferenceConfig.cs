// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Config;

/// <summary>
/// Kill experience scaling by <c>monsterLevel - playerLevel</c>: monsters more than <see cref="GraceLevels"/> below the
/// player lose <see cref="PenaltyPerLevel"/> per extra level (floored at <see cref="MinMultiplier"/>); monsters above the
/// player give <see cref="BonusPerLevel"/> per level (capped at <see cref="MaxMultiplier"/>).
/// </summary>
public sealed class LevelDifferenceConfig
{
    /// <summary>Gets the levels below the player that still pay full experience.</summary>
    [JsonInclude]
    public int GraceLevels { get; internal set; } = 5;

    /// <summary>Gets the penalty per level beyond the grace window.</summary>
    [JsonInclude]
    public float PenaltyPerLevel { get; internal set; } = 0.1f;

    /// <summary>Gets the lowest multiplier for far lower-level monsters.</summary>
    [JsonInclude]
    public float MinMultiplier { get; internal set; } = 0.1f;

    /// <summary>Gets the bonus per level the monster is above the player.</summary>
    [JsonInclude]
    public float BonusPerLevel { get; internal set; } = 0.05f;

    /// <summary>Gets the highest multiplier for higher-level monsters.</summary>
    [JsonInclude]
    public float MaxMultiplier { get; internal set; } = 1.25f;
}
