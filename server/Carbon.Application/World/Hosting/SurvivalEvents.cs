// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Death;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Events;
using Carbon.Combat.Statuses;
using Carbon.Simulation.World;
using Carbon.Survival.Events;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// The one reader of what a tick's needs step published: finished and stopped meals, changed needs, and the damage and the
/// deaths of the starving. Each goes to the part that owns it. Call under the world lock.
/// </summary>
internal sealed class SurvivalEvents(
    PlayerRegistry players,
    WorldSimulation simulation,
    StatusEffectService statusEffects,
    NeedsService needs,
    EatenMeal eaten,
    Starvation starvation,
    ICharacterChanges characters)
{
    public void ProcessLocked()
    {
        this.ReadMeals();
        this.ReadInterruptions();
        this.ReadChanges();
        this.ReadDamage();
        this.ReadKills();

        // All five are cleared after the last is read: a kill above stops a meal, and that interruption must not stay
        // behind to stop a meal begun in the next tick.
        simulation.Events.Clear<MealCompletedEvent>();
        simulation.Events.Clear<MealInterruptedEvent>();
        simulation.Events.Clear<NeedStateChangedEvent>();
        simulation.Events.Clear<DamageEvent>();
        simulation.Events.Clear<EntityKilledEvent>();
    }

    private void ReadMeals()
    {
        ReadOnlySpan<MealCompletedEvent> meals = simulation.Events.Read<MealCompletedEvent>();
        for (int i = 0; i < meals.Length; i++)
        {
            if (players.TryGetByEntity(simulation, meals[i].Entity, out PlayerState? state))
            {
                eaten.ConsumeLocked(state);

                // ADR-029 D6: food poisoning is the poisoned status effect.
                if (meals[i].Poisoned)
                {
                    _ = statusEffects.Apply(state.Entity, StatusEffectKeys.Poisoned, StatusSource.Food, durationSeconds: needs.Config.PoisonDurationSeconds);
                }
            }
        }
    }

    private void ReadInterruptions()
    {
        ReadOnlySpan<MealInterruptedEvent> interrupts = simulation.Events.Read<MealInterruptedEvent>();
        for (int i = 0; i < interrupts.Length; i++)
        {
            if (players.TryGetByEntity(simulation, interrupts[i].Entity, out PlayerState? state))
            {
                state.EatingSlot = -1;
                state.IsStatsDirty = true;
            }
        }
    }

    private void ReadChanges()
    {
        ReadOnlySpan<NeedStateChangedEvent> changes = simulation.Events.Read<NeedStateChangedEvent>();
        for (int i = 0; i < changes.Length; i++)
        {
            if (players.TryGetByEntity(simulation, changes[i].Entity, out PlayerState? state))
            {
                state.IsStatsDirty = true;
                characters.MarkDirty(state, inventoryChanged: false);
            }
        }
    }

    // NeedsSystem publishes starvation pulses as self-inflicted DamageEvent / EntityKilledEvent.
    private void ReadDamage()
    {
        ReadOnlySpan<DamageEvent> damage = simulation.Events.Read<DamageEvent>();
        for (int i = 0; i < damage.Length; i++)
        {
            ref readonly DamageEvent hit = ref damage[i];
            if (hit.Attacker == hit.Target && players.TryGetByEntity(simulation, hit.Target, out PlayerState? state))
            {
                starvation.HurtLocked(state);
            }
        }
    }

    private void ReadKills()
    {
        ReadOnlySpan<EntityKilledEvent> kills = simulation.Events.Read<EntityKilledEvent>();
        for (int i = 0; i < kills.Length; i++)
        {
            ref readonly EntityKilledEvent kill = ref kills[i];
            if (kill.Killer == kill.Victim &&
                players.TryGetByEntity(simulation, kill.Victim, out PlayerState? state) &&
                simulation.Entities.HasTransform(state.Entity))
            {
                starvation.EndLocked(state);
            }
        }
    }
}
