// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Storage;

namespace Carbon.Application.World.War;

/// <summary>
/// Whether a player of one world is free to be taken to a war: alive, and in no duel, trade or vault operation. A tower
/// run or any other instance is its own world and is refused by the caller.
/// </summary>
internal sealed class WarReadiness(
    Lock gate, PlayerRegistry players, PlayerTradeTable trades, GuildVaultWorldService guildVault,
    CharacterPersistenceService persistence, IBaseDefenders defenders)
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
        !trades.TryGet(state.Session.ConnectionId, out _) &&
        !guildVault.IsBusy(state.Session.ConnectionId) &&
        !persistence.IsHeld(state.SourceCharacter.Id) &&
        !defenders.IsDefendingLocked(state);
}
