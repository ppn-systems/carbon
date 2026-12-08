// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Items.Enhancement;

/// <summary>
/// Governs forge enhancement levels (<c>+0..+10</c>) stored on <see cref="ItemSlot.UpgradeLevel"/>,
/// stat scaling multipliers, effective max durability, and the lookups into the data-driven attempt table
/// (<see cref="EnhancementTable"/>, <c>enhancement.json</c>).
/// </summary>
public static class ItemEnhancementPolicy
{
    /// <summary>Maximum enhancement level achievable through forging.</summary>
    public const byte MaxUpgradeLevel = 10;

    /// <summary>Extracts the item's enhancement level (<c>0..10</c>) from <paramref name="slot"/>.</summary>
    public static byte GetUpgradeLevel(in ItemSlot slot) =>
        slot.IsEmpty ? (byte)0 : Math.Clamp(slot.UpgradeLevel, (byte)0, MaxUpgradeLevel);

    /// <summary>Returns a copy of <paramref name="slot"/> with <paramref name="upgradeLevel"/> updated cleanly.</summary>
    public static ItemSlot WithUpgradeLevel(in ItemSlot slot, byte upgradeLevel) =>
        slot with { UpgradeLevel = Math.Clamp(upgradeLevel, (byte)0, MaxUpgradeLevel) };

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
        return rules.Enhancement.GetStatMultiplier(Math.Min(upgradeLevel, MaxUpgradeLevel));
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
        return rules.Enhancement.GetEffectiveMaxDurability(archetype.MaxDurability, Math.Min(upgradeLevel, MaxUpgradeLevel));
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
            && rules.Enhancement.TryGetStep(GetUpgradeLevel(in slot), GetItemTier(rules, slot.ItemId), out step);
    }

    /// <summary>Returns the catalog tier of <paramref name="itemId"/> (<c>1</c> when unknown), which prices its forging.</summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="itemId">Item id.</param>
    /// <returns>The item tier.</returns>
    public static int GetItemTier(ItemRules rules, uint itemId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) ? Math.Max(1, entry.Tier) : 1;
    }
}
