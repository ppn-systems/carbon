// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Festivals;

/// <summary>Where the parts of the festival shop window are.</summary>
internal static class FestivalWindowLayout
{
    public const int MaxRows = 6;
    public const float PanelW = 480f;
    public const float PanelH = 440f;

    private const float Margin = 20f;
    private const float RowY = 86f;
    private const float RowH = 50f;
    private const float BuyW = 104f;

    public static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - PanelH) * 0.5f), PanelW, PanelH);

    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    public static RectangleF Row(in RectangleF panel, int index) =>
        new(panel.X + Margin, panel.Y + RowY + (index * RowH), PanelW - (Margin * 2f), RowH - 6f);

    public static RectangleF Buy(in RectangleF row) => new(row.X + row.Width - BuyW - 6f, row.Y + 6f, BuyW, row.Height - 12f);

    public static RectangleF Footer(in RectangleF panel) => new(panel.X + Margin, panel.Y + PanelH - 34f, PanelW - (Margin * 2f), 24f);

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);
}
