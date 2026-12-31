// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;

namespace Carbon.Application.World.Persistence.Handover;

/// <summary>
/// The room kept in a purse for the gold a held request may still give: what it brings in, or what it took and gives back.
/// It outlives the wallet, which is rebuilt when the player enters again. Under the world lock.
/// </summary>
internal sealed class KeptGoldRoom(PlayerRegistry players) : IKeptGold
{
    private readonly Dictionary<Guid, long> _room = [];

    /// <summary>Keeps the room. Call once the gold that may come back has been spent.</summary>
    public void Keep(PlayerState state, long gold)
    {
        if (gold > 0L)
        {
            _room[state.SourceCharacter.Id] = gold;
            state.Wallet.ReserveGold(gold);
        }
    }

    /// <summary>Puts the room back on the new wallet of a character that left and entered again while held. Call on entry.</summary>
    public void Restore(PlayerState state)
    {
        if (_room.TryGetValue(state.SourceCharacter.Id, out long gold))
        {
            state.Wallet.ReserveGold(gold);
        }
    }

    /// <summary>Gives the room up.</summary>
    public void Release(Guid characterId)
    {
        if (_room.Remove(characterId))
        {
            players.FindByCharacter(characterId)?.Wallet.ReserveGold(0L);
        }
    }
}
