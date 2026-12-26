// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Creatures.Spawning.Config;

/// <summary>
/// Dungeon-specific monster spawner overrides loaded from <c>spawning.json</c> (ADR-076):
/// a slower pace, a smaller budget, and an exit-ladder safe zone.
/// </summary>
public sealed record DungeonSpawningConfig
{
    /// <summary>Gets the tile radius kept monster-free around underground cave exits.</summary>
    [JsonInclude]
    public int ExitSafeMarginTiles { get; internal set; } = 8;

    /// <summary>Gets the monsters a lone player has around them in dungeons.</summary>
    [JsonInclude]
    public int PlayerBudget { get; internal set; } = 26;

    /// <summary>Gets the ticks in which an empty cavern area fills to half.</summary>
    [JsonInclude]
    public uint FillHalfTicks { get; internal set; } = 900;

    /// <summary>Gets how many killed monsters a minute are replaced for one player on one spot.</summary>
    [JsonInclude]
    public float RefillPerMinute { get; internal set; } = 8f;

    /// <summary>Gets how many kills on one spot are replaced before the cap.</summary>
    [JsonInclude]
    public int RefillBurst { get; internal set; } = 8;

    /// <summary>Gets the pack spawn probability in dungeons.</summary>
    [JsonInclude]
    public float PackSpawnChance { get; internal set; } = 0.20f;

    /// <summary>Gets the maximum extra packmates in dungeons.</summary>
    [JsonInclude]
    public int MaxPackExtra { get; internal set; } = 1;
}
