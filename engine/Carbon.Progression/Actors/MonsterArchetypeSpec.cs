// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Progression.Actors;

/// <summary>
/// Immutable baseline specification for a wilderness monster archetype.
/// </summary>
/// <param name="ArchetypeId">Visual &amp; protocol archetype ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="BaseLevel">Baseline monster level in Tier 0 starter zones.</param>
/// <param name="BaseMaxHealth">Baseline maximum HP.</param>
/// <param name="MoveSpeed">Movement speed in world units/sec.</param>
/// <param name="Radius">Collider radius in world units.</param>
public readonly record struct MonsterArchetypeSpec(
    ushort ArchetypeId,
    string Name,
    byte BaseLevel,
    float BaseMaxHealth,
    float MoveSpeed,
    float Radius);
