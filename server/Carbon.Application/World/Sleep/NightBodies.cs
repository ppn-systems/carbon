// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.AI.Components;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.StatusEffects;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Survival.Sleep;

namespace Carbon.Application.World.Sleep;

/// <summary>
/// What a night slept does to the bodies of a world (ADR-200 D8, D9): effects run down on players and monsters, and each
/// player is rested and whole, hungrier, with older food. Call under the world lock.
/// </summary>
internal sealed class NightBodies(
    WorldSimulation simulation,
    PlayerRegistry players,
    StatusEffectService statusEffects,
    NeedsService needs,
    BagSpoilage spoilage,
    ICharacterChanges characters)
{
    public void PassLocked(PassedTime passed)
    {
        ReadOnlySpan<int> monsters = simulation.Entities.GetPool<AiBrainComponent>().EntitySlots;
        for (int i = 0; i < monsters.Length; i++)
        {
            statusEffects.PassTime(simulation.Entities.GetEntity(monsters[i]), passed.Ticks);
        }

        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            this.PassLocked(pair.Value, passed);
        }

        spoilage.AdvanceLocked(passed.Seconds);
    }

    private void PassLocked(PlayerState state, PassedTime passed)
    {
        Entity entity = state.Entity;
        statusEffects.PassTime(entity, passed.Ticks);
        if (state.IsDead || !simulation.Entities.HasHealth(entity))
        {
            return;
        }

        if (simulation.Entities.HasComponent<NeedsComponent>(entity))
        {
            SleptNeeds.Pass(ref simulation.Entities.GetComponent<NeedsComponent>(entity), needs.Config, passed.Seconds);
        }

        simulation.Entities.SetHealth(entity, new HealthComponent(state.Stats.MaxHealth, state.Stats.MaxHealth));
        simulation.MarkDirty(entity, EntityDirtyMask.Health);
        state.RefillVitals();
        state.IsStatsDirty = true;
        characters.MarkDirty(state, inventoryChanged: false);
    }
}
