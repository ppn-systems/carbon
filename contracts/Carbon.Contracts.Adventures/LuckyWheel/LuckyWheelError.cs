// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.LuckyWheel.S2C;

namespace Carbon.Contracts.Adventures.LuckyWheel;

/// <summary>
/// Specific refusal reason returned by <see cref="LuckyWheelSpinResult"/> when a Lucky Wheel spin does not run (ADR-082).
/// </summary>
public enum LuckyWheelError : byte
{
    /// <summary>The spin succeeded and rewards were granted.</summary>
    None = 0,

    /// <summary>Malformed request (unsupported spin count, unknown NPC, or dead player).</summary>
    InvalidRequest = 1,

    /// <summary>The server's active config has an empty or disabled Lucky Wheel table.</summary>
    NotConfigured = 2,

    /// <summary>The player is too far from the Fortune Teller NPC.</summary>
    OutOfRange = 3,

    /// <summary>The player's backpack is frozen by an active player-to-player trade (ADR-059).</summary>
    BagFrozen = 4,

    /// <summary>The player does not carry enough Lucky Spin Tickets for the requested spin count.</summary>
    InsufficientTickets = 5,

    /// <summary>The backpack lacks enough empty slots after ticket deduction to guarantee every possible roll fits without bias.</summary>
    InventoryFull = 6,

    /// <summary>The player's Gold or Diamond wallet is too close to its cap to accept the maximum possible currency payout.</summary>
    WalletCapReached = 7,
}
