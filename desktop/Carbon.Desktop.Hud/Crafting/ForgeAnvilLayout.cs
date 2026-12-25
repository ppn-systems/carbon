// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>
/// The rectangles of the forge window that its tabs share: the tabs under the header, the gear list on the left and the
/// work card on the right with its stage, its notes beside the stage and the one action button.
/// </summary>
internal static class ForgeAnvilLayout
{
    internal const float PanelW = 720f;
    internal const float PanelH = 520f;
    internal const int MaxVisibleGearRows = 7;
    internal const int TabCount = 3;

    /// <summary>Upgrade materials the enhance tab has rows for.</summary>
    internal const int MaxMaterialRows = 3;

    /// <summary>Left edge and width of what the work card holds.</summary>
    internal const float ColumnX = WorkCardX + UiMetrics.CardInset;
    internal const float ColumnW = WorkCardW - (UiMetrics.CardInset * 2f);

    /// <summary>Left edge and width of the notes beside the stage.</summary>
    internal const float InfoX = ColumnX + StageW + UiMetrics.Space3;
    internal const float InfoWidth = ColumnX + ColumnW - InfoX;

    private const float ContentTop = UiMetrics.WindowContentTop + UiTabStrip.Height + UiMetrics.Space2;
    private const float ContentHeight = PanelH - UiMetrics.WindowInset - ContentTop;
    private const float ListCardW = 300f;
    private const float WorkCardX = UiMetrics.WindowInset + ListCardW + UiMetrics.WindowCardGap;
    private const float WorkCardW = PanelW - UiMetrics.WindowInset - WorkCardX;
    private const float StageW = 160f;
    private const float StageH = 140f;
    private const float ButtonW = 200f;
    private const float ButtonH = 32f;

    internal static (float Ox, float Oy) ComputeOrigin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f));

    internal static RectangleF GetWindowRect(float ox, float oy) => new(ox, oy, PanelW, PanelH);

    internal static RectangleF GetCloseButtonRect(float ox, float oy) => UiWindowFrame.CloseRect(GetWindowRect(ox, oy));

    internal static RectangleF GetTabsRect(float ox, float oy) =>
        new(ox + UiMetrics.WindowInset, oy + UiMetrics.WindowContentTop, PanelW - (UiMetrics.WindowInset * 2f), UiTabStrip.Height);

    internal static RectangleF GetTabRect(float ox, float oy, int index) => UiTabStrip.TabRect(GetTabsRect(ox, oy), index, TabCount);

    internal static RectangleF GetListCardRect(float ox, float oy) => new(ox + UiMetrics.WindowInset, oy + ContentTop, ListCardW, ContentHeight);

    internal static RectangleF GetListBounds(float ox, float oy)
    {
        RectangleF card = GetListCardRect(ox, oy);
        return new RectangleF(
            card.X + UiMetrics.Space1,
            card.Y + UiMetrics.Space2,
            card.Width - UiScrollBar.Width - (UiMetrics.Space1 * 3f),
            ((MaxVisibleGearRows - 1) * ItemRow.Pitch) + ItemRow.Height);
    }

    internal static RectangleF GetScrollTrackRect(float ox, float oy)
    {
        RectangleF bounds = GetListBounds(ox, oy);
        return new RectangleF(bounds.Right + UiMetrics.Space1, bounds.Y, UiScrollBar.Width, bounds.Height);
    }

    internal static RectangleF GetGearRowRect(float ox, float oy, int shownIndex)
    {
        RectangleF bounds = GetListBounds(ox, oy);
        return new RectangleF(bounds.X, bounds.Y + (shownIndex * ItemRow.Pitch), bounds.Width, ItemRow.Height);
    }

    /// <summary>The line under the list that says how many items it holds.</summary>
    internal static RectangleF GetListCountRect(float ox, float oy)
    {
        RectangleF card = GetListCardRect(ox, oy);
        float top = GetListBounds(ox, oy).Bottom;
        return new RectangleF(card.X, top, card.Width, card.Bottom - top);
    }

    internal static RectangleF GetDetailCardRect(float ox, float oy) => new(ox + WorkCardX, oy + ContentTop, WorkCardW, ContentHeight);

    internal static RectangleF GetStageRect(float ox, float oy) => new(ox + ColumnX, oy + ContentTop + UiMetrics.Space2, StageW, StageH);

    /// <summary>The one action button of whichever tab is shown.</summary>
    internal static RectangleF GetForgeButtonRect(float ox, float oy)
    {
        RectangleF card = GetDetailCardRect(ox, oy);
        return new RectangleF(card.Right - UiMetrics.CardInset - ButtonW, card.Bottom - UiMetrics.Space2 - ButtonH, ButtonW, ButtonH);
    }

    /// <summary>Where a disabled button says why, beside it.</summary>
    internal static RectangleF GetReasonRect(float ox, float oy)
    {
        RectangleF button = GetForgeButtonRect(ox, oy);
        return new RectangleF(ox + ColumnX, button.Y, button.X - UiMetrics.Space2 - (ox + ColumnX), button.Height);
    }

    internal static Vector2 Center(in RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}
