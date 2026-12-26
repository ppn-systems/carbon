// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Actions;
using System.Numerics;
using System.Threading;

namespace Carbon.Application.World.Players;

/// <summary>What a player steers with. Nothing here waits for the tick: the next one reads it.</summary>
internal sealed class PlayerInputs(Lock gate, PlayerRegistry players, WorldTraits traits, HeldItemKinds kinds, PlayerMoveInputs moves) : IWorldInputService
{
    /// <inheritdoc/>
    public void EnqueueMoveInput(ulong connectionId, uint clientTick, Vector2 direction, bool sprint, bool jump = false)
    {
        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y))
        {
            return;
        }

        moves.Enqueue(connectionId, clientTick, direction, sprint, jump);
    }

    /// <inheritdoc/>
    public OpStatus EnqueueAttackInput(ulong connectionId, ulong targetNetworkId, Vector2 aimWorldPosition, byte abilitySlot)
    {
        if (!float.IsFinite(aimWorldPosition.X) || !float.IsFinite(aimWorldPosition.Y))
        {
            return OpStatus.Invalid;
        }

        // The battlefield is closed to building and harvesting like a town, and open to the war's own blows (ADR-097).
        bool safeZone = traits.IsSafeZone && !traits.IsWar;
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead ||
                (safeZone && !this.IsHoldingFireworkLocked(state, abilitySlot)))
            {
                return OpStatus.Forbidden;
            }

            state.PendingAttackFireworkOnly = safeZone;
            state.HasPendingAttack = true;
            state.HeldAttackSlot = -1;
            state.PendingAttackTargetId = targetNetworkId;
            state.PendingAttackAim = aimWorldPosition;
            state.PendingAttackAbility = abilitySlot;
            return OpStatus.Ok;
        }
    }

    // ADR-109 D5: a town refuses every blow, but a firework is only for the eyes and the festival is held in one.
    private bool IsHoldingFireworkLocked(PlayerState state, byte hotbarSlot) =>
        hotbarSlot < 9 && hotbarSlot < state.Inventory.Capacity && kinds.IsFirework(state.Inventory.GetSlot(hotbarSlot));
}
