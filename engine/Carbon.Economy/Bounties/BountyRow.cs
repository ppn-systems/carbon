// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;

namespace Carbon.Economy.Bounties;

/// <summary>
/// One row of a hero's day as it is stored (ADR-077 D4): a contract slot, or one of the board's own rows
/// (<see cref="BountyBoardRows"/>).
/// </summary>
public readonly record struct BountyRow(int DayNumber, byte SlotIndex, BountySlotState State, ushort Progress);
