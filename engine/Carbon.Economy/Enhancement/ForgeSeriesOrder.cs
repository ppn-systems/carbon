// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Enhancement;

/// <summary>What one request asks of the forge (ADR-197 D1).</summary>
/// <param name="SlotIndex">Slot of the item.</param>
/// <param name="ProtectionItemId">Scroll to spend where it applies, or <c>0</c>.</param>
/// <param name="MaxAttempts">Most attempts to make.</param>
public readonly record struct ForgeSeriesOrder(int SlotIndex, uint ProtectionItemId, int MaxAttempts);
