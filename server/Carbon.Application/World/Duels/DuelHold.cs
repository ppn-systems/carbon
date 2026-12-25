// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Duels;

/// <summary>Holds what a fighter had before a duel and gives it back when it ends (ADR-084 D5).</summary>
/// <param name="simulation">The simulation (health).</param>
/// <param name="statusEffects">The status effects.</param>
/// <param name="bouts">Readies a player who just became a fighter; built after the duels it ends, hence late.</param>
internal sealed class DuelHold(WorldSimulation simulation, StatusEffectService statusEffects, Late<BoutService> bouts)
{
    /// <summary>Makes <paramref name="state"/> the fighter on <paramref name="side"/>, keeping what they have now.</summary>
    public void Take(ActiveDuel duel, int side, PlayerState state, PlayerState opponent)
    {
        DuelFighter fighter = new(duel, state, opponent);
        fighter.Hold(
            simulation.Entities.GetHealth(state.Entity).Current,
            statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer buffer) ? buffer.ActiveEffects : default);
        duel.Fighters[side] = fighter;
        state.Bout = fighter;
        bouts.Value.OnDuelStartedLocked(state);
    }

    /// <summary>Ends the player's part as a fighter and puts back what they had.</summary>
    public void GiveBack(DuelFighter fighter)
    {
        PlayerState state = fighter.State;
        state.Bout = null;
        if (!simulation.Entities.IsAlive(state.Entity))
        {
            return;
        }

        HealthComponent health = simulation.Entities.GetHealth(state.Entity);
        simulation.Entities.SetHealth(state.Entity, new HealthComponent(MathF.Min(fighter.Health, health.Max), health.Max));
        simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        state.CurrentMana = MathF.Min(fighter.Mana, state.Stats.MaxMana);
        state.Stamina.Sync(MathF.Min(fighter.Stamina, state.Stats.MaxStamina), fighter.Exhausted);
        state.LastCombatDamageTick = fighter.LastCombatDamageTick;
        if (statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer buffer))
        {
            buffer.Restore(fighter.Effects);
        }
        else if (!fighter.Effects.IsEmpty)
        {
            statusEffects.Attach(state.Entity).Restore(fighter.Effects);
        }

        simulation.MarkDirty(state.Entity, EntityDirtyMask.Custom);

        state.IsStatsDirty = true;
        state.IsPersistenceDirty = true;
    }
}
