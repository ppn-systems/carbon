// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Pets.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Rift.Runs;
using Carbon.Combat.Attacks;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Combat.Damage;

/// <summary>Turns a swing or a shot of a monster into a blow on a player. Call under the world lock.</summary>
internal sealed class MonsterStrikes(
    WorldSimulation simulation,
    PlayerRegistry players,
    PetAttention petAttention,
    MonsterBlowReader blows,
    PlayerDamage damage,
    ProjectileService projectiles,
    RiftModifierEffects? rift)
{
    /// <summary>Lands a monster's attack on the player it reached.</summary>
    public bool ApplyMonsterHit(Entity attacker, Entity victim, float amount)
    {
        if (!simulation.TryGetNetworkIdentity(attacker, out NetworkIdentity attackerNet) ||
            !simulation.TryGetNetworkIdentity(victim, out NetworkIdentity victimNet) ||
            !simulation.Entities.HasTransform(victim) ||
            !players.TryGetByNetworkId(victimNet.NetworkId, out PlayerState? victimState))
        {
            return false;
        }

        petAttention.NoteAttackerLocked(victimState, attacker);

        float dealt = damage.Apply(
            victimState,
            attackerNet.NetworkId,
            victim,
            victimNet.NetworkId,
            simulation.Entities.GetTransform(victim).Position,
            amount,
            blows.ReadSwing(attacker, attackerNet.NetworkId));
        rift?.MonsterHit(attacker, dealt);
        return true;
    }

    /// <summary>Sends a monster's projectile on its way.</summary>
    public Entity LaunchMonsterProjectile(in ProjectileLaunchRequest request)
    {
        if (!simulation.TryGetNetworkIdentity(request.Owner, out NetworkIdentity ownerNet))
        {
            return Entity.Null;
        }

        return projectiles.Spawn(
            ownerNet.NetworkId,
            ownerConnectionId: 0UL,
            fromPlayer: false,
            shooter: simulation.Entities.GetTransform(request.Owner).Position,
            request.Origin,
            request.Velocity,
            request.VisualArchetype,
            request.Damage,
            isCritical: false,
            request.LifetimeTicks,
            blow: blows.ReadShot(request.Owner, ownerNet.NetworkId));
    }
}
