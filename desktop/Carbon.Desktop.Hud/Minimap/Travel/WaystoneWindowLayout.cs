// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.Travel;

/// <summary>Where the parts of the waystone window are (ADR-126).</summary>
internal static class WaystoneWindowLayout
{
    public const float PanelW = 560f;
    public const float PanelH = 468f;

    /// <summary>Destinations on one page.</summary>
    public const int Rows = 8;

    /// <summary>Where the words of a row begin, after its sign.</summary>
    public const float TextLeft = 36f;

    private const float SignLeft = 8f;
    private const float SignSide = 20f;
    private const float RowH = 36f;
    private const float RowPitch = 40f;
    private const float RenameW = 120f;
    private const float PageRow = 370f;
    private const float NameRow = 408f;

    public static RectangleF Panel(int viewportWidth, int viewportHeight) =>
        new(MathF.Round((viewportWidth - PanelW) * 0.5f), MathF.Round((viewportHeight - PanelH) * 0.5f), PanelW, PanelH);

    public static RectangleF Close(in RectangleF panel) => UiWindowFrame.CloseRect(in panel);

    public static RectangleF Row(in RectangleF panel, int index) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + UiMetrics.WindowContentTop + (index * RowPitch), PanelW - (UiMetrics.WindowInset * 2f), RowH);

    /// <summary>The middle of the sign column of <paramref name="row"/>, a square before its words.</summary>
    public static Vector2 SignCenter(in RectangleF row) => new(row.X + SignLeft + (SignSide * 0.5f), row.Y + (row.Height * 0.5f));

    /// <summary>The line of the pager: an arrow at each end and the page between them.</summary>
    public static RectangleF Pager(in RectangleF panel) => new(panel.X + ((PanelW - 180f) * 0.5f), panel.Y + PageRow, 180f, UiPager.Height);

    public static RectangleF NameField(in RectangleF panel) =>
        new(panel.X + UiMetrics.WindowInset, panel.Y + NameRow, PanelW - (UiMetrics.WindowInset * 2f) - RenameW - UiMetrics.Space2, UiTextField.Height);

    public static RectangleF Rename(in RectangleF panel) =>
        new(panel.Right - UiMetrics.WindowInset - RenameW, panel.Y + NameRow, RenameW, UiTextField.Height);

    public static RectangleF Status(in RectangleF panel) => new(panel.X + UiMetrics.WindowInset, panel.Y + PanelH - 26f, PanelW - (UiMetrics.WindowInset * 2f), 18f);

    public static bool Contains(Vector2 mouse, int viewportWidth, int viewportHeight) => Panel(viewportWidth, viewportHeight).Contains(mouse);
}
