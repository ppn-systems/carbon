// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items;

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

    /// <summary>Replaces the own offer of the open trade.</summary>
    /// <param name="gold">Gold offered.</param>
    /// <param name="lines">Bag lines offered: slot, expected item id, units.</param>
    /// <returns><see langword="true"/> when the offer was sent.</returns>
    bool TrySetOffer(long gold, ReadOnlySpan<(ushort BagSlot, ushort ItemId, ushort Quantity)> lines);

    /// <summary>Presses Lock, Unlock, Confirm or Cancel for the open trade (at the revision the window shows).</summary>
    /// <param name="action">The button.</param>
    /// <returns><see langword="true"/> when the press was sent.</returns>
    bool TrySend(PlayerTradeAction action);
}
