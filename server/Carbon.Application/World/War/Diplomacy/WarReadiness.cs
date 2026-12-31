// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;

namespace Carbon.Application.World.War.Diplomacy;

/// <summary>
/// Whether a player of one world is free to be taken to a war: alive, and in no duel, trade or vault operation. A tower
/// run or any other instance is its own world and is refused by the caller.
/// </summary>
internal sealed class WarReadiness(
    Lock gate, PlayerRegistry players, BagLocks bags, RaidDefenders defenders)
{
    /// <summary>Gets the answer; takes the world's lock.</summary>
    public bool IsFreeForWar(ulong connectionId)
    {
        lock (gate)
        {
            return players.TryGetByConnection(connectionId, out PlayerState? state) && this.IsFreeLocked(state);
        }
    }

    private bool IsFreeLocked(PlayerState state) =>
        !state.IsDead && !state.IsLingering && state.Bout is null && !state.IsCreative && !state.IsGodMode &&
        !bags.TradesOrIsHeld(state.Session.ConnectionId) &&
        !defenders.IsDefendingLocked(state);
}
