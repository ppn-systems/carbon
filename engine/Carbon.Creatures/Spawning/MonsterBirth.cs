// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Components;
using Carbon.Creatures.Scaling;

namespace Carbon.Creatures.Spawning;

/// <summary>One monster about to be born: what it is, where, on which side and whether anyone is meant to see it.</summary>
/// <param name="MonsterIndex">Catalog index of the species.</param>
/// <param name="Position">Spawn and home position.</param>
/// <param name="Stats">Scaled stats from <see cref="MonsterScaling"/>.</param>
/// <param name="MonsterLayer">Collider layer of the monster.</param>
/// <param name="TargetLayerMask">Collider layer mask of hostile targets.</param>
public readonly record struct MonsterBirth(
    ushort MonsterIndex,
    Vector2 Position,
    ScaledMonsterStats Stats,
    uint MonsterLayer,
    uint TargetLayerMask)
{
    /// <summary>Gets the rank, or <see langword="null"/> to derive it from the species.</summary>
    public MonsterRank? Rank { get; init; }

    /// <summary>Gets the server-only champion affixes rolled by the spawner (bit per <c>ranks.affixes</c> entry).</summary>
    public byte AffixMask { get; init; }

    /// <summary>Gets the server-only trait flags of this one monster.</summary>
    public MonsterTraits Traits { get; init; }

    /// <summary>Gets whether the birth is seen: the monster arrives before it acts (ADR-134).</summary>
    public bool IsSeen { get; init; }
}
