// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Players.Ports;
using Carbon.Creatures.Pets;

namespace Carbon.Application.World.Players.Joining;

/// <summary>Lists an arrived player and tells those who keep their own account of players. Under the world lock.</summary>
internal sealed class PlayerRegistration(
    PlayerRegistry players,
    IKeptGold goldRoom,
    IWarRoster warfield,
    IWorldViews replication)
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
