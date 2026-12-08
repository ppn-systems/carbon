// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;

namespace Carbon.Items.Catalog.Tools;

/// <summary>The result of one wear step on an item (ADR-035).</summary>
/// <param name="Slot">The item after the step: worn, or <see cref="ItemSlot.Empty"/> when it broke.</param>
/// <param name="Changed">Whether the step changed the item at all (an item without durability never wears).</param>
/// <param name="Broke">Whether the step took the item to 0 durability, destroying it.</param>
/// <param name="ReachedCritical">Whether the step took the item from above to at or below the critical warning share.</param>
public readonly record struct DurabilityWearOutcome(ItemSlot Slot, bool Changed, bool Broke, bool ReachedCritical);
