// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// Which worn piece the hovered one would replace; the card shows the difference beside each stat.
/// </summary>
internal static class ItemComparison
{
    /// <summary>
    /// Returns the worn piece that equipping <paramref name="slot"/> would replace: the armor or accessory slot quick-equip
    /// would use, or the held weapon. Empty when the hovered piece is worn itself or nothing would be replaced. A card that
    /// does not know its slot is the worn piece's own when the two are one piece.
    /// </summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="slot">Hovered item.</param>
    /// <param name="slotIndex">Inventory slot of the hovered item, or negative for an item that is not in the inventory.</param>
    /// <param name="inventory">The player's slots; empty when unknown.</param>
    /// <param name="heldSlot">The selected hotbar slot, or negative when unknown.</param>
    public static ItemSlot FindWorn(ItemRules rules, in ItemSlot slot, int slotIndex, ReadOnlySpan<ItemSlot> inventory, int heldSlot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (slot.IsEmpty || inventory.IsEmpty || slotIndex >= PlayerInventoryLayout.BagLimit ||
            !rules.Items.TryGet(slot.ItemId, out ItemArchetype? def))
        {
            return ItemSlot.Empty;
        }

        int target = def.Category switch
        {
            ItemCategory.Weapon => heldSlot,
            ItemCategory.Armor or ItemCategory.Accessory => PlayerInventoryLayout.GetQuickEquipSlotIndex(inventory, def.EquipSlot),
            ItemCategory.None or ItemCategory.Resource or ItemCategory.Consumable or ItemCategory.Tool
                or ItemCategory.Placeable or ItemCategory.Quest or _ => -1,
        };
        if (target < 0 || target >= inventory.Length || target == slotIndex || inventory[target].IsEmpty ||
            (slotIndex < 0 && IsSamePiece(in slot, in inventory[target])))
        {
            return ItemSlot.Empty;
        }

        return rules.Items.TryGet(inventory[target].ItemId, out ItemArchetype? worn) && worn.Category == def.Category
            ? inventory[target]
            : ItemSlot.Empty;
    }

    // A piece with an identity is told by it, one without by all it carries.
    private static bool IsSamePiece(in ItemSlot item, in ItemSlot worn) =>
        item.InstanceId != 0 ? item.InstanceId == worn.InstanceId : item == worn;
}
