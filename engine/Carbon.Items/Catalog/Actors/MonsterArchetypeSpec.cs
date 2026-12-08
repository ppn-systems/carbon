// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Catalog.Actors;

/// <summary>
/// Immutable baseline specification for a wilderness monster archetype.
/// </summary>
/// <param name="ArchetypeId">Visual &amp; protocol archetype ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="BaseLevel">Baseline monster level in Tier 0 starter zones.</param>
/// <param name="BaseMaxHealth">Baseline maximum HP.</param>
/// <param name="MoveSpeed">Movement speed in world units/sec.</param>
/// <param name="Radius">Collider radius in world units.</param>
/// <param name="BaseAttackDamage">Baseline raw melee strike damage.</param>
/// <param name="WindupTicks">AI windup delay ticks before strike lands.</param>
/// <param name="AttackRange">Engagement distance before entering <c>Attack</c> state.</param>
/// <param name="ProjectileSpeed">Projectile velocity in world units/sec (<c>0</c> = melee).</param>
/// <param name="ProjectileArchetype">Visual projectile archetype ID for ranged monsters.</param>
public readonly record struct MonsterArchetypeSpec(
    ushort ArchetypeId,
    string Name,
    byte BaseLevel,
    float BaseMaxHealth,
    float MoveSpeed,
    float Radius,
    float BaseAttackDamage,
    uint WindupTicks,
    float AttackRange = 44f,
    float ProjectileSpeed = 0f,
    byte ProjectileArchetype = 0);
