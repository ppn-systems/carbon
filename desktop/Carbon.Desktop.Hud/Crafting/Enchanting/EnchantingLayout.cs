// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using static Carbon.Desktop.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting.Enchanting;

/// <summary>The rectangles of the enchant tab: the scrolls at the foot of the notes and, under the stage, the item's lines.</summary>
internal static class EnchantingLayout
{
    /// <summary>Number of scroll choices.</summary>
    internal const int ChoiceCount = 5;

    private const float ChoiceTop = StageH - ItemCell.Small;
    private const float LineHeight = 34f;
    private const float LinePitch = 36f;

    /// <summary>Gets line row <paramref name="index"/>.</summary>
    internal static RectangleF LineRect(float ox, float oy, int index) =>
        new(ox + ColumnX, oy + UnderStageY + UiMetrics.Space2 + (index * LinePitch), ColumnW, LineHeight);

    /// <summary>Gets scroll choice cell <paramref name="index"/>.</summary>
    internal static RectangleF ChoiceRect(float ox, float oy, int index) =>
        new(ox + InfoX + (index * (ItemCell.Small + ItemCell.Gap)), GetStageRect(ox, oy).Y + ChoiceTop, ItemCell.Small, ItemCell.Small);
}
