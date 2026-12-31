// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Combat.Attacks;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.Gear;

/// <summary>
/// How often a player swings: the wait between two swings, the press held until it ends, and the share of a tick left
/// over. Called only under the world lock.
/// </summary>
internal sealed class SwingCadence(AbilityCooldowns cooldowns, NeedsService needs, int tickRate)
{
    private readonly AbilityCooldowns _cooldowns = cooldowns ?? throw new ArgumentNullException(nameof(cooldowns));
    private readonly NeedsService _needs = needs ?? throw new ArgumentNullException(nameof(needs));

    /// <summary>Gets whether the last swing's wait is over.</summary>
    public bool IsReady(PlayerState state) => _cooldowns.IsReady(state.Entity, AbilityIds.Attack);

    /// <summary>Gets whether the lock of a skill that is being cast still keeps the player from swinging.</summary>
    public bool IsLockedByCast(PlayerState state) => !_cooldowns.IsReady(state.Entity, AbilityIds.ActionLock);

    /// <summary>
    /// Holds a press that came within <see cref="AttackInputBuffer.Seconds"/> of the end of the wait; returns whether it
    /// is held.
    /// </summary>
    public bool TryHold(PlayerState state)
    {
        uint window = (uint)SimulationTicks.RoundedUp(AttackInputBuffer.Seconds, tickRate);
        if (_cooldowns.RemainingTicks(state.Entity, AbilityIds.Attack) > window)
        {
            return false;
        }

        state.HeldAttackSlot = state.Session.SelectedHotbarSlot;
        return true;
    }

    /// <summary>
    /// Starts the wait of a swing. A wait is whole ticks, so the share of a tick left over goes to the next swing and
    /// the average interval is exact.
    /// </summary>
    public void Start(PlayerState state)
    {
        float exact = _needs.ScaleAttackCooldown(state.Entity, SwingInterval.Ticks(tickRate, state.Stats.AttackSpeedMultiplier));
        float owed = exact + state.AttackCooldownCarry;
        uint ticks = (uint)owed;
        state.AttackCooldownCarry = owed - ticks;
        _cooldowns.Start(state.Entity, AbilityIds.Attack, ticks);
    }
}
