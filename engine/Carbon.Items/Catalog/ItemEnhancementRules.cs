// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;

namespace Carbon.Items.Catalog;

/// <summary>
/// What the forge's levels mean for an item of these tables: the stat and durability scaling and the lookups into the
/// data-driven attempt table (<see cref="EnhancementTable"/>, <c>enhancement.json</c>). The level itself and the stock of
/// an attempt are <see cref="ItemEnhancementPolicy"/>'s.
/// </summary>
public static class ItemEnhancementRules
{
    /// <summary>
    /// Returns the weapon/harvest/defense multiplier for <paramref name="upgradeLevel"/> from the data-driven curve
    /// (<c>enhancement.json</c> <c>statBonusPercentByLevel</c>, ADR-024).
    /// </summary>
    /// <param name="rules">Item rules holding the enhancement table.</param>
    /// <param name="upgradeLevel">Enhancement level.</param>
    /// <returns>The multiplier (<c>1</c> at +0).</returns>
    public static float GetStatMultiplier(ItemRules rules, byte upgradeLevel)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.Enhancement.GetStatMultiplier(Math.Min(upgradeLevel, ItemEnhancementPolicy.MaxUpgradeLevel));
    }

    /// <summary>Returns effective maximum durability for <paramref name="archetype"/> scaled by <paramref name="upgradeLevel"/>.</summary>
    /// <param name="rules">Item rules holding the enhancement table.</param>
    /// <param name="archetype">Item archetype.</param>
    /// <param name="upgradeLevel">Enhancement level.</param>
    /// <returns>The effective max durability (<c>durabilityBonusPercentByLevel</c>).</returns>
    public static float GetEffectiveMaxDurability(ItemRules rules, ItemArchetype archetype, byte upgradeLevel)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(archetype);
        return rules.Enhancement.GetEffectiveMaxDurability(archetype.MaxDurability, Math.Min(upgradeLevel, ItemEnhancementPolicy.MaxUpgradeLevel));
    }

    /// <summary>Returns whether <paramref name="itemId"/> is gear the forge can enhance (it has durability).</summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="itemId">Item id.</param>
    /// <returns><see langword="true"/> for weapons, tools and armor with durability.</returns>
    public static bool IsEnhanceable(ItemRules rules, uint itemId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return itemId != 0U && rules.Items.TryGet(itemId, out ItemArchetype? def) && def.MaxDurability > 0f;
    }

    /// <summary>
    /// Gets the next forge attempt for <paramref name="slot"/> from the data-driven table (<c>enhancement.json</c>,
    /// ADR-024) for the item's tier: outcome weights, materials (the tier's ingot and catalyst) and gold fee.
    /// </summary>
    /// <param name="rules">Item rules holding the enhancement table.</param>
    /// <param name="slot">Item to enhance.</param>
    /// <param name="step">The attempt row when the item can still be enhanced.</param>
    /// <returns><see langword="false"/> for empty slots, non-gear, or items at the table's max level.</returns>
    public static bool TryGetStep(ItemRules rules, in ItemSlot slot, [NotNullWhen(true)] out EnhancementStep? step)
    {
        ArgumentNullException.ThrowIfNull(rules);
        step = null;
        return !slot.IsEmpty
            && IsEnhanceable(rules, slot.ItemId)
            && rules.Enhancement.TryGetStep(ItemEnhancementPolicy.GetUpgradeLevel(in slot), rules.GetItemTier(slot.ItemId), out step);
    }

    /// <summary>
    /// Gets whether forging <paramref name="itemId"/> raises only its maximum durability: a tool that neither chops,
    /// mines nor builds (mounts, boats, fishing rods, the watering can) has no stat the level multiplies.
    /// </summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="itemId">Item id.</param>
    /// <param name="item">The item's definition when it is known.</param>
    public static bool TryGetWearOnly(ItemRules rules, uint itemId, out ItemArchetype? item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.Items.TryGet(itemId, out item) && item.Category == ItemCategory.Tool &&
            (item.Capabilities & (ToolCapabilities.ChopFlora | ToolCapabilities.MineMineral | ToolCapabilities.Build)) == 0;
    }
}
