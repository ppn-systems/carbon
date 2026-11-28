// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Catalog;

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
/// <param name="DropItemId">Primary ground loot drop item ID.</param>
/// <param name="DropMinQuantity">Minimum stack quantity dropped on kill.</param>
/// <param name="DropMaxQuantity">Maximum stack quantity dropped on kill.</param>
/// <param name="AttackRange">Engagement distance before entering <c>Attack</c> state.</param>
/// <param name="ProjectileSpeed">Projectile velocity in world units/sec (<c>0</c> = melee).</param>
/// <param name="ProjectileArchetype">Visual projectile archetype ID for ranged monsters.</param>
/// <param name="SecondaryDropItemId">Optional secondary drop item ID.</param>
/// <param name="SecondaryDropQuantity">Quantity of secondary drop when rolled.</param>
/// <param name="SecondaryDropChance">Probability [0..1] of secondary drop.</param>
/// <param name="RareDropItemId">Optional rare equipment/trophy drop item ID.</param>
/// <param name="RareDropChance">Probability [0..1] of rare drop.</param>
public readonly record struct MonsterArchetypeSpec(
    ushort ArchetypeId,
    string Name,
    byte BaseLevel,
    float BaseMaxHealth,
    float MoveSpeed,
    float Radius,
    float BaseAttackDamage,
    uint WindupTicks,
    uint DropItemId,
    int DropMinQuantity,
    int DropMaxQuantity,
    float AttackRange = 44f,
    float ProjectileSpeed = 0f,
    byte ProjectileArchetype = 0,
    uint SecondaryDropItemId = 0,
    int SecondaryDropQuantity = 0,
    float SecondaryDropChance = 0f,
    uint RareDropItemId = 0,
    float RareDropChance = 0f);
