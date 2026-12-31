// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players.Ports;

namespace Carbon.Application.World.Players.Departure;

/// <summary>What becomes of the hunt of a player who leaves. Call under the world lock.</summary>
internal sealed class DepartingHunt(IHuntsUnderway hunts, IHuntPayout prizes)
{
    /// <summary>Pays a win that waited and lets the hunt go.</summary>
    public void LeaveLocked(PlayerState state)
    {
        // A win that waited for the bag is paid now: the hunt leaves with the hunter.
        if (hunts.Find(state.SourceCharacter.Id) is { IsWon: true } won)
        {
            _ = prizes.TryWinLocked(state, won);
        }

        hunts.LeaveLocked(state.SourceCharacter.Id);
    }
}
