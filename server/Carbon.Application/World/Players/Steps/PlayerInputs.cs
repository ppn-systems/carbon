// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading;
using Carbon.Abstractions.World.Players;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Gear;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Players.Steps;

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
                (safeZone && !this.IsHoldingTownUsableLocked(state, abilitySlot)))
            {
                return OpStatus.Forbidden;
            }

            state.PendingAttackInTown = safeZone;
            state.HasPendingAttack = true;
            state.HeldAttackSlot = -1;
            state.PendingAttackTargetId = targetNetworkId;
            state.PendingAttackAim = aimWorldPosition;
            state.PendingAttackAbility = abilitySlot;
            return OpStatus.Ok;
        }
    }

    // A skill cast is no hotbar slot, so a town refuses it here too.
    private bool IsHoldingTownUsableLocked(PlayerState state, byte hotbarSlot) =>
        hotbarSlot < 9 && hotbarSlot < state.Inventory.Capacity && kinds.IsUsableInTown(state.Inventory.GetSlot(hotbarSlot));
}
