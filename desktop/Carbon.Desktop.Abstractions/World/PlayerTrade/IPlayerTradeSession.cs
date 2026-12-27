// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items.Exchange;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Abstractions.World.PlayerTrade;

/// <summary>
/// Player-to-player trade (ADR-059), as the client sees it: the requests waiting for an answer, the trade the server last
/// pushed, and the requests the window sends. The server checks everything and pushes the trade back after every change.
/// </summary>
public interface IPlayerTradeSession
{
    /// <summary>Gets the open (or requested) trade, or <see langword="null"/>.</summary>
    PlayerTradeView? Active { get; }

    /// <summary>Gets the trade requests waiting for this player's answer, oldest first.</summary>
    IReadOnlyList<PlayerTradeInviteView> Invites { get; }

    /// <summary>Gets how the last trade or request ended (shown as an icon for a moment), with the time it ended.</summary>
    (PlayerTradeResult Result, DateTimeOffset At) LastEnd { get; }

    /// <summary>Asks a nearby player to trade.</summary>
    /// <param name="targetNetworkId">The player's network id.</param>
    /// <returns><see langword="true"/> when the request was sent.</returns>
    bool TryRequest(ulong targetNetworkId);

    /// <summary>Accepts or declines a waiting request.</summary>
    /// <param name="requesterNetworkId">The requesting player's network id.</param>
    /// <param name="accept">Whether to accept.</param>
    /// <returns><see langword="true"/> when the answer was sent.</returns>
    bool TryRespond(ulong requesterNetworkId, bool accept);

    /// <summary>Replaces the own offer of the trade the player was shown.</summary>
    /// <param name="shown">The trade as the player saw it; what is sent names it.</param>
    /// <param name="gold">Gold offered.</param>
    /// <param name="lines">Bag lines offered, each with the expected item and the offered units.</param>
    /// <returns><see langword="true"/> when the offer was sent.</returns>
    bool TrySetOffer(PlayerTradeView shown, long gold, ReadOnlySpan<PlayerTradeLine> lines);

    /// <summary>Locks the own offer as the window shows it.</summary>
    bool TryLock(PlayerTradeView shown);

    /// <summary>Takes the own lock back.</summary>
    bool TryUnlock(PlayerTradeView shown);

    /// <summary>Confirms the locked trade as the window shows it.</summary>
    bool TryConfirm(PlayerTradeView shown);

    /// <summary>Cancels the trade or the request.</summary>
    bool TryCancel(PlayerTradeView shown);
}
