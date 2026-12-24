// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>Rarity colours for slot borders and tooltip titles (common keeps the neutral UI border).</summary>
internal static class ItemRarityColors
{
    public static readonly ColorRgba Uncommon = RarityPalette.Uncommon;
    public static readonly ColorRgba Rare = RarityPalette.Rare;
    public static readonly ColorRgba Epic = RarityPalette.Epic;
    public static readonly ColorRgba Legendary = RarityPalette.Legendary;

    /// <summary>Gets the border colour of a slot holding an item of <paramref name="rarity"/>.</summary>
    public static ColorRgba GetBorder(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Uncommon => Uncommon,
        ItemRarity.Rare => Rare,
        ItemRarity.Epic => Epic,
        ItemRarity.Legendary => Legendary,
        ItemRarity.Common or _ => UiPalette.BorderSubtle,
    };

    /// <summary>Gets the tooltip title colour of an item of <paramref name="rarity"/>.</summary>
    public static ColorRgba GetTitle(ItemRarity rarity) =>
        rarity == ItemRarity.Common ? UiPalette.TextPrimary : GetBorder(rarity);

    /// <summary>Gets the rarity of <paramref name="itemId"/>, or common when the catalog does not know it.</summary>
    public static ItemRarity GetRarity(ItemRules rules, uint itemId) =>
        rules.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) ? entry.Rarity : ItemRarity.Common;

    /// <summary>Gets the localized display name of <paramref name="rarity"/>.</summary>
    public static string GetName(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Uncommon => GameText.Get("tooltip.rarity.uncommon"),
        ItemRarity.Rare => GameText.Get("tooltip.rarity.rare"),
        ItemRarity.Epic => GameText.Get("tooltip.rarity.epic"),
        ItemRarity.Legendary => GameText.Get("tooltip.rarity.legendary"),
        ItemRarity.Common or _ => GameText.Get("tooltip.rarity.common"),
    };
}
