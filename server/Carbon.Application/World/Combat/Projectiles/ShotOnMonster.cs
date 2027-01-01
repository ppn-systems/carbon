// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Projectiles;

/// <summary>What a player's shot does to a monster it reaches. Call under the world lock.</summary>
internal sealed class ShotOnMonster(PlayerRegistry players, WorldSimulation simulation, MonsterDamage monsters, ShotAfflictions afflictions)
{
    private readonly Entity[] _struck = new Entity[1];

    public void HitLocked(in ProjectileState projectile, Entity monster, Vector2 segmentStart, Vector2 shotDirection)
    {
        if (players.TryGetByConnection(projectile.OwnerConnectionId, out PlayerState? owner))
        {
            _struck[0] = monster;
            bool damaged = monsters.ApplyMonsterHits(
                owner,
                _struck,
                new PlayerBlow(
                    From: segmentStart,
                    Aim: shotDirection,
                    Damage: projectile.Damage,
                    IsCritical: projectile.IsCritical,
                    KnockbackSpeed: 85f,
                    IsWeaponStrike: projectile.IsWeaponShot));

            if (damaged && simulation.Entities.IsAlive(monster))
            {
                afflictions.AfflictLocked(in projectile, monster, owner.Entity);
            }
        }
    }
}
