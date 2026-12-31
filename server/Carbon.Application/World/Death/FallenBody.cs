// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Monsters;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.StatusEffects;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Death;

/// <summary>The body of a player who has fallen, for a death and for the rift. Call under the world lock.</summary>
internal sealed class FallenBody(WorldSimulation simulation, MonsterAggro aggro, StatusEffectService statusEffects) : IFallenBodies
{
    /// <summary>Lays the body down: no health, no movement, nothing blocks on it and nothing it asked for is left.</summary>
    public void LayDownLocked(PlayerState victim)
    {
        victim.IsDead = true;
        HealthComponent hp = simulation.Entities.GetHealth(victim.Entity);
        simulation.Entities.SetHealth(victim.Entity, new HealthComponent(0f, hp.Max));
        simulation.MarkDirty(victim.Entity, EntityDirtyMask.Health);
        if (simulation.Entities.HasVelocity(victim.Entity))
        {
            simulation.Entities.SetVelocity(victim.Entity, new Velocity2D(0f, 0f, 5f));
        }

        if (simulation.Entities.HasCollider(victim.Entity))
        {
            Collider2D collider = simulation.Entities.GetCollider(victim.Entity);
            simulation.Entities.SetCollider(victim.Entity, collider with { IsTrigger = true });
        }

        victim.HasPendingInput = false;
        victim.IsPendingJump = false;
        victim.HasPendingAttack = false;
        victim.PendingPickupLootId = 0UL;
    }

    /// <summary>Monsters drop the body as a target and every effect on it ends (ADR-029).</summary>
    public void LetGoLocked(PlayerState victim, Vector2 position)
    {
        aggro.Drop(victim.Entity, position);
        statusEffects.Clear(victim.Entity);
    }
}
