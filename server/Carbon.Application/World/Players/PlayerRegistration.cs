// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Replication;

using Carbon.Creatures.Pets;

namespace Carbon.Application.World.Players;

/// <summary>Lists an arrived player and tells those who keep their own account of players. Under the world lock.</summary>
internal sealed class PlayerRegistration(
    PlayerRegistry players,
    KeptGoldRoom goldRoom,
    IWarRoster warfield,
    AoiReplicator replication)
{
    /// <summary>Adds the player to the world.</summary>
    public void RegisterLocked(ulong connectionId, PlayerState state, CharacterRecord character)
    {
        state.Pets = PetRoster.Deserialize(character.Pets);
        state.Companion.News.Restate(!state.Pets.IsEmpty);
        players.Add(state);
        goldRoom.Restore(state);
        warfield.AttachWarFighterLocked(state);
        replication.Track(connectionId);
    }
}
