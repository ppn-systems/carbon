// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;

namespace Carbon.Contracts.Items;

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

/// <summary>Which states of a slot hold its board (ADR-077).</summary>
public static class BountySlotStates
{
    /// <summary>The states in which a slot holds its board: the contract is accepted, or finished and not collected.</summary>
    public static ImmutableArray<BountySlotState> Holding { get; } = [BountySlotState.Accepted, BountySlotState.Completed];

    /// <summary>Whether a slot in <paramref name="state"/> holds its board.</summary>
    public static bool Holds(BountySlotState state) => Holding.Contains(state);
}
