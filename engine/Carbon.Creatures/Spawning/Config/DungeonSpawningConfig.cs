// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Spawning.Config;

/// <summary>
/// Dungeon-specific monster spawner overrides loaded from <c>spawning.json</c> (ADR-076):
/// slower respawn cadence, lower cell density, and an exit-ladder safe zone.
/// </summary>
public sealed class DungeonSpawningConfig
{
    /// <summary>Gets or sets the tile radius kept monster-free around underground cave exits.</summary>
    public int ExitSafeMarginTiles { get; set; } = 8;

    /// <summary>Gets or sets the maximum number of live spawned monsters per cell in dungeons.</summary>
    public int BaseCellCap { get; set; } = 2;

    /// <summary>Gets or sets the minimum ticks between spawn attempts in a dungeon cell.</summary>
    public uint SpawnIntervalTicks { get; set; } = 1050;

    /// <summary>Gets or sets the ticks a dungeon cell waits after a monster dies before respawning.</summary>
    public uint RespawnDelayTicks { get; set; } = 7200;

    /// <summary>Gets or sets the pack spawn probability in dungeons.</summary>
    public float PackSpawnChance { get; set; } = 0.20f;

    /// <summary>Gets or sets the maximum extra packmates in dungeons.</summary>
    public int MaxPackExtra { get; set; } = 1;
}
