// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Loot;

namespace Carbon.Application.World.Players;

/// <summary>
/// Readies every player for the simulation step, in this order: protection runs out, stats and look follow the gear,
/// the queued move, recovery (mana, mending, needs), the cavern hazard and a queued pickup. Call under the world lock.
/// </summary>
internal sealed class PlayerPreparationStep(
    PlayerRegistry players,
    PlayerProtection protection,
    WornGear gear,
    PlayerMovementStep movement,
    PlayerRecovery recovery,
    CavernHazardStep cavernHazards,
    QueuedPickupStep pickups)
{
    /// <summary>Readies the players one by one.</summary>
    public void StepLocked(float dt)
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            protection.ExpireLocked(state);
            gear.SyncLocked(state);
            bool isSprinting = movement.StepLocked(state, dt);
            recovery.StepLocked(state, dt, isSprinting);
            cavernHazards.StepLocked(state);
            pickups.StepLocked(state);
        }

        foreach (KeyValuePair<ulong, PlayerState> pair in players.Spectators)
        {
            movement.GlideLocked(pair.Value);
        }
    }
}
