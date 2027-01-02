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

    /// <summary>
    /// Gets the keeper of the Root Fire and how it wakes (ADR-227 D10). Where it lairs is the seed's to say, so
    /// <see cref="BossLairConfig.Biomes"/> and <see cref="BossLairConfig.LairChance"/> are not read.
    /// </summary>
    public BossLairConfig? BossLair { get; init; }

    /// <summary>
    /// Gets how many levels a monster there stands above one on the surface at the same tile, in the choice of its species
    /// as in its numbers (ADR-227 D9).
    /// </summary>
    [JsonInclude]
    public int LevelOffset { get; internal set; } = 10;

    /// <summary>Gets what a kill there pays in experience for each one the same kill pays on the surface.</summary>
    [JsonInclude]
    public float ExperienceMultiplier { get; internal set; } = 1f;

    /// <summary>Gets the tile radius kept monster-free around a shaft and an ascent.</summary>
    [JsonInclude]
    public int ExitSafeMarginTiles { get; internal set; } = 10;

    /// <summary>Gets the monsters a lone player has around them there.</summary>
    [JsonInclude]
    public int PlayerBudget { get; internal set; } = 22;

    /// <summary>Gets the ticks in which an empty area fills to half.</summary>
    [JsonInclude]
    public uint FillHalfTicks { get; internal set; } = 900;

    /// <summary>Gets how many killed monsters a minute are replaced for one player on one spot.</summary>
    [JsonInclude]
    public float RefillPerMinute { get; internal set; } = 7f;

    /// <summary>Gets how many kills on one spot are replaced before the cap.</summary>
    [JsonInclude]
    public int RefillBurst { get; internal set; } = 6;

    /// <summary>Gets the pack spawn probability there.</summary>
    [JsonInclude]
    public float PackSpawnChance { get; internal set; } = 0.25f;

    /// <summary>Gets what lies in its lakes of lava, or <see langword="null"/> when nothing does.</summary>
    [JsonInclude]
    public LavaLakeConfig? Lake { get; internal set; }

    /// <summary>Gets the maximum extra packmates there.</summary>
    [JsonInclude]
    public int MaxPackExtra { get; internal set; } = 2;
}
