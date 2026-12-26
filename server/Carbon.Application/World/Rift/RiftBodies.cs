// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Combat;
using Carbon.Application.World.Death;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Rift;

/// <summary>A member's body: laid down, stood up and made whole (ADR-106 D3). Call under the world lock.</summary>
internal sealed class RiftBodies(WorldSimulation simulation, StatusEffectService statusEffects, PlayerRevival revival, MonsterAggro aggro)
{
    public void LayDown(PlayerState victim)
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
        aggro.Drop(victim.Entity, simulation.Entities.GetTransform(victim.Entity).Position);
        statusEffects.Clear(victim.Entity);
        victim.IsStatsDirty = true;
    }

    /// <summary>Stands a fallen member up where they lie.</summary>
    public void Raise(PlayerState state)
    {
        if (state.IsDead)
        {
            revival.Revive(state, teleportToSanctuary: false);
        }
    }

    /// <summary>Full health and no effects, for a blow that takes nothing.</summary>
    public void Heal(PlayerState state)
    {
        HealthComponent hp = simulation.Entities.GetHealth(state.Entity);
        simulation.Entities.SetHealth(state.Entity, new HealthComponent(hp.Max, hp.Max));
        simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        statusEffects.Clear(state.Entity);
    }

    /// <summary>A member leaves the rift standing, whole and clean.</summary>
    public void Restore(PlayerState state)
    {
        this.Raise(state);
        this.Heal(state);
        state.IsStatsDirty = true;
    }
}
