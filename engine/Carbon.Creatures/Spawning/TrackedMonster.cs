// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Simulation.ECS;

namespace Carbon.Creatures.Spawning;

/// <summary>One monster the spawner lets leave, as it was last read.</summary>
internal struct TrackedMonster
{
    /// <summary>The monster.</summary>
    public Entity Entity;

    /// <summary>Where it stood when last read.</summary>
    public Vector2 Position;

    /// <summary>Its health when last read.</summary>
    public float Health;

    /// <summary>The tick until which having been hurt keeps it.</summary>
    public ulong HurtUntil;

    /// <summary>Whether its species only comes at night, so dawn sends it away.</summary>
    public bool NightOnly;

    /// <summary>Whether it lies under the lava, which keeps others of the lake away.</summary>
    public bool Lurks;

    /// <summary>Whether another monster called it: it counts for no budget.</summary>
    public bool Called;

    /// <summary>How far beyond a player's view it could still notice them.</summary>
    public float Notice;

    /// <summary>Whether it is at rest (<c>Dormant</c>).</summary>
    public bool Resting;
}
