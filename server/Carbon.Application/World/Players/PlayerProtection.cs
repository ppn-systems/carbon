// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players;

/// <summary>
/// The protection after standing up (ADR-124 D1-D4): a tick deadline on the player, a buff the owner sees and a mark
/// that keeps monsters off. Called only under the world lock.
/// </summary>
internal sealed class PlayerProtection(WorldSimulation simulation, StatusEffectService statusEffects, ushort tickRate, Func<ulong> tick)
{
    public void GrantLocked(PlayerState state, int seconds)
    {
        state.ProtectedUntilTick = tick() + ((ulong)seconds * tickRate);
        simulation.Entities.SetComponent(state.Entity, default(UntargetableComponent));
        _ = statusEffects.TryApply(state.Entity, StatusEffectKeys.Protected, StatusSource.None, 0, seconds);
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
        if (state.ProtectedUntilTick != 0UL && !state.IsProtected(tick()))
        {
            this.EndLocked(state);
        }
    }
}
