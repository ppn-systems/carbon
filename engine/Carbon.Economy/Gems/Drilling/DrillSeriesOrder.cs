// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Gems.Drilling;

/// <summary>What one request asks of the drill (ADR-197 D8).</summary>
/// <param name="SlotIndex">Slot of the item.</param>
/// <param name="MaxAttempts">Most attempts to make.</param>
public readonly record struct DrillSeriesOrder(int SlotIndex, int MaxAttempts);
