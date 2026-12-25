// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The rectangles of the enchant tab under its stage: the lines of the item and the scrolls.</summary>
internal static class EnchantingLayout
{
    /// <summary>Number of scroll choices.</summary>
    internal const int ChoiceCount = 5;

    private const float LineY = 242f;
    private const float LineHeight = 36f;
    private const float LinePitch = 38f;
    private const float ChoiceY = 402f;

    /// <summary>Gets line row <paramref name="index"/>.</summary>
    internal static RectangleF LineRect(float ox, float oy, int index) =>
        new(ox + ForgeAnvilLayout.ColumnX, oy + LineY + (index * LinePitch), ForgeAnvilLayout.ColumnW, LineHeight);

    /// <summary>Gets scroll choice cell <paramref name="index"/>.</summary>
    internal static RectangleF ChoiceRect(float ox, float oy, int index) =>
        new(ox + ForgeAnvilLayout.ColumnX + (index * (ItemCell.Medium + UiMetrics.Space2)), oy + ChoiceY, ItemCell.Medium, ItemCell.Medium);
}
