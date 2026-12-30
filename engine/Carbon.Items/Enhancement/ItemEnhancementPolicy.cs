// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Items.Enhancement;

/// <summary>
/// Governs forge enhancement levels (<c>+0..+10</c>) stored on <see cref="ItemSlot.UpgradeLevel"/>,
/// the materials an attempt takes and the stock check against them.
/// The lookups that need the item tables stand with them, in <c>ItemEnhancementRules</c>.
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
    /// Gets how many of <paramref name="material"/>'s item one attempt takes from the bag: a scroll that is also a material
    /// is spent twice, so it is needed on top.
    /// </summary>
    /// <param name="material">A material of the step.</param>
    /// <param name="protectionItemId">The picked scroll, or <c>0</c> for none.</param>
    public static int NeededQuantity(RecipeIngredient material, uint protectionItemId) =>
        material.Quantity + (material.ItemId == protectionItemId ? 1 : 0);

    /// <summary>Checks the materials of <paramref name="step"/> and the scroll against <paramref name="slots"/>.</summary>
    /// <param name="slots">Inventory slots the attempt spends from.</param>
    /// <param name="step">The attempt row.</param>
    /// <param name="protectionItemId">The picked scroll, or <c>0</c> for none.</param>
    public static EnhancementStock CheckStock(ReadOnlySpan<ItemSlot> slots, EnhancementStep step, uint protectionItemId)
    {
        ArgumentNullException.ThrowIfNull(step);
        ReadOnlySpan<RecipeIngredient> materials = step.MaterialSpan;
        for (int i = 0; i < materials.Length; i++)
        {
            if (InventoryContainer.CountItem(slots, materials[i].ItemId) < NeededQuantity(materials[i], protectionItemId))
            {
                return EnhancementStock.MissingMaterial;
            }
        }

        return protectionItemId != 0U && InventoryContainer.CountItem(slots, protectionItemId) < 1
            ? EnhancementStock.MissingProtection
            : EnhancementStock.Ok;
    }
}
