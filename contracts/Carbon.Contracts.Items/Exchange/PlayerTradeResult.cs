// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Exchange;

/// <summary>
/// Why a player-to-player trade or request ended or was refused (ADR-059). On every value except
/// <see cref="Completed"/> nothing changed hands. Values are stable on the wire: append, never renumber.
/// </summary>
public enum PlayerTradeResult : byte
{
    /// <summary>The trade is still running.</summary>
    None = 0,

    /// <summary>Both sides confirmed and the items and gold were swapped.</summary>
    Completed = 1,

    /// <summary>A player cancelled the trade or withdrew the request.</summary>
    Cancelled = 2,

    /// <summary>The other player declined the request.</summary>
    Declined = 3,

    /// <summary>The request was not answered in time.</summary>
    TimedOut = 4,

    /// <summary>The players are, or walked, too far apart.</summary>
    TooFar = 5,

    /// <summary>A player is dead, already trading or already has a request waiting.</summary>
    Busy = 6,

    /// <summary>A player is in combat.</summary>
    InCombat = 7,

    /// <summary>Too many requests in the last minute.</summary>
    RateLimited = 8,

    /// <summary>The other player declined a request from this player moments ago.</summary>
    Cooldown = 9,

    /// <summary>A bag has no room for what it would receive.</summary>
    NoSpace = 10,

    /// <summary>An offered item left its slot or changed (durability, enchant, count) before the swap.</summary>
    OfferChanged = 11,

    /// <summary>A gold amount is above the giver's balance or would take the receiver above the gold cap.</summary>
    GoldLimit = 12,

    /// <summary>The other player left the world.</summary>
    Disconnected = 13,

    /// <summary>The target player or the trade does not exist.</summary>
    NotFound = 14,

    /// <summary>The request or offer was malformed (bad slot, quantity, duplicate line, stale revision).</summary>
    Invalid = 15,
}
