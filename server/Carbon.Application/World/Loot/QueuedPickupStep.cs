// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Acts;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Loot;

/// <summary>Picks up the ground loot a player asked for since the last tick. Call under the world lock.</summary>
internal sealed class QueuedPickupStep(GroundLootPickupService lootPickup, PlayerActs acts, WorldSimulation simulation)
{
    private const float ReachSquared = 84f * 84f;

    /// <summary>Serves and clears the player's request.</summary>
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
