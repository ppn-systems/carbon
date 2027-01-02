// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Crafting.Forge;

/// <summary>
/// The rectangles of the forge window that its tabs share: the tabs under the header, the grid of pieces on the left and
/// the work card on the right with its stage, its notes beside the stage and the one action button.
/// </summary>
internal static class ForgeAnvilLayout
{
    internal const float PanelW = 720f;
    internal const float PanelH = 520f;
    internal const int TabCount = 4;
    internal const int GearColumns = 4;
    internal const int GearRows = 8;

    /// <summary>Upgrade materials the enhance tab has rows for.</summary>
    internal const int MaxMaterialRows = 3;

    /// <summary>Left edge and width of what the work card holds.</summary>
    internal const float ColumnX = WorkCardX + UiMetrics.CardInset;
    internal const float ColumnW = WorkCardW - (UiMetrics.CardInset * 2f);

    /// <summary>Left edge and width of the notes beside the stage.</summary>
    internal const float InfoX = ColumnX + StageW + UiMetrics.Space3;
    internal const float InfoWidth = ColumnX + ColumnW - InfoX;

    internal const float StageW = 240f;
    internal const float StageH = 210f;

    /// <summary>Where the part of a tab under its stage starts, from the window's top.</summary>
    internal const float UnderStageY = ContentTop + UiMetrics.Space2 + StageH + UiMetrics.Space2;

    private const float ContentTop = UiMetrics.WindowContentTop + UiTabStrip.Height + UiMetrics.Space2;
    private const float ContentHeight = PanelH - UiMetrics.WindowInset - ContentTop;
    private const float ListCardW = 208f;
    private const float WorkCardX = UiMetrics.WindowInset + ListCardW + UiMetrics.WindowCardGap;
    private const float WorkCardW = PanelW - UiMetrics.WindowInset - WorkCardX;
    private const float GearPitch = ItemCell.Medium + ItemCell.Gap;
    private const float GridInset = 6f;
    private const float ButtonW = 200f;
    private const float ButtonH = 32f;
    private const float PaidLine = 16f;

    internal static (float Ox, float Oy) ComputeOrigin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f));

    internal static RectangleF GetWindowRect(float ox, float oy) => new(ox, oy, PanelW, PanelH);

    internal static RectangleF GetCloseButtonRect(float ox, float oy) => UiWindowFrame.CloseRect(GetWindowRect(ox, oy));

    internal static RectangleF GetTabsRect(float ox, float oy) =>
        new(ox + UiMetrics.WindowInset, oy + UiMetrics.WindowContentTop, PanelW - (UiMetrics.WindowInset * 2f), UiTabStrip.Height);

    internal static RectangleF GetTabRect(float ox, float oy, int index) => UiTabStrip.TabRect(GetTabsRect(ox, oy), index, TabCount);

    internal static RectangleF GetListCardRect(float ox, float oy) => new(ox + UiMetrics.WindowInset, oy + ContentTop, ListCardW, ContentHeight);

    /// <summary>The one card of a tab that takes the whole window under the tabs.</summary>
    internal static RectangleF GetWideCardRect(float ox, float oy) =>
        new(ox + UiMetrics.WindowInset, oy + ContentTop, PanelW - (UiMetrics.WindowInset * 2f), ContentHeight);

    /// <summary>The grid of cells, whole rows only.</summary>
    internal static RectangleF GetGridRect(float ox, float oy)
    {
        RectangleF card = GetListCardRect(ox, oy);
        return new RectangleF(
            card.X + GridInset,
            card.Y + UiMetrics.Space2,
            (GearColumns * GearPitch) - ItemCell.Gap,
            (GearRows * GearPitch) - ItemCell.Gap);
    }

    /// <summary>The cell <paramref name="index"/> of the grid, counting the shown ones from the top left.</summary>
    internal static RectangleF GetGearCellRect(float ox, float oy, int index)
    {
        RectangleF grid = GetGridRect(ox, oy);
        return new RectangleF(
            grid.X + (index % GearColumns * GearPitch), grid.Y + (index / GearColumns * GearPitch), ItemCell.Medium, ItemCell.Medium);
    }

    internal static RectangleF GetScrollTrackRect(float ox, float oy)
    {
        RectangleF grid = GetGridRect(ox, oy);
        return new RectangleF(grid.Right + UiMetrics.Space1, grid.Y, UiScrollBar.Width, grid.Height);
    }

    /// <summary>The line under the grid that says how many items it holds.</summary>
    internal static RectangleF GetListCountRect(float ox, float oy)
    {
        RectangleF card = GetListCardRect(ox, oy);
        float top = GetGridRect(ox, oy).Bottom;
        return new RectangleF(card.X, top, card.Width, card.Bottom - top);
    }

    internal static RectangleF GetDetailCardRect(float ox, float oy) => new(ox + WorkCardX, oy + ContentTop, WorkCardW, ContentHeight);

    internal static RectangleF GetStageRect(float ox, float oy) => new(ox + ColumnX, oy + ContentTop + UiMetrics.Space2, StageW, StageH);

    /// <summary>The notes beside the stage, from <paramref name="top"/> units under its top.</summary>
    internal static RectangleF GetNoteRect(float ox, float oy, float top, float height) =>
        new(ox + InfoX, GetStageRect(ox, oy).Y + top, InfoWidth, height);

    /// <summary>The one action button of whichever tab is shown.</summary>
    internal static RectangleF GetForgeButtonRect(float ox, float oy)
    {
        RectangleF card = GetDetailCardRect(ox, oy);
        return new RectangleF(card.Right - UiMetrics.CardInset - ButtonW, card.Bottom - UiMetrics.Space2 - ButtonH, ButtonW, ButtonH);
    }

    /// <summary>The button of a series of attempts, raised to leave the line under it (ADR-197).</summary>
    internal static RectangleF GetSeriesButtonRect(float ox, float oy)
    {
        RectangleF button = GetForgeButtonRect(ox, oy);
        return new RectangleF(button.X, button.Y - PaidLine, button.Width, button.Height);
    }

    /// <summary>Chip <paramref name="index"/> of how many attempts a press asks for: they fill the room beside the button.</summary>
    internal static RectangleF GetAttemptRect(float ox, float oy, int index)
    {
        RectangleF button = GetSeriesButtonRect(ox, oy);
        float room = button.X - UiMetrics.Space2 - (ox + ColumnX);
        float width = (room - ((AttemptChoice.Counts.Length - 1) * UiMetrics.Space1)) / AttemptChoice.Counts.Length;
        return new RectangleF(MathF.Floor(ox + ColumnX + (index * (width + UiMetrics.Space1))), button.Y, MathF.Floor(width), button.Height);
    }

    /// <summary>The line under the series button and the chips: how many attempts are paid for, or why none.</summary>
    internal static RectangleF GetPaidRect(float ox, float oy) =>
        new(ox + ColumnX, GetSeriesButtonRect(ox, oy).Bottom + 2f, ColumnW, PaidLine);

    /// <summary>Where a disabled button says why, beside it.</summary>
    internal static RectangleF GetReasonRect(float ox, float oy)
    {
        RectangleF button = GetForgeButtonRect(ox, oy);
        return new RectangleF(ox + ColumnX, button.Y, button.X - UiMetrics.Space2 - (ox + ColumnX), button.Height);
    }

    internal static Vector2 Center(in RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}
