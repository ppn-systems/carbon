// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Acts;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Maps.Building;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Loot;

/// <summary>The ground loot a player asks for, and the step that picks it up.</summary>
internal sealed class QueuedPickupStep(
    GroundLootPickupService lootPickup, PlayerActs acts, WorldSimulation simulation, Lock gate, PlayerRegistry players)
{
    private const float ReachSquared = InteractionReach.PickupPx * InteractionReach.PickupPx;

    /// <summary>Keeps what a living player wants to pick up until the next tick.</summary>
    public OpStatus Wish(ulong connectionId, ulong lootNetworkId)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
            {
                return OpStatus.Forbidden;
            }

            state.PendingPickupLootId = lootNetworkId;
            return OpStatus.Ok;
        }
    }

    /// <summary>Serves and clears the player's request. Call under the world lock.</summary>
    public void StepLocked(PlayerState state)
    {
        if (state.PendingPickupLootId == 0UL)
        {
            return;
        }

        if (state.Bout is null)
        {
            ushort held = acts.HeldItem(state.Session.ConnectionId);
            if (lootPickup.TryPickup(state, state.PendingPickupLootId, ReachSquared))
            {
                acts.Tell(state, PlayerAct.Pluck, simulation.Entities.GetTransform(state.Entity).Position, held);
            }
        }

        state.PendingPickupLootId = 0UL;
    }
}
