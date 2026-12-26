// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>Rarity colours for slot borders and tooltip titles (common keeps the neutral UI border).</summary>
internal static class ItemRarityColors
{
    /// <summary>Gets the border colour of a slot holding an item of <paramref name="rarity"/>.</summary>
    public static ColorRgba GetBorder(ItemRarity rarity) =>
        rarity == ItemRarity.Common ? UiPalette.BorderSubtle : RarityPalette.Of(rarity);

    /// <summary>Gets the tooltip title colour of an item of <paramref name="rarity"/>.</summary>
    public static ColorRgba GetTitle(ItemRarity rarity) =>
        rarity == ItemRarity.Common ? UiPalette.TextPrimary : GetBorder(rarity);
}
