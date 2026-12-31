// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>The item a card shows for something the forge only names, not one the hero's bag holds.</summary>
internal static class ForgeHover
{
    public static ItemSlot Stack(ItemRules rules, uint itemId) =>
        new(itemId, 1, Durability: rules.Items.TryGet(itemId, out ItemArchetype? def) ? def.MaxDurability : 0f);
}
