// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Bounties;

/// <summary>
/// Lifecycle state of a daily bounty contract slot for one character (ADR-077).
/// </summary>
public enum BountySlotState : byte
{
    /// <summary>Available on the board to accept.</summary>
    Available = 0,

    /// <summary>Accepted by the character and in progress.</summary>
    Accepted = 1,

    /// <summary>Objective satisfied and ready to claim at the bounty board.</summary>
    Completed = 2,

    // 3 was a claimed slot, which nothing ever wrote; it is not used again.
}
