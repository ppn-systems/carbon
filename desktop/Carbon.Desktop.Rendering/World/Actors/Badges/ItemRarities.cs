// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.World.Actors.Badges;

/// <summary>The rarity of an item and the word for it, in the world and in the windows.</summary>
public static class ItemRarities
{
    /// <summary>Gets the rarity of <paramref name="itemId"/>, or common when the catalog does not know it.</summary>
    public static ItemRarity Of(ItemRules rules, uint itemId)
    {
        System.ArgumentNullException.ThrowIfNull(rules);
        return rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) ? entry.Rarity : ItemRarity.Common;
    }

    /// <summary>Gets the localized name of <paramref name="rarity"/>.</summary>
    public static string NameOf(ItemRarity rarity) => GameText.Get(rarity switch
    {
        ItemRarity.Uncommon => "tooltip.rarity.uncommon",
        ItemRarity.Rare => "tooltip.rarity.rare",
        ItemRarity.Epic => "tooltip.rarity.epic",
        ItemRarity.Legendary => "tooltip.rarity.legendary",
        ItemRarity.Common or _ => "tooltip.rarity.common",
    });
}
