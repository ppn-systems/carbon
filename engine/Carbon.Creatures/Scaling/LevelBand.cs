// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Scaling;

/// <summary>
/// One contiguous distance band of the level curve. Inside a band the level eases from <see cref="StartLevel"/>
/// to <see cref="EndLevel"/> with a smoothstep, so bands read as plateaus joined by smooth ramps.
/// </summary>
public sealed record LevelBand
{
    /// <summary>Gets the band name (e.g. "heartland").</summary>
    [JsonInclude]
    public string Name { get; internal set; } = string.Empty;

    /// <summary>Gets the inclusive start distance from the world origin, in world units.</summary>
    public float StartDistance { get; init; }

    /// <summary>Gets the exclusive end distance from the world origin, in world units.</summary>
    public float EndDistance { get; init; }

    /// <summary>Gets the level at <see cref="StartDistance"/>.</summary>
    public float StartLevel { get; init; }

    /// <summary>Gets the level at <see cref="EndDistance"/>.</summary>
    public float EndLevel { get; init; }
}
