// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Water;
using Carbon.Contracts.Common.Worlds;
using Carbon.Maps.Streaming;
using Carbon.Maps.Underworld;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Events;

namespace Carbon.Application.World.Death;

/// <summary>Stands a fallen player up again, whole. Call under the world lock.</summary>
internal sealed class PlayerRevival(
    WorldSimulation simulation,
    ChunkWorld2D chunkWorld,
    WorldKind worldKind,
    PlayerMeals meals,
    PlayerRest rest,
    NeedsService needs,
    ICharacterChanges characters)
{
    /// <summary>Restores a dead player's health, mana, stamina and needs, optionally teleporting to the sanctuary spawn.</summary>
    public void Revive(PlayerState state, bool teleportToSanctuary)
    {
        // ADR-202 D10: whoever asks, nothing raises one whose life ended.
        if (state.IsSpectator)
        {
            return;
        }

        simulation.Entities.SetHealth(state.Entity, new HealthComponent(state.Stats.MaxHealth, state.Stats.MaxHealth));
        simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        if (teleportToSanctuary && worldKind != WorldKind.Dungeon)
        {
            Vector2 sanctuaryPos = chunkWorld.SpawnWorldPosition;
            simulation.EnqueueCommand(SimulationCommand.Teleport(state.Entity, sanctuaryPos));
        }
        else if (simulation.Entities.HasTransform(state.Entity))
        {
            this.StandAshore(state);
        }
        if (simulation.Entities.HasVelocity(state.Entity))
        {
            simulation.Entities.SetVelocity(state.Entity, new Velocity2D(0f, 0f, 5f));
        }

        if (simulation.Entities.HasCollider(state.Entity))
        {
            Collider2D col = simulation.Entities.GetCollider(state.Entity);
            simulation.Entities.SetCollider(state.Entity, col with { IsTrigger = false });
        }

        state.IsDead = false;
        OxygenService.RefillBreath(state); // a full breath at the sanctuary
        meals.StopLocked(state, MealInterruptReason.Died);
        rest.WakeLocked(state);
        needs.ResetAfterDeath(state.Entity);
        state.RefillVitals();
        state.IsStatsDirty = true;
        characters.MarkDirty(state, inventoryChanged: false);
    }

    // ADR-227 D8: nobody stands up in lava. One who died in it stands at its edge. The move is made when the world next
    // steps, and lava passes them over until then.
    private void StandAshore(PlayerState state)
    {
        ref Transform2D transform = ref simulation.Entities.GetTransform(state.Entity);
        Vector2 ashore = LavaShore.Ashore(chunkWorld, transform.Position);
        if (ashore != transform.Position)
        {
            simulation.EnqueueCommand(SimulationCommand.Teleport(state.Entity, ashore));
            state.IsBoundAshore = true;
        }
    }
}
