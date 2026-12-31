// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Repair;

/// <summary>Fixed layout of the repair window (<see cref="RepairModalWidget"/>), shared by drawing and hit testing.</summary>
internal static class RepairLayout
{
    internal const float PanelW = 720f;
    internal const float PanelH = 480f;
    internal const int MaxRows = 7;

    private const float ColumnX = 336f;
    private const float ColumnW = 356f;
    private const float InfoX = 508f;
    private const float InfoW = 184f;
    private const float RowsHeight = ((MaxRows - 1) * ItemRow.Pitch) + ItemRow.Height;
    private const float ButtonY = 420f;

    internal static (float Ox, float Oy) Origin(int viewportWidth, int viewportHeight) =>
        (MathF.Floor((viewportWidth - PanelW) * 0.5f), MathF.Floor((viewportHeight - PanelH) * 0.5f));

    internal static RectangleF Window(float ox, float oy) => new(ox, oy, PanelW, PanelH);

    internal static RectangleF CloseRect(float ox, float oy) => UiWindowFrame.CloseRect(Window(ox, oy));

    internal static RectangleF ListCard(float ox, float oy) => new(ox + 16f, oy + 46f, 300f, 418f);

    internal static RectangleF DetailCard(float ox, float oy) => new(ox + 324f, oy + 46f, 380f, 418f);

    internal static RectangleF ListBounds(float ox, float oy) =>
        new(ox + 24f, oy + 54f, 300f - 16f - UiScrollBar.Width - UiMetrics.Space1, RowsHeight);

    internal static RectangleF ScrollTrack(float ox, float oy)
    {
        RectangleF rows = ListBounds(ox, oy);
        return new RectangleF(rows.Right + UiMetrics.Space1, rows.Y, UiScrollBar.Width, rows.Height);
    }

    internal static RectangleF ItemRowRect(float ox, float oy, int index)
    {
        RectangleF rows = ListBounds(ox, oy);
        return new RectangleF(rows.X, rows.Y + (index * ItemRow.Pitch), rows.Width, ItemRow.Height);
    }

    /// <summary>The wear gauge at the right of a row.</summary>
    internal static RectangleF RowGauge(in RectangleF row) => new(row.Right - 72f, row.Y + 20f, 64f, UiGauge.Thin);

    internal static RectangleF ListCount(float ox, float oy) => new(ox + 16f, oy + 390f, 300f, 20f);

    internal static RectangleF Venue(float ox, float oy) => new(ox + 24f, oy + 418f, 284f, 36f);

    internal static RectangleF StageRect(float ox, float oy) => new(ox + ColumnX, oy + 54f, 160f, 140f);

    internal static RectangleF NameRect(float ox, float oy) => new(ox + InfoX, oy + 54f, InfoW, 40f);

    internal static RectangleF DurabilityText(float ox, float oy) => new(ox + InfoX, oy + 102f, InfoW, 20f);

    internal static RectangleF RestoresText(float ox, float oy) => new(ox + InfoX, oy + 126f, InfoW, 40f);

    internal static RectangleF DurabilityBar(float ox, float oy) => new(ox + ColumnX, oy + 204f, ColumnW, UiGauge.Thick);

    internal static RectangleF RequirementsTitle(float ox, float oy) => new(ox + ColumnX, oy + 222f, ColumnW, 18f);

    internal static RectangleF Requirement(float ox, float oy, int index) =>
        new(ox + ColumnX, oy + 244f + (index * ItemRow.CompactPitch), ColumnW, ItemRow.CompactHeight);

    internal static RectangleF Reason(float ox, float oy) => new(ox + ColumnX, oy + 402f, ColumnW, 16f);

    internal static RectangleF PartialButtonRect(float ox, float oy) => new(ox + ColumnX, oy + ButtonY, 176f, 32f);

    internal static RectangleF FullButtonRect(float ox, float oy) => new(ox + ColumnX + ColumnW - 168f, oy + ButtonY, 168f, 32f);
}
