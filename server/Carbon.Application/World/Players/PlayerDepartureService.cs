// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Duels;
using Carbon.Application.World.PlayerTrade;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players;

/// <summary>Takes a player out of the world. Call under the world lock.</summary>
internal sealed class PlayerDepartureService(
    PlayerRegistry players,
    PlayerTradeService trade,
    DuelService duels,
    DepartureRecord record,
    DepartureCleanup cleanup,
    ConnectionRelease release,
    WorldSimulation simulation)
{
    /// <summary>Saves the player of <paramref name="connectionId"/> and removes them.</summary>
    /// <returns>Whether there was such a player.</returns>
    public bool RemoveLocked(ulong connectionId)
    {
        // ADR-059: a trade in progress is cancelled while the player is still listed; nothing has moved yet.
        trade.RemovePlayerLocked(connectionId);
        // ADR-084: the duel ends, and both are restored, before the character is snapshotted.
        duels.RemovePlayerLocked(connectionId);
        if (!players.TryRemove(connectionId, out PlayerState? state))
        {
            return false;
        }

        record.SnapshotLocked(state);
        cleanup.RunLocked(state);
        release.ReleaseLocked(state, connectionId);
        simulation.DespawnEntity(state.Entity);
        return true;
    }
}
