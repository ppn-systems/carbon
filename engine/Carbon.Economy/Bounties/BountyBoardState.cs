// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Bounties;

/// <summary>A hero's board as it is kept (ADR-077): its day, the stamp it was rolled with, the turns used and the held contract.</summary>
public readonly record struct BountyBoardState(int DayNumber, ushort Stamp, byte TurnsUsed, BountyHeldContract? Held);
