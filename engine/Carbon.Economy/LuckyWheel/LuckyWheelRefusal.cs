// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.LuckyWheel;

/// <summary>Why a spin of the wheel cannot be paid for (ADR-082). The values follow the order in which they are asked.</summary>
public enum LuckyWheelRefusal : byte
{
    /// <summary>The spin goes through.</summary>
    None = 0,

    /// <summary>There is no wheel, or no odds that fit its wedges.</summary>
    NotConfigured = 1,

    /// <summary>The wheel does not sell that many spins at once.</summary>
    InvalidSpinCount = 2,

    /// <summary>The bag holds fewer tickets than the spins cost.</summary>
    MissingTickets = 3,

    /// <summary>The bag cannot take a prize from every roll.</summary>
    BagFull = 4,

    /// <summary>The purse cannot take the largest prize of every roll.</summary>
    WalletCapReached = 5,
}
