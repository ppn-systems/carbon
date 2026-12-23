// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Projectiles;

/// <summary>Applies the damage of a projectile hit; implemented by the world, which owns players and the damage pipeline.</summary>
internal interface IProjectileHitHandler
{
    /// <summary>A player's projectile hit <paramref name="monster"/> (closest along the swept segment).</summary>
    void OnMonsterHit(in ProjectileState projectile, Entity monster, Vector2 segmentStart, Vector2 shotDirection);

    /// <summary>
    /// For a player's projectile: when the owner is in a duel, <paramref name="duelist"/> is set and only the opponent can
    /// be hit (ADR-084). Returns <see langword="true"/> when the projectile is consumed.
    /// </summary>
    bool TryHitOpponent(in ProjectileState projectile, Vector2 segmentStart, Vector2 segmentEnd, out bool duelist);

    /// <summary>
    /// Tests a monster projectile's swept segment against players and applies damage to the first one hit.
    /// Returns <see langword="true"/> when a player was hit (the projectile is consumed).
    /// </summary>
    bool TryHitPlayer(in ProjectileState projectile, Vector2 segmentStart, Vector2 segmentEnd);
}
