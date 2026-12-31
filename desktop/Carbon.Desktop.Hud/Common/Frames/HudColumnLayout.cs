// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Status.StatusEffects;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Common.Frames;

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
    internal const float StatusRowHeight = 44f;

    /// <summary>Width of the column: the clock, the status strip and every card below them.</summary>
    internal const float ColumnWidth = 232f;

    /// <summary>Height of the clock plate by day.</summary>
    internal const float ClockHeight = 34f;

    /// <summary>Height the clock plate gains for its second line, at night and during a night event.</summary>
    internal const float ClockNightLineHeight = 16f;

    /// <summary>Side of the square the round minimap is drawn in.</summary>
    internal const float MapSize = 180f;

    /// <summary>Width of the bezel ring outside the round minimap.</summary>
    internal const float MapBezel = 3f;

    /// <summary>The most bounty rows the column holds.</summary>
    internal const int BountyRows = 8;

    /// <summary>Height of the plate under the bounty rows that says a contract waits.</summary>
    internal const float BountyWaitsHeight = 38f;

    /// <summary>Space inside the pinned recipes' card, over the first and under the last.</summary>
    internal const float PinPadding = 6f;

    /// <summary>Height of one line of a pinned recipe.</summary>
    internal const float PinLineHeight = 17f;

    /// <summary>Height of a pinned recipe that shows its title line only.</summary>
    internal const float PinTitleHeight = PinLineHeight + 4f;

    /// <summary>Vertical gap between stacked panels.</summary>
    internal const float Gap = 6f;

    /// <summary>
    /// Gets the minimap's band at the top-right corner: the column's width, the bezel's height.
    /// <paramref name="columnInset"/> pushes the whole minimap/clock column down to make room for a notice above it (the
    /// trade request notice, ADR-059); every column helper takes it.
    /// </summary>
    internal static RectangleF GetMinimapFrameRect(int viewportWidth, float columnInset = 0f) =>
        new(viewportWidth - EdgeMargin - ColumnWidth, TopMargin + columnInset, ColumnWidth, MapSize + (MapBezel * 2f));

    /// <summary>Gets the square of the round map, centred in <see cref="GetMinimapFrameRect"/>.</summary>
    internal static RectangleF GetMinimapMapRect(int viewportWidth, float columnInset = 0f)
    {
        RectangleF frame = GetMinimapFrameRect(viewportWidth, columnInset);
        return new RectangleF(frame.X + MathF.Floor((frame.Width - MapSize) * 0.5f), frame.Y + MapBezel, MapSize, MapSize);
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

    /// <summary>Gets a card of the column: <see cref="ColumnWidth"/> wide with its right edge at the margin.</summary>
    internal static RectangleF GetCardRect(int viewportWidth, float top, float height) =>
        new(viewportWidth - EdgeMargin - ColumnWidth, top, ColumnWidth, height);

    /// <summary>Top of the toasts while the column's cards show and no top-centre banner reaches further down.</summary>
    internal const float ToastBesideCardsTop = 168f;

    /// <summary>Gets the top of the first toast, under the column and the last status-strip row.</summary>
    internal static float GetToastTop(int viewportWidth, bool showMinimap, int statusRows, float columnInset = 0f) =>
        GetStackBottom(viewportWidth, showMinimap, statusRows, columnInset) + 8f;
}
