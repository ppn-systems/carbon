// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Application.World.Farming.Harvesting;

/// <summary>Reads what a player holds. Call under the world lock.</summary>
internal sealed class HeldItems
{
    private readonly WorldTables _tables;

    public HeldItems(WorldTables tables) => _tables = tables;

    public HeldTool Of(PlayerState state)
    {
        byte slotIndex = state.Session.SelectedHotbarSlot;
        ItemSlot stack = state.Inventory.GetSlot(slotIndex);
        string code = !stack.IsEmpty && _tables.ItemRules.ItemCatalog.TryGet(stack.ItemId, out ItemCatalogEntry? entry) ? entry.Code : string.Empty;
        return new HeldTool(slotIndex, stack, code);
    }
}
