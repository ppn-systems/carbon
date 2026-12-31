// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Activities.Festivals;

/// <summary>Where the parts of the festival shop window are.</summary>
internal static class FestivalWindowLayout
{
    public const int MaxRows = 6;
    public const float PanelW = 480f;

    private const float RowY = 92f;
    private const float FooterH = 18f;
    private const float BuyW = 96f;
    private const float BuyH = 32f;
    private const float InnerW = PanelW - (2f * UiMetrics.WindowInset);

    /// <summary>The window, as tall as the <paramref name="rows"/> goods it lists.</summary>
    public static RectangleF Panel(int viewportWidth, int viewportHeight, int rows)
    {
        float height = RowY + (Math.Clamp(rows, 1, MaxRows) * ItemRow.Pitch) + UiMetrics.Space2 + FooterH + UiMetrics.WindowInset;
        return new RectangleF(
            MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - height) * 0.5f), PanelW, height);
    }

    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    public static RectangleF Row(in RectangleF panel, int index) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + RowY + (index * ItemRow.Pitch), InnerW, ItemRow.Height);

    public static RectangleF Buy(in RectangleF row) =>
        new(row.Right - BuyW - 6f, row.Y + ((row.Height - BuyH) * 0.5f), BuyW, BuyH);

    public static RectangleF Footer(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset, panel.Bottom - UiMetrics.WindowInset - FooterH, InnerW, FooterH);
}
