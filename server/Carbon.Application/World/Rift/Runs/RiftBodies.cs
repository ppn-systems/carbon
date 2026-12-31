// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Death;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>A member's body: laid down, stood up and made whole (ADR-106 D3). Call under the world lock.</summary>
internal sealed class RiftBodies(WorldSimulation simulation, StatusEffectService statusEffects, PlayerRevival revival, FallenBody body)
{
    public void LayDown(PlayerState victim)
    {
        body.LayDownLocked(victim);
        body.LetGoLocked(victim, simulation.Entities.GetTransform(victim.Entity).Position);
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
