// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.Repair;

namespace Carbon.Items.Catalog.Tools;

/// <summary>
/// The one wear rule every durable item follows (ADR-035): a step lowers durability, and the step that takes it to 0 or
/// below destroys the item. Crossing the critical share of <c>repair.json → durabilityWarning</c> is reported once per
/// descent of a repairable item, so the owner can repair it before the break. Pure and allocation-free; the server applies the result.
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

        // ADR-052: an Unbreaking line lowers the wear of this item (data caps it at 40%); ADR-198: gems of a weapon add to it.
        float less = rules.Enchantments.SumEffect(in slot, EnchantEffect.DurabilityLossPercent) + rules.Gems.GetWearPercent(in slot);
        loss *= 1f - Math.Clamp(less * 0.01f, 0f, 0.9f);
        float next = slot.Durability - loss;
        if (next <= 0f)
        {
            return new DurabilityWearOutcome(ItemSlot.Empty, Changed: true, Broke: true, ReachedCritical: false);
        }

        float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, def, ItemEnhancementPolicy.GetUpgradeLevel(in slot));
        bool reachedCritical =
            rules.Repair.TryGetFamily(slot.ItemId, out _) &&
            rules.Repair.Bands.Of(slot.Durability, max) != DurabilityBand.Critical &&
            rules.Repair.Bands.Of(next, max) == DurabilityBand.Critical;
        return new DurabilityWearOutcome(slot with { Durability = next }, Changed: true, Broke: false, reachedCritical);
    }
}
