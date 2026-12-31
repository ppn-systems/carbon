// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Players.Ports;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Primitives.Time;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players.Steps;

/// <summary>
/// The protection after standing up (ADR-124 D1-D4): a tick deadline on the player, a buff the owner sees and a mark
/// that keeps monsters off. Called only under the world lock.
/// </summary>
internal sealed class PlayerProtection(WorldSimulation simulation, IStatusBoard statusEffects, ushort tickRate, IWorldClock clock)
{
    /// <summary>
    /// Protects for <paramref name="seconds"/>; 0 takes the length of the <c>protected</c> status, which is that of a
    /// paid revive.
    /// </summary>
    public void GrantLocked(PlayerState state, float seconds = 0f)
    {
        if (seconds <= 0f && statusEffects.Catalog.TryGetByKey(StatusEffectKeys.Protected, out StatusEffectDefinition definition))
        {
            seconds = definition.DurationSeconds;
        }

        state.ProtectedUntilTick = clock.CurrentTick + SimulationTicks.CutOff(seconds, tickRate);
        simulation.Entities.SetComponent(state.Entity, default(UntargetableComponent));
        _ = statusEffects.Apply(state.Entity, StatusEffectKeys.Protected, StatusSource.None, 0, seconds);
    }

    /// <summary>Ends the protection now; does nothing for a player without one.</summary>
    public void EndLocked(PlayerState state)
    {
        if (state.ProtectedUntilTick == 0UL)
        {
            return;
        }

        state.ProtectedUntilTick = 0UL;
        _ = simulation.Entities.RemoveComponent<UntargetableComponent>(state.Entity);
        _ = statusEffects.RemoveByKey(state.Entity, StatusEffectKeys.Protected);
    }

    /// <summary>Takes the mark off a protection that ran out.</summary>
    public void ExpireLocked(PlayerState state)
    {
        if (state.ProtectedUntilTick != 0UL && !state.IsProtected(clock.CurrentTick))
        {
            this.EndLocked(state);
        }
    }
}
