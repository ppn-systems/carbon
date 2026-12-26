// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>
/// Weighted entry of a biome spawn table.
/// </summary>
public sealed record SpawnTableEntry
{
    /// <summary>Gets the monster identifier.</summary>
    [JsonInclude]
    public string Monster { get; internal set; } = string.Empty;

    /// <summary>Gets the daytime weight (0 disables daytime spawns).</summary>
    public float Weight { get; init; }

    /// <summary>Gets the night weight; defaults to <see cref="Weight"/> when omitted.</summary>
    public float? NightWeight { get; init; }
}
