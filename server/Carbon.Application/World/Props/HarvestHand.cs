// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Steps;
using Carbon.Application.World.Stamina;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Props;

/// <summary>Whether the hand of the harvest key may swing, and what the swing costs it. Call under the world lock.</summary>
internal sealed class HarvestHand(PlayerVehicles riders, SwingCadence cadence, StaminaService stamina, WorldTables tables)
{
    /// <returns>
    /// <see cref="OpStatus.Ok"/>; <see cref="OpStatus.Forbidden"/> in the saddle (ADR-105 D3);
    /// <see cref="OpStatus.RateLimited"/> while the last swing or a cast still holds the player.
    /// </returns>
    public OpStatus MaySwing(PlayerState state)
    {
        if (riders.IsRiding(state))
        {
            return OpStatus.Forbidden;
        }

        // Shares the attack cooldown with the tick-path tool swing, so the packet path cannot strike faster than a
        // normal swing (previously only the global per-connection packet limit applied).
        return !state.IsCreative && (!cadence.IsReady(state) || cadence.IsLockedByCast(state)) ? OpStatus.RateLimited : OpStatus.Ok;
    }

    /// <summary>
    /// Pays the stamina of a swing with what is held and starts the wait; <see langword="false"/> when there is not enough.
    /// ADR-033: the harvest key swings the held tool, so it pays the same as a tick-path swing.
    /// </summary>
    public bool TryPayForSwing(PlayerState state, in ItemSlot held)
    {
        if (!state.IsCreative && !stamina.TrySpend(state, stamina.GetSwingCost(state, tables.ItemRules, in held)))
        {
            return false;
        }

        cadence.Start(state);
        return true;
    }
}
