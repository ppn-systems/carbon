// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Travel;

/// <summary>Where the parts of the waystone window are (ADR-126).</summary>
internal static class WaystoneWindowLayout
{
    public const float PanelW = 560f;
    public const float PanelH = 500f;

    /// <summary>Destinations on one page.</summary>
    public const int Rows = 8;

    private const float Margin = 20f;
    private const float RowH = 38f;
    private const float ButtonH = 34f;
    private const float PageW = 96f;
    private const float RenameW = 140f;

    public static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - PanelH) * 0.5f), PanelW, PanelH);

    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    public static RectangleF Row(in RectangleF panel, int index) =>
        new(panel.X + Margin, panel.Y + 52f + (index * RowH), PanelW - (Margin * 2f), RowH - 4f);

    public static RectangleF Previous(in RectangleF panel) => new(panel.X + Margin, panel.Y + 362f, PageW, ButtonH);

    public static RectangleF Next(in RectangleF panel) => new(panel.X + PanelW - Margin - PageW, panel.Y + 362f, PageW, ButtonH);

    public static RectangleF PageText(in RectangleF panel) =>
        new(panel.X + Margin + PageW, panel.Y + 362f, PanelW - ((Margin + PageW) * 2f), ButtonH);

    public static RectangleF NameField(in RectangleF panel) =>
        new(panel.X + Margin, panel.Y + 414f, PanelW - (Margin * 2f) - RenameW - 12f, ButtonH);

    public static RectangleF Rename(in RectangleF panel) => new(panel.X + PanelW - Margin - RenameW, panel.Y + 414f, RenameW, ButtonH);

    public static RectangleF Status(in RectangleF panel) => new(panel.X + Margin, panel.Y + PanelH - 34f, PanelW - (Margin * 2f), 24f);

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);
}
