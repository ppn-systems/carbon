// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Simulation.ECS;

namespace Carbon.Creatures.Events;

/// <summary>
/// Published when a monster is spawned. Hosts resolve the client visual archetype key and loot table from
/// <see cref="MonsterIndex"/> via the catalog; no sprite data is ever produced by the simulation.
/// </summary>
public readonly record struct MonsterSpawnedEvent(
    Entity Monster,
    ushort MonsterIndex,
    int Level,
    bool IsElite,
    bool IsNight,
    Vector2 Position,
    MonsterRank Rank = MonsterRank.Normal)
{
    /// <summary>Gets the health before the world's <see cref="Definitions.MonsterToughness"/>: what a kill pays by.</summary>
    public float PlainHealth { get; init; }
}
