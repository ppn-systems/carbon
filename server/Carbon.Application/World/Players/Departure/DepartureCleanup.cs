// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Ports;

namespace Carbon.Application.World.Players.Departure;

/// <summary>What the features of a world settle and let go of once a leaving player's record is taken. Call under the world lock.</summary>
internal sealed class DepartureCleanup(
    IWarRoster warfield,
    IMapMemory maps,
    DepartingHunt hunt,
    IBountyArrivals bounties,
    ICodexKeeping codexSaver,
    IPetWithdrawal pets,
    Spectators spectators)
{
    /// <summary>Pays what one player still has coming and lets go of them.</summary>
    public void RunLocked(PlayerState state)
    {
        // After the snapshot: it must hold the values from before the war (ADR-097).
        warfield.RemoveWarFighterLocked(state);
        maps.ForgetLocked(state.SourceCharacter.Id);
        hunt.LeaveLocked(state);
        bounties.LeftLocked(state.SourceCharacter.Id);
        codexSaver.OnPlayerRemovedLocked(state);
        pets.RemoveLocked(state);
        spectators.LeaveLocked(state, state.Session.ConnectionId);
    }
}
