// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;
using Carbon.Maps.Biomes;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>
/// Weighted spawn table for one biome.
/// </summary>
public sealed record SpawnTable
{
    /// <summary>Gets the biome this table applies to.</summary>
    public BiomeKind Biome { get; init; }

    /// <summary>Gets the weighted entries.</summary>
    [JsonInclude]
    public IReadOnlyList<SpawnTableEntry> Entries { get; internal set; } = [];
}
