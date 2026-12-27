// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Economy.Handover;

/// <summary>Units that leave one slot of a bag.</summary>
/// <param name="Slot">The bag slot they leave.</param>
/// <param name="Stack">The units, with every field of the stack they were part of.</param>
public readonly record struct LeavingUnits(int Slot, ItemSlot Stack);
