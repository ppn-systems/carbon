// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Projectiles;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Combat.Projectiles;

/// <summary>What the shot of a fighter does to the other side of the bout. Call under the world lock.</summary>
internal sealed class ShotOnOpponent(PlayerRegistry players, ShotPath path, BoutStrike strike, ShotAfflictions afflictions)
{
    /// <inheritdoc cref="IProjectileHitHandler.TryHitOpponent"/>
    public bool TryHitLocked(in ProjectileState projectile, Vector2 segmentStart, Vector2 segmentEnd, out bool duelist)
    {
        duelist = false;
        if (!players.TryGetByConnection(projectile.OwnerConnectionId, out PlayerState? shooter))
        {
            return false;
        }

        BoutFighter? fighter = shooter.Bout;
        if (projectile.BoutId != 0U && (fighter?.BoutId != projectile.BoutId || !fighter.IsFighting))
        {
            // Fired in a bout that is over, or by a fighter who is down: it hits nothing.
            duelist = true;
            return true;
        }

        if (fighter is null)
        {
            return false;
        }

        duelist = true;
        PlayerState? victim = null;
        float nearest = float.MaxValue;
        for (int i = 0; i < fighter.OpponentCount; i++)
        {
            PlayerState opponent = fighter.OpponentAt(i);
            if (opponent.Bout is { IsFighting: true } && path.IsNearer(opponent.Entity, segmentStart, segmentEnd, ref nearest))
            {
                victim = opponent;
            }
        }

        if (victim is null)
        {
            return false;
        }

        Entity target = victim.Entity;
        Vector2 direction = projectile.Velocity.LengthSquared() > 1e-4f ? Vector2.Normalize(projectile.Velocity) : Vector2.UnitX;
        bool damaged = strike.StrikeOpponentLocked(
            shooter,
            victim,
            new PlayerBlow(
                From: segmentStart,
                Aim: direction,
                Damage: projectile.Damage,
                IsCritical: projectile.IsCritical,
                KnockbackSpeed: 85f,
                IsWeaponStrike: projectile.IsWeaponShot),
            projectile.DamageKind);
        if (damaged && ReferenceEquals(shooter.Bout, fighter))
        {
            afflictions.AfflictLocked(in projectile, target, shooter.Entity);
        }

        return true;
    }
}
