// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Rifts;

/// <summary>Why a rift offer or run ended (ADR-106 D3, D7).</summary>
public enum RiftEndReason : byte
{
    /// <summary>Not ended.</summary>
    None = 0,

    /// <summary>The boss fell.</summary>
    Completed = 1,

    /// <summary>The clock ran out.</summary>
    TimedOut = 2,

    /// <summary>The player left.</summary>
    Left = 3,

    /// <summary>The player stayed disconnected too long.</summary>
    Disconnected = 4,

    /// <summary>The party that opened the rift no longer exists.</summary>
    PartyDisbanded = 5,

    /// <summary>The offer was declined by the leader, or too few agreed in time.</summary>
    Cancelled = 6,

    /// <summary>Every rift zone is in use.</summary>
    Full = 7,
}
