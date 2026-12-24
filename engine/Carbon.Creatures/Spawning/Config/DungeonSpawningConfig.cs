// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Spawning.Config;

/// <summary>
/// Dungeon-specific monster spawner overrides loaded from <c>spawning.json</c> (ADR-076):
/// a slower pace, a smaller budget, and an exit-ladder safe zone.
/// </summary>
public sealed class DungeonSpawningConfig
{
    /// <summary>Gets or sets the tile radius kept monster-free around underground cave exits.</summary>
    public int ExitSafeMarginTiles { get; set; } = 8;

    /// <summary>Gets or sets the monsters a lone player has around them in dungeons.</summary>
    public int PlayerBudget { get; set; } = 26;

    /// <summary>Gets or sets the ticks in which an empty cavern area fills to half.</summary>
    public uint FillHalfTicks { get; set; } = 900;

    /// <summary>Gets or sets how many killed monsters a minute are replaced for one player on one spot.</summary>
    public float RefillPerMinute { get; set; } = 8f;

    /// <summary>Gets or sets how many kills on one spot are replaced before the cap.</summary>
    public int RefillBurst { get; set; } = 8;

    /// <summary>Gets or sets the pack spawn probability in dungeons.</summary>
    public float PackSpawnChance { get; set; } = 0.20f;

    /// <summary>Gets or sets the maximum extra packmates in dungeons.</summary>
    public int MaxPackExtra { get; set; } = 1;
}
