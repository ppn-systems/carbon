// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.War;

namespace Carbon.Application.World.Players;

/// <summary>What the features of a world let go of once a leaving player's record is taken. Call under the world lock.</summary>
internal sealed class DepartureCleanup(
    WarfieldService warfield,
    MapStudy maps,
    RunningHunts hunts,
    WorldBountyCoordinator bounties,
    CodexSaver codexSaver,
    PetSpawner pets)
{
    /// <summary>Lets go of one player.</summary>
    public void RunLocked(PlayerState state)
    {
        // After the snapshot: it must hold the values from before the war (ADR-097).
        warfield.War?.Fighters.RemoveLocked(state);
        maps.ForgetLocked(state.SourceCharacter.Id);
        hunts.LeaveLocked(state.SourceCharacter.Id);
        bounties.OnPlayerRemovedLocked(state.SourceCharacter.Id);
        codexSaver.OnPlayerRemovedLocked(state);
        pets.RemoveLocked(state);
    }
}
