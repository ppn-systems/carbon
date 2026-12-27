// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Persistence;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.War;

namespace Carbon.Application.World.Players;

/// <summary>Whether a player's bag may change, and whether it may trade with a place saved apart from it. Call under the world lock.</summary>
internal sealed class BagLocks(PlayerRegistry players, PlayerTradeTable trades, CharacterSaveHolds holds)
{
    /// <summary>Gets whether nothing in the bag may be used up or changed: a running trade, or a guild war.</summary>
    public bool IsBagFrozen(ulong connectionId) =>
        trades.IsBagFrozen(connectionId) ||
        // ADR-097 D5: nothing is used up or changed in a guild war.
        (players.TryGetByConnection(connectionId, out PlayerState? fighter) && fighter.Bout is WarFighter);

    /// <summary>
    /// Gets whether nothing may move between this character and a place saved apart from it (another character, a chest, a
    /// furnace, the ground, a trader, a bounty): it is in a running trade or a duel, or a guild vault commit holds its saves
    /// (ADR-085 D5), so the two sides would not be saved together.
    /// </summary>
    public bool IsBagLocked(ulong connectionId) =>
        trades.IsBagFrozen(connectionId) ||
        (players.TryGetByConnection(connectionId, out PlayerState? state) && (state.Bout is not null || holds.IsHeldOrOwedElsewhere(state.SourceCharacter.Id)));

    /// <summary>
    /// Gets whether the character trades or a commit holds its saves: it may then neither start a duel nor be taken to a war.
    /// </summary>
    public bool TradesOrIsHeld(ulong connectionId) =>
        trades.TryGet(connectionId, out _) ||
        (players.TryGetByConnection(connectionId, out PlayerState? state) && holds.IsHeld(state.SourceCharacter.Id));
}
