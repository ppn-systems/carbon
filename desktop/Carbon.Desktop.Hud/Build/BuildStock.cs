// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Construction;

namespace Carbon.Desktop.Hud.Build;

/// <summary>What the player has of a building material: in the bag and in the storage nearby.</summary>
internal static class BuildStock
{
    public static int Carried(IWorldInventoryView inventory, ReadOnlySpan<ItemSlot> slots, string itemCode) =>
        inventory.Items.Rules.ItemCatalog.TryGetByCode(itemCode, out ItemCatalogEntry? entry) ? PlayerInventoryLayout.CountItem(slots, entry.Id) : 0;

    public static int Stored(IWorldInventoryView inventory, string itemCode) =>
        inventory.Items.Rules.ItemCatalog.TryGetByCode(itemCode, out ItemCatalogEntry? entry) ? inventory.CountInStorage(entry.Id) : 0;

    public static bool Covers(IWorldInventoryView inventory, ReadOnlySpan<ItemSlot> slots, IReadOnlyList<MaterialCost> costs)
    {
        for (int i = 0; i < costs.Count; i++)
        {
            if (Carried(inventory, slots, costs[i].ItemId) + Stored(inventory, costs[i].ItemId) < costs[i].Quantity)
            {
                return false;
            }
        }

        return true;
    }
}
