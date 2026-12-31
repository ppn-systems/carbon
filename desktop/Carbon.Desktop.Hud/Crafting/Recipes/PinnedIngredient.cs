// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>
/// One cell of a pinned recipe: the icon's item, what the player has and needs of it, and its name. The cell that stands for
/// the ingredients past the last one has item 0, their number as its count and a line for each as its name. A count too long
/// for its cell is stacked: what the player has, and under it "/need".
/// </summary>
internal readonly record struct PinnedIngredient(uint ItemId, string Count, string Under, string Name, bool Met)
{
    /// <summary>The longest count written on one line.</summary>
    internal const int OneLine = 5;
}
