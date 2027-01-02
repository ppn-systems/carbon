// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>The species that lie under the lava of the underworld, and where in a lake one is born (ADR-227 D10).</summary>
public sealed record LavaLakeConfig
{
    /// <summary>Gets how many tiles of lava lie on every side of a birthplace, so that only a large lake has one.</summary>
    [JsonInclude]
    public int ShoreTiles { get; internal set; } = 3;

    /// <summary>Gets the world units at least between two of them, so that a lake has one and a long one a few.</summary>
    [JsonInclude]
    public float ApartDistance { get; internal set; } = 768f;

    /// <summary>Gets the species and their weights.</summary>
    [JsonInclude]
    public IReadOnlyList<SpawnTableEntry> Entries { get; internal set; } = [];
}
