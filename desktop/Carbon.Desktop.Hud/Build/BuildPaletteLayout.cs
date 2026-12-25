// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Build;

/// <summary>
/// Pure geometry of the docked build palette (<c>[B]</c>, ADR-046): category tabs and close cross, one row of pieces or
/// orders, the strip about the chosen piece, and the controls under it.
/// </summary>
internal static class BuildPaletteLayout
{
    internal const float PanelWidth = 680f;
    internal const float PanelHeight = 228f;
    internal const float BottomOffsetFromViewport = 14f;
    internal const float CloseButtonSize = 26f;

    internal const float CardWidth = 77f;
    internal const float CardHeight = 96f;
    internal const float CardGap = 6f;

    private const float Inset = 10f;
    private const float CardsTop = 42f;
    private const float InspectorTop = 146f;
    private const float InspectorHeight = 40f;
    private const float ControlsTop = 194f;
    private const float BrushWidth = 70f;
    private const float PagerWidth = 120f;
    private const float TurnWidth = 130f;

    /// <summary>Gets the distance from the bottom of the canvas to the top edge of the docked palette.</summary>
    internal static float DockedTopFromBottom => BottomOffsetFromViewport + PanelHeight;

    internal static RectangleF ComputePanelBounds(int viewportWidth, int viewportHeight)
    {
        float width = MathF.Min(PanelWidth, MathF.Max(320f, viewportWidth - 24f));
        float x = MathF.Floor((viewportWidth - width) * 0.5f);
        float y = MathF.Max(8f, viewportHeight - BottomOffsetFromViewport - PanelHeight);
        return new RectangleF(x, y, width, PanelHeight);
    }

    internal static RectangleF GetCloseRect(in RectangleF panel) =>
        new(panel.Right - CloseButtonSize - 8f, panel.Y + 7f, CloseButtonSize, CloseButtonSize);

    internal static RectangleF GetTabsRect(in RectangleF panel) =>
        new(panel.X + Inset, panel.Y + 6f, panel.Width - (Inset * 2f) - CloseButtonSize - 4f, UiTabStrip.Height);

    internal static RectangleF GetCardRect(in RectangleF panel, int index) =>
        new(panel.X + Inset + (index * (CardWidth + CardGap)), panel.Y + CardsTop, CardWidth, CardHeight);

    /// <summary>Gets how many cards stand side by side in <paramref name="panel"/>.</summary>
    internal static int CardsPerPage(in RectangleF panel) =>
        Math.Max(1, (int)((panel.Width - (Inset * 2f) + CardGap) / (CardWidth + CardGap)));

    internal static RectangleF GetOrderRect(in RectangleF panel, int index, int count)
    {
        float width = MathF.Floor((panel.Width - (Inset * 2f) - ((count - 1) * CardGap)) / count);
        return new RectangleF(panel.X + Inset + (index * (width + CardGap)), panel.Y + CardsTop, width, CardHeight);
    }

    internal static RectangleF GetInspectorRect(in RectangleF panel) =>
        new(panel.X + Inset, panel.Y + InspectorTop, panel.Width - (Inset * 2f), InspectorHeight);

    internal static RectangleF GetDrawModeRect(in RectangleF panel, int index) =>
        new(panel.X + Inset + (index * (BrushWidth + UiMetrics.Space1)), panel.Y + ControlsTop, BrushWidth, UiChip.Height);

    internal static RectangleF GetPagerRect(in RectangleF panel) =>
        new(GetDrawModeRect(in panel, 4).X + UiMetrics.Space3, panel.Y + ControlsTop - 1f, PagerWidth, UiPager.Height);

    internal static RectangleF GetRotateRect(in RectangleF panel) =>
        new(panel.Right - TurnWidth - Inset, panel.Y + ControlsTop, TurnWidth, UiChip.Height);
}
