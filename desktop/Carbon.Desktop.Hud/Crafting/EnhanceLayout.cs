// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The rectangles of the enhance tab under its stage: the odds, the materials, the protection scrolls and the fee.</summary>
internal static class EnhanceLayout
{
    private const float OddsY = 242f;
    private const float MaterialY = 290f;
    private const float ProtectionY = 380f;

    internal static RectangleF GetOddsBarRect(float ox, float oy) =>
        new(ox + ForgeAnvilLayout.ColumnX, oy + OddsY, ForgeAnvilLayout.ColumnW, UiGauge.Thick);

    /// <summary>The words under the odds bar of outcome <paramref name="index"/> of four.</summary>
    internal static RectangleF GetOddsLabelRect(float ox, float oy, int index)
    {
        float width = ForgeAnvilLayout.ColumnW / 4f;
        return new RectangleF(ox + ForgeAnvilLayout.ColumnX + (index * width), oy + OddsY + UiGauge.Thick + UiMetrics.Space1, width, 30f);
    }

    internal static RectangleF GetMaterialRect(float ox, float oy, int index) =>
        new(ox + ForgeAnvilLayout.ColumnX, oy + MaterialY + (index * ItemCells.ItemRow.CompactPitch), ForgeAnvilLayout.ColumnW, ItemCells.ItemRow.CompactHeight);

    /// <summary>Protection chip <paramref name="index"/> (<c>-1</c> = no scroll) of <paramref name="count"/> scrolls.</summary>
    internal static RectangleF GetProtectionRect(float ox, float oy, int index, int count)
    {
        float width = (ForgeAnvilLayout.ColumnW - (count * UiMetrics.Space2)) / (count + 1);
        return new RectangleF(ox + ForgeAnvilLayout.ColumnX + ((index + 1) * (width + UiMetrics.Space2)), oy + ProtectionY, width, UiChip.Height);
    }

    internal static RectangleF GetFeeRect(float ox, float oy)
    {
        RectangleF button = ForgeAnvilLayout.GetForgeButtonRect(ox, oy);
        return new RectangleF(button.X, button.Y - 24f, button.Width, 20f);
    }
}
