// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Rift.Runs;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Projectiles;

/// <summary>What a shot that is no player's does to a player it reaches. Call under the world lock.</summary>
internal sealed class ShotOnPlayer(
    PlayerRegistry players,
    WorldSimulation simulation,
    ShotPath path,
    PlayerDamage damage,
    RiftModifierEffects? rift)
{
    /// <inheritdoc cref="IProjectileHitHandler.TryHitPlayer"/>
    public bool TryHitLocked(in ProjectileState projectile, Vector2 segmentStart, Vector2 segmentEnd)
    {
        // The first living body on the way of this step: the dead swallow no shot, and the nearer of two is hit.
        PlayerState? victim = null;
        float nearest = float.MaxValue;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState player = pair.Value;
            if (!player.IsDead && simulation.Entities.HasHealth(player.Entity) &&
                path.IsNearer(player.Entity, segmentStart, segmentEnd, ref nearest))
            {
                victim = player;
            }
        }

        if (victim is null)
        {
            return false;
        }

        float dealt = damage.Apply(
            victim,
            projectile.OwnerNetworkId,
            victim.Entity,
            victim.Session.PlayerNetworkId,
            simulation.Entities.GetTransform(victim.Entity).Position,
            projectile.Damage,
            projectile.Blow);
        if (simulation.TryGetEntityByNetworkId(projectile.OwnerNetworkId, out Entity shooter))
        {
            rift?.MonsterHit(shooter, dealt);
        }

        return true;
    }
}
