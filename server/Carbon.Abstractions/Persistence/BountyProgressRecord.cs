// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;
using Carbon.Contracts.Items;

namespace Carbon.Abstractions.Persistence;

/// <summary>
/// Persisted progress for one character on one daily bounty board slot (ADR-077).
/// </summary>
/// <param name="CharacterId">Character identifier.</param>
/// <param name="DayNumber">Server day number of the board the contract belongs to.</param>
/// <param name="SlotIndex">Zero-based board slot index, or one of the board's own rows (turns used, roll stamp).</param>
/// <param name="State">Current lifecycle state of the contract.</param>
/// <param name="Progress">Current kill or delivery progress.</param>
public sealed record BountyProgressRecord(
    Guid CharacterId,
    int DayNumber,
    byte SlotIndex,
    BountySlotState State,
    ushort Progress)
{
    /// <summary>The states in which a slot holds its board: the contract is accepted, or finished and not collected.</summary>
    public static ImmutableArray<BountySlotState> HoldingStates { get; } = [BountySlotState.Accepted, BountySlotState.Completed];

    /// <summary>Whether a slot in <paramref name="state"/> holds its board.</summary>
    public static bool Holds(BountySlotState state) => HoldingStates.Contains(state);
}
