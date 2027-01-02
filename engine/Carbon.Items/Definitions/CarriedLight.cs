// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Data.Registry;

namespace Carbon.Items.Definitions;

/// <summary>
/// Which light a hero carries: the widest of what is held and what is worn in the two accessory slots. The client draws it
/// and the server judges what it lights by this one rule.
/// </summary>
public static class CarriedLight
{
    /// <summary>Gets the widest light of the three things; <see cref="ItemLightSpec.None"/> when none gives light.</summary>
    /// <param name="items">The item catalogue.</param>
    /// <param name="held">The item id of the selected hotbar slot, 0 when empty.</param>
    /// <param name="firstAccessory">The item id of the first accessory slot, 0 when empty.</param>
    /// <param name="secondAccessory">The item id of the second accessory slot, 0 when empty.</param>
    public static ItemLightSpec Of(DefinitionRegistry<uint, ItemArchetype> items, uint held, uint firstAccessory, uint secondAccessory)
    {
        ArgumentNullException.ThrowIfNull(items);
        return Wider(Wider(SpecOf(items, held), SpecOf(items, firstAccessory)), SpecOf(items, secondAccessory));
    }

    private static ItemLightSpec SpecOf(DefinitionRegistry<uint, ItemArchetype> items, uint itemId) =>
        itemId != 0 && items.TryGet(itemId, out ItemArchetype? item) ? item.Light : ItemLightSpec.None;

    // The first of two as wide stays, so that the order of the slots decides the colour and not the order of the ids.
    private static ItemLightSpec Wider(ItemLightSpec first, ItemLightSpec second) => second.Radius > first.Radius ? second : first;
}
