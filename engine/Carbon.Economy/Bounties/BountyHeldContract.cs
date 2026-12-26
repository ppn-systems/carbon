// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Bounties;

/// <summary>
/// The contract a board holds: accepted, or finished (its progress reached the count) and not collected. Its target and
/// count stand as accepted: a changed monster pool does not swap them.
/// </summary>
public readonly record struct BountyHeldContract(byte SlotIndex, ushort TargetId, ushort RequiredCount, ushort Progress);
