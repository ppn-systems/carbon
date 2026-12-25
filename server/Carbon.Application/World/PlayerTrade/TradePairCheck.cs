// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Pairs;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Contracts.Items;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>Whether two players may trade: to ask, to accept, to carry on and to swap (ADR-059).</summary>
/// <param name="proximity">Reach and combat.</param>
/// <param name="persistence">Who is held by a vault commit (ADR-085).</param>
/// <param name="players">Players in the world.</param>
internal sealed class TradePairCheck(PairProximity proximity, CharacterPersistenceService persistence, PlayerRegistry players)
{
    /// <summary>Finds both players of an accepted trade and checks that they may carry it on.</summary>
    /// <returns><see cref="PlayerTradeResult.None"/>, with both players, or why the trade cannot go on.</returns>
    public PlayerTradeResult CheckAccepted(ActivePlayerTrade trade, ulong now, out PlayerState? a, out PlayerState? b)
    {
        b = null;
        return players.TryGetByConnection(trade.Requester, out a) && players.TryGetByConnection(trade.Target, out b)
            ? this.Check(a, b, now)
            : PlayerTradeResult.Disconnected;
    }

    /// <summary>Both players alive, free, out of combat and within reach of each other.</summary>
    /// <returns>The first reason against it, or <see cref="PlayerTradeResult.None"/>.</returns>
    public PlayerTradeResult Check(PlayerState a, PlayerState b, ulong now)
    {
        // A held character (ADR-085) is not saved with its partner, which ADR-059 D4 needs.
        if (a.IsDead || b.IsDead || a.Bout is not null || b.Bout is not null || a.IsLingering || b.IsLingering ||
            persistence.IsHeld(a.SourceCharacter.Id) || persistence.IsHeld(b.SourceCharacter.Id) || !proximity.ArePlaced(a, b))
        {
            return PlayerTradeResult.Busy;
        }

        if (proximity.IsInCombat(a, b, now))
        {
            return PlayerTradeResult.InCombat;
        }

        return proximity.IsOutOfReach(a, b) ? PlayerTradeResult.TooFar : PlayerTradeResult.None;
    }
}
