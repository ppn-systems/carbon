// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Common.Worlds;

/// <summary>
/// High-level simulation ruleset classification for a world zone (ADR-050).
/// </summary>
public enum WorldKind : byte
{
    /// <summary>Safe non-combat town hub (no hostile monster spawning, no PvP, no player building).</summary>
    TownHub = 0,

    /// <summary>Procedural open-world wilderness with monsters, gathering, and building.</summary>
    Overworld = 1,

    /// <summary>Instanced combat dungeon zone.</summary>
    Dungeon = 2,
}
