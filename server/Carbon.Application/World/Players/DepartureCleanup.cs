// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.War;

namespace Carbon.Application.World.Players;

/// <summary>What the features of a world settle and let go of once a leaving player's record is taken. Call under the world lock.</summary>
internal sealed class DepartureCleanup(
    WarfieldService warfield,
    MapStudy maps,
    RunningHunts hunts,
    TreasurePrize prizes,
    BountyArrivals bounties,
    CodexSaver codexSaver,
    PetSpawner pets,
    Spectators spectators)
{
    /// <summary>Pays what one player still has coming and lets go of them.</summary>
    public void RunLocked(PlayerState state)
    {
        // After the snapshot: it must hold the values from before the war (ADR-097).
        warfield.War?.Fighters.RemoveLocked(state);
        maps.ForgetLocked(state.SourceCharacter.Id);
        // A win that waited for the bag is paid now: the hunt leaves with the hunter.
        if (hunts.Find(state.SourceCharacter.Id) is { IsWon: true } won)
        {
            _ = prizes.TryWinLocked(state, won);
        }

        hunts.LeaveLocked(state.SourceCharacter.Id);
        bounties.LeftLocked(state.SourceCharacter.Id);
        codexSaver.OnPlayerRemovedLocked(state);
        pets.RemoveLocked(state);
        spectators.LeaveLocked(state, state.Session.ConnectionId);
    }
}
