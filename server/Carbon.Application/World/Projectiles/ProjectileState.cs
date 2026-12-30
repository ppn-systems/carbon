// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core.Combat;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Projectiles;

/// <summary>A server projectile in flight, keyed by its network id.</summary>
internal readonly record struct ProjectileState(
    Entity Entity,
    ulong OwnerNetworkId,
    ulong OwnerConnectionId,
    bool FromPlayer,
    ushort VisualArchetype,
    float Damage,
    bool IsCritical,
    Vector2 Velocity,
    uint RemainingTicks,
    ShotAffliction Affliction = default,
    bool IsWeaponShot = false,
    uint BoutId = 0U,
    Carbon.Progression.Characters.DamageKind DamageKind = Carbon.Progression.Characters.DamageKind.Physical,
    MonsterBlow? Blow = null,
    Vector2? Shooter = null);
