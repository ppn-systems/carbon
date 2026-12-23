// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Items.Catalog;

/// <summary>
/// Which boat a player holds (ADR-094 D1, D5). The server and client prediction both ask here, so they move a sailor
/// at the same speed.
/// </summary>
public static class BoatRules
{
    /// <summary>
    /// Gets the speed multiplier of the boat in the selected hotbar slot; <c>0</c> when the slot holds no boat. A boat in
    /// the bag counts for nothing.
    /// </summary>
    /// <param name="rules">Item rules.</param>
    /// <param name="inventory">The player's inventory.</param>
    /// <param name="selectedHotbarSlot">Held hotbar slot.</param>
    public static float HullSpeedOf(ItemRules rules, InventoryContainer inventory, byte selectedHotbarSlot)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inventory);
        if (selectedHotbarSlot >= PlayerInventoryLayout.HotbarCount || selectedHotbarSlot >= inventory.Capacity)
        {
            return 0f;
        }

        ItemSlot held = inventory.GetSlot(selectedHotbarSlot);
        return !held.IsEmpty && rules.Items.TryGet(held.ItemId, out ItemArchetype? def) ? def.BoatSpeed : 0f;
    }
}
