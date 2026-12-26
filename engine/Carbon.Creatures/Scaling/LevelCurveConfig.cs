// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Creatures.Scaling;

/// <summary>
/// Distance-to-level curve: contiguous <see cref="LevelBand"/>s, then linear growth beyond the last band.
/// </summary>
public sealed record LevelCurveConfig
{
    /// <summary>Gets the contiguous bands ordered by distance, starting at 0.</summary>
    [JsonInclude]
    public IReadOnlyList<LevelBand> Bands { get; internal set; } = [];

    /// <summary>Gets the levels gained per world unit beyond the last band.</summary>
    public float LevelsPerUnitBeyond { get; init; }

    /// <summary>Gets the maximum monster level.</summary>
    [JsonInclude]
    public int MaxLevel { get; internal set; } = 60;
}
