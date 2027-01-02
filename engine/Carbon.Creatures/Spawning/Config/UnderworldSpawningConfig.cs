// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>What <c>spawning.json</c> says of the land under the mines (ADR-227).</summary>
public sealed record UnderworldSpawningConfig
{
    /// <summary>How many levels above the surface at the same tile what lives there is (ADR-227 D9).</summary>
    public const int LevelOffset = 10;

    /// <summary>
    /// Gets whether monsters live there. <see langword="false"/> until it has species of its own (ADR-227 D10): neither the
    /// spawner nor any other lair places one, on land or in water. The keeper of <see cref="BossLair"/> rises either way.
    /// </summary>
    [JsonInclude]
    public bool Monsters { get; internal set; }

    /// <summary>
    /// Gets the keeper of the Root Fire and how it wakes (ADR-227 D10). Where it lairs is the seed's to say, so
    /// <see cref="BossLairConfig.Biomes"/> and <see cref="BossLairConfig.LairChance"/> are not read.
    /// </summary>
    public BossLairConfig? BossLair { get; init; }
}
