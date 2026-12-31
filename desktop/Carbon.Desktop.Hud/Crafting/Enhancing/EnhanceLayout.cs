// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using static Carbon.Desktop.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting.Enhancing;

/// <summary>The rectangles of the enhance tab: the notes beside the stage and, under it, the odds, materials and scrolls.</summary>
internal static class EnhanceLayout
{
    /// <summary>Height of one line of the outcomes that are not the success.</summary>
    internal const float OutcomePitch = 18f;

    /// <summary>Where the notes' first outcome line starts, from the stage's top.</summary>
    internal const float OutcomesTop = 144f;

    private const float MaterialTop = UiGauge.Thick + UiMetrics.Space2;
    private const float ProtectionTop = MaterialTop + (MaxMaterialRows * ItemCells.ItemRow.CompactPitch) + UiMetrics.Space2;

    /// <summary>The one bar of the odds over the whole width of the work card.</summary>
    internal static RectangleF GetOddsBarRect(float ox, float oy) => new(ox + ColumnX, oy + UnderStageY, ColumnW, UiGauge.Thick);

    internal static RectangleF GetMaterialRect(float ox, float oy, int index) =>
        new(ox + ColumnX, oy + UnderStageY + MaterialTop + (index * ItemCells.ItemRow.CompactPitch), ColumnW, ItemCells.ItemRow.CompactHeight);

    /// <summary>Protection chip <paramref name="index"/> (<c>-1</c> = no scroll) of <paramref name="count"/> scrolls.</summary>
    internal static RectangleF GetProtectionRect(float ox, float oy, int index, int count)
    {
        float width = (ColumnW - (count * UiMetrics.Space2)) / (count + 1);
        return new RectangleF(ox + ColumnX + ((index + 1) * (width + UiMetrics.Space2)), oy + UnderStageY + ProtectionTop, width, UiChip.Height);
    }
}
