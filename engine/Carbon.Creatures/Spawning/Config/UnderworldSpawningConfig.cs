// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>What <c>spawning.json</c> says of the land under the mines (ADR-227).</summary>
public sealed record UnderworldSpawningConfig
{
    /// <summary>
    /// Gets whether monsters live there. <see langword="false"/> until it has species of its own (ADR-227 D10): neither the
    /// spawner nor a lair places one, on land or in water.
    /// </summary>
    [JsonInclude]
    public bool Monsters { get; internal set; }
}
