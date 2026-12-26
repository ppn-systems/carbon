// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Immutable;
using Carbon.Contracts.Items;

namespace Carbon.Economy.Bounties;

/// <summary>Which states of a slot hold its board (ADR-077).</summary>
public static class BountySlotStates
{
    /// <summary>The states in which a slot holds its board: the contract is accepted, or finished and not collected.</summary>
    public static ImmutableArray<BountySlotState> Holding { get; } = [BountySlotState.Accepted, BountySlotState.Completed];

    /// <summary>Whether a slot in <paramref name="state"/> holds its board.</summary>
    public static bool Holds(BountySlotState state) => Holding.Contains(state);
}
