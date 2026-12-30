// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using static Carbon.Desktop.Hud.Crafting.Forge.ForgeAnvilLayout;

namespace Carbon.Desktop.Hud.Crafting.Drilling;

/// <summary>The rectangles of drilling under the gem tab's stage: the socket and its chance, the bar, the bit and a hint.</summary>
internal static class DrillLayout
{
    /// <summary>Where what the last press did starts, from the stage's top, beside it.</summary>
    internal const float ToldTop = 162f;

    internal const float ToldHeight = 22f;

    private const float TitleHeight = 24f;
    private const float BarTop = TitleHeight + UiMetrics.Space1;
    private const float BitTop = BarTop + UiGauge.Thick + UiMetrics.Space3;
    private const float HintTop = BitTop + ItemRow.CompactHeight + UiMetrics.Space3;

    internal static RectangleF TitleRect(float ox, float oy) => new(ox + ColumnX, oy + UnderStageY, ColumnW, TitleHeight);

    internal static RectangleF ChanceBarRect(float ox, float oy) => new(ox + ColumnX, oy + UnderStageY + BarTop, ColumnW, UiGauge.Thick);

    internal static RectangleF BitRect(float ox, float oy) => new(ox + ColumnX, oy + UnderStageY + BitTop, ColumnW, ItemRow.CompactHeight);

    internal static RectangleF HintRect(float ox, float oy) => new(ox + ColumnX, oy + UnderStageY + HintTop, ColumnW, 20f);
}
