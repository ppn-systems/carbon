// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Projectiles;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Combat.Projectiles;

/// <summary>Hands what a projectile reaches to the rule of that target.</summary>
internal sealed class ShotImpacts(ShotOnMonster monsters, ShotOnOpponent opponents, ShotOnPlayer players) : IProjectileHitHandler
{
    /// <inheritdoc/>
    public void OnMonsterHit(in ProjectileState projectile, Entity monster, Vector2 segmentStart, Vector2 shotDirection) =>
        monsters.HitLocked(in projectile, monster, segmentStart, shotDirection);

    /// <inheritdoc/>
    public bool TryHitOpponent(in ProjectileState projectile, Vector2 segmentStart, Vector2 segmentEnd, out bool duelist) =>
        opponents.TryHitLocked(in projectile, segmentStart, segmentEnd, out duelist);

    /// <inheritdoc/>
    public bool TryHitPlayer(in ProjectileState projectile, Vector2 segmentStart, Vector2 segmentEnd) =>
        players.TryHitLocked(in projectile, segmentStart, segmentEnd);
}
