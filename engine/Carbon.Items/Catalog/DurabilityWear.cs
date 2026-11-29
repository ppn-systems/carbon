// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Repair;

namespace Carbon.Items.Catalog;

/// <summary>
/// The one wear rule every durable item follows (ADR-035): a step lowers durability, and the step that takes it to 0 or
/// below destroys the item. Crossing the critical share of <c>repair.json → durabilityWarning</c> is reported once per
/// descent, so the owner is warned before the break. Pure and allocation-free; the server applies the result.
/// </summary>
public static class DurabilityWear
{
    /// <summary>Applies <paramref name="loss"/> durability of wear to <paramref name="slot"/>.</summary>
    /// <param name="rules">Item rules (definitions and the repair table's warning shares).</param>
    /// <param name="slot">The worn item.</param>
    /// <param name="loss">Durability to remove; nothing happens when it is not positive.</param>
    /// <returns>The worn or broken item and what the step crossed.</returns>
    public static DurabilityWearOutcome Apply(ItemRules rules, in ItemSlot slot, float loss)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (loss <= 0f ||
            slot.IsEmpty ||
            !rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) ||
            def.MaxDurability <= 0f)
        {
            return new DurabilityWearOutcome(slot, Changed: false, Broke: false, ReachedCritical: false);
        }

        float next = slot.Durability - loss;
        if (next <= 0f)
        {
            return new DurabilityWearOutcome(ItemSlot.Empty, Changed: true, Broke: true, ReachedCritical: false);
        }

        float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(def, ItemEnhancementPolicy.GetUpgradeLevel(in slot));
        bool reachedCritical =
            rules.Repair.GetDurabilityBand(slot.Durability, max) != DurabilityBand.Critical &&
            rules.Repair.GetDurabilityBand(next, max) == DurabilityBand.Critical;
        return new DurabilityWearOutcome(slot with { Durability = next }, Changed: true, Broke: false, reachedCritical);
    }
}
