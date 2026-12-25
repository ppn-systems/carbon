// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>The one colour of each item rarity above common, in the world and in the windows (docs/art/look.md rule 5).</summary>
public static class RarityPalette
{
    /// <summary>Uncommon: green.</summary>
    public static readonly ColorRgba Uncommon = new(92, 184, 104, 255);

    /// <summary>Rare: blue.</summary>
    public static readonly ColorRgba Rare = new(76, 146, 230, 255);

    /// <summary>Epic: violet.</summary>
    public static readonly ColorRgba Epic = new(176, 104, 226, 255);

    /// <summary>Legendary: amber.</summary>
    public static readonly ColorRgba Legendary = new(238, 160, 52, 255);

    /// <summary>The colour of <paramref name="rarity"/>; common has none.</summary>
    public static ColorRgba Of(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Uncommon => Uncommon,
        ItemRarity.Rare => Rare,
        ItemRarity.Epic => Epic,
        ItemRarity.Legendary => Legendary,
        ItemRarity.Common or _ => default,
    };
}
