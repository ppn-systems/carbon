// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Achievements;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Replication;
using Carbon.Application.World.War;

namespace Carbon.Application.World.Players;

/// <summary>Lists an arrived player and tells those who keep their own account of players. Under the world lock.</summary>
internal sealed class PlayerRegistration(
    PlayerRegistry players,
    HeldCharacterSettlement settlement,
    Func<AchievementLedger?> achievements,
    WarfieldService warfield,
    AoiReplicator replication)
{
    /// <summary>Adds the player to the world.</summary>
    public void RegisterLocked(ulong connectionId, PlayerState state, CharacterRecord character)
    {
        PetStable.AdmitLocked(state, character.Pets);
        players.Add(state);
        settlement.RestoreGoldRoom(state);
        achievements()?.SetCreative(character.Id, state.IsCreative);
        warfield.AttachWarFighterLocked(state);
        replication.Track(connectionId);
    }
}
