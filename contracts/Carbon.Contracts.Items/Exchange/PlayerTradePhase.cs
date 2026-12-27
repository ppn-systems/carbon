// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Exchange;

/// <summary>Where a player-to-player trade stands (ADR-059). Values are stable on the wire.</summary>
public enum PlayerTradePhase : byte
{
    /// <summary>No trade.</summary>
    None = 0,

    /// <summary>The request was sent and waits for the other player's answer.</summary>
    Requested = 1,

    /// <summary>Both players edit their offers; either may lock.</summary>
    Open = 2,

    /// <summary>Both offers are locked; confirming opens once the countdown ends.</summary>
    Locked = 3,

    /// <summary>The trade ended; <c>Result</c> says how.</summary>
    Closed = 4,
}
