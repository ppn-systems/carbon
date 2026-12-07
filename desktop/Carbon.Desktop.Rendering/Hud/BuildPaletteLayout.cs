// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Hud;

/// <summary>
/// Pure geometry for the docked Architect Build Palette (<c>[B]</c>, ADR-046): top category tabs + close button,
/// spacious labeled blueprint cards, live material/footprint inspector strip, draw-mode toggles, and rotate button.
/// </summary>
internal static class BuildPaletteLayout
{
    internal const float PanelWidth = 680f;
    internal const float PanelHeight = 204f;
    internal const float BottomOffsetFromViewport = 14f;
    internal const float TabHeight = 30f;
    internal const float CloseButtonSize = 26f;
    internal const int CategoryTabCount = 7;

    internal const float CardWidth = 75f;
    internal const float CardHeight = 82f;
    internal const float CardGap = 8f;
    internal const float ItemsTopOffset = 44f;

    internal const float InspectorTopOffset = 132f;
    internal const float InspectorHeight = 24f;

    internal const float ControlBarHeight = 28f;
    internal const float DrawModeButtonWidth = 84f;
    internal const float RotateButtonWidth = 148f;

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
        new(panel.Right - CloseButtonSize - 8f, panel.Y + 8f, CloseButtonSize, CloseButtonSize);

    internal static RectangleF GetTabRect(in RectangleF panel, int index)
    {
        float avail = panel.Width - CloseButtonSize - 24f;
        float w = MathF.Floor((avail - ((CategoryTabCount - 1) * 5f)) / CategoryTabCount);
        return new RectangleF(panel.X + 10f + (index * (w + 5f)), panel.Y + 8f, w, TabHeight);
    }

    internal static RectangleF GetCardRect(in RectangleF panel, int index) =>
        new(panel.X + 10f + (index * (CardWidth + CardGap)), panel.Y + ItemsTopOffset, CardWidth, CardHeight);

    internal static bool FitsInPanel(in RectangleF panel, in RectangleF card) =>
        card.Right <= panel.Right - 8f;

    internal static RectangleF GetOrderRect(in RectangleF panel, int index, int count)
    {
        float w = MathF.Floor((panel.Width - 20f - ((count - 1) * 8f)) / count);
        return new RectangleF(panel.X + 10f + (index * (w + 8f)), panel.Y + ItemsTopOffset + 12f, w, 58f);
    }

    internal static RectangleF GetInspectorRect(in RectangleF panel) =>
        new(panel.X + 10f, panel.Y + InspectorTopOffset, panel.Width - 20f, InspectorHeight);

    internal static RectangleF GetDrawModeRect(in RectangleF panel, int index) =>
        new(panel.X + 10f + (index * (DrawModeButtonWidth + 6f)), panel.Bottom - ControlBarHeight - 8f, DrawModeButtonWidth, ControlBarHeight);

    internal static RectangleF GetRotateRect(in RectangleF panel) =>
        new(panel.Right - RotateButtonWidth - 10f, panel.Bottom - ControlBarHeight - 8f, RotateButtonWidth, ControlBarHeight);
}
