// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.StatusEffects;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Screen rectangles of the right-hand HUD column, shared by drawing, hit testing and the widgets that stack under it.
/// From the top-right corner: the minimap (when enabled), the day/night clock, the status-effect icon strip (one row per
/// <see cref="StatusEffectStripLayout.IconsPerRow"/> icons), then the column's cards and the toasts. The margins and the gap
/// it declares are those of the whole HUD (<see cref="HudBarLayout"/> reads them too).
/// </summary>
internal static class HudColumnLayout
{
    /// <summary>Distance from the right screen edge.</summary>
    internal const float EdgeMargin = 16f;

    /// <summary>Distance from the top screen edge to the first panel of the column.</summary>
    internal const float TopMargin = 8f;

    /// <summary>Height of one row of the status-effect icon strip.</summary>
    internal const float StatusRowHeight = 40f;

    /// <summary>Width of the clock and minimap column.</summary>
    internal const float ColumnWidth = 196f;

    /// <summary>Height of the clock panel.</summary>
    internal const float ClockHeight = 62f;

    /// <summary>Side of the square minimap viewport.</summary>
    internal const float MapSize = 180f;

    /// <summary>Inner padding of the square minimap frame.</summary>
    internal const float MapPadding = 8f;

    /// <summary>Footer strip below the map reserved for tile coordinates.</summary>
    internal const float MapFooterHeight = 12f;

    /// <summary>Vertical gap between stacked panels.</summary>
    internal const float Gap = 6f;

    /// <summary>
    /// Gets the minimap frame at the top-right corner. <paramref name="columnInset"/> pushes the whole minimap/clock column
    /// down to make room for a notice above it (the trade request notice, ADR-059); every column helper takes it.
    /// </summary>
    internal static RectangleF GetMinimapFrameRect(int viewportWidth, float columnInset = 0f) =>
        new(viewportWidth - EdgeMargin - ColumnWidth, TopMargin + columnInset, ColumnWidth, MapSize + (MapPadding * 2f) + MapFooterHeight);

    /// <summary>Gets the square map viewport inside <see cref="GetMinimapFrameRect"/>.</summary>
    internal static RectangleF GetMinimapMapRect(int viewportWidth, float columnInset = 0f)
    {
        RectangleF frame = GetMinimapFrameRect(viewportWidth, columnInset);
        return new RectangleF(frame.X + MathF.Floor((frame.Width - MapSize) * 0.5f), frame.Y + MapPadding, MapSize, MapSize);
    }

    /// <summary>Gets the day/night clock panel: under the minimap, or at the top-right corner when the minimap is hidden.</summary>
    internal static RectangleF GetClockRect(int viewportWidth, bool showMinimap, float columnInset = 0f)
    {
        float top = showMinimap ? GetMinimapFrameRect(viewportWidth, columnInset).Bottom + Gap : TopMargin + columnInset;
        return new RectangleF(viewportWidth - EdgeMargin - ColumnWidth, top, ColumnWidth, ClockHeight);
    }

    /// <summary>Gets the bottom of the minimap/clock column.</summary>
    internal static float GetColumnBottom(int viewportWidth, bool showMinimap, float columnInset = 0f) => GetClockRect(viewportWidth, showMinimap, columnInset).Bottom;

    /// <summary>
    /// Gets the status-effect icon strip under the column: right-aligned, no wider than the column, and
    /// <paramref name="rows"/> rows tall (zero rows when no effect is active).
    /// </summary>
    internal static RectangleF GetStatusStripRect(int viewportWidth, bool showMinimap, int rows, float columnInset = 0f)
    {
        float width = MathF.Min(ColumnWidth, MathF.Max(0f, viewportWidth - (EdgeMargin * 2f)));
        float top = GetColumnBottom(viewportWidth, showMinimap, columnInset) + Gap;
        return new RectangleF(viewportWidth - EdgeMargin - width, top, width, Math.Max(0, rows) * StatusRowHeight);
    }

    /// <summary>Gets the bottom of everything stacked at the top right: the column and, when it has rows, the status strip.</summary>
    internal static float GetStackBottom(int viewportWidth, bool showMinimap, int statusRows, float columnInset = 0f) =>
        statusRows > 0 ? GetStatusStripRect(viewportWidth, showMinimap, statusRows, columnInset).Bottom : GetColumnBottom(viewportWidth, showMinimap, columnInset);

    /// <summary>Width of the widest card of the right-hand column (the quest card).</summary>
    internal const float CardColumnWidth = 300f;

    /// <summary>Distance of the column's cards from the right screen edge.</summary>
    internal const float CardMargin = 14f;

    /// <summary>Top of the toasts while the column's cards show and no top-centre banner reaches further down.</summary>
    internal const float ToastBesideCardsTop = 168f;

    /// <summary>Gets the right edge of the toasts while the column's cards show: left of the widest card.</summary>
    internal static float GetToastRightBesideCards(int viewportWidth) => viewportWidth - CardMargin - CardColumnWidth - Gap;

    /// <summary>Gets the top of the first toast, under the column and the last status-strip row.</summary>
    internal static float GetToastTop(int viewportWidth, bool showMinimap, int statusRows, float columnInset = 0f) =>
        GetStackBottom(viewportWidth, showMinimap, statusRows, columnInset) + 8f;
}
