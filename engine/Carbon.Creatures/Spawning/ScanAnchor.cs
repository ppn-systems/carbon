// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Simulation.ECS;

namespace Carbon.Creatures.Spawning;

/// <summary>One player as the spawner sees them during a scan.</summary>
internal struct ScanAnchor
{
    /// <summary>The player, whose id keys their spawn rolls.</summary>
    public Entity Player;

    /// <summary>Where the player stands.</summary>
    public Vector2 Position;

    /// <summary>Whether this is the first scan since the player entered the world (ADR-118 D2).</summary>
    public bool IsFirstFill;

    /// <summary>Wandering monsters within the spawn radius.</summary>
    public int Count;

    /// <summary>Monsters the area may hold.</summary>
    public int Budget;

    /// <summary>What the players sharing the area multiply the budget by.</summary>
    public float GroupMultiplier;

    /// <summary>Whether the player had more monsters than the world total leaves them at the last scan.</summary>
    public bool IsOver;
}
