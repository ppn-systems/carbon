// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.StatusEffects;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.Hud.Vitals;

namespace Carbon.Desktop.Hud;

/// <summary>
/// Screen rectangles of the right-hand HUD column, shared by drawing, hit testing and the widgets that stack under it.
/// From the top-right corner: the minimap (when enabled), the day/night clock, the status-effect icon strip (one row per
/// <see cref="StatusEffectStripLayout.IconsPerRow"/> icons), then toasts and the skill bar below all of them.
/// </summary>
internal static class HudLayout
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

    /// <summary>Width of the oxygen bar (ADR-032).</summary>
    internal const float OxygenBarWidth = 220f;

    /// <summary>Height of the oxygen bar.</summary>
    internal const float OxygenBarHeight = 14f;

    /// <summary>Maximum number of equipped active skill slots on the HUD bar (ADR-048).</summary>
    internal const int SkillBarSlotCount = 9;

    /// <summary>Width of the centered hotbar / vitals cluster (<c>9 * 54 + 8 * 5</c>).</summary>
    internal const float VitalsClusterWidth = 526f;

    /// <summary>Square size of one active skill slot above the Level/HP/MP vitals row.</summary>
    internal const float SkillBarSlotSize = 34f;

    /// <summary>Gap between active skill slots.</summary>
    internal const float SkillBarGap = 3f;

    /// <summary>Inner padding around the active skill bar.</summary>
    internal const float SkillBarPad = 5f;

    /// <summary>Total pixel height of a single-row active skill bar frame.</summary>
    internal static float SkillBarFrameHeight => SkillBarSlotSize + (SkillBarPad * 2f);

    /// <summary>Top of the vitals cluster (level, health, mana, stamina, food, rest) above the hotbar and XP strip.</summary>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    /// <returns>The cluster's top edge.</returns>
    internal static float GetVitalsTop(int viewportHeight) => viewportHeight - 54f - 16f - 15f - VitalsClusterWidget.RowHeight;

    /// <summary>Left edge of the centered vitals / hotbar cluster, flush with the Level badge.</summary>
    internal static float GetVitalsStartX(int viewportWidth) => MathF.Floor((viewportWidth - VitalsClusterWidth) * 0.5f);

    /// <summary>Maximum columns per row at <paramref name="viewportWidth"/> fitting within the vitals cluster width.</summary>
    internal static int GetSkillBarMaxColumns(int viewportWidth)
    {
        float available = MathF.Max(
            SkillBarSlotSize + (SkillBarPad * 2f),
            MathF.Min(VitalsClusterWidth, viewportWidth - (EdgeMargin * 2f)));
        int cols = (int)MathF.Floor((available - (SkillBarPad * 2f) + SkillBarGap) / (SkillBarSlotSize + SkillBarGap));
        return Math.Clamp(cols, 1, SkillBarSlotCount);
    }

    internal static float GetSkillBarFrameWidth(int cols) =>
        cols <= 0 ? 0f : (cols * SkillBarSlotSize) + ((cols - 1) * SkillBarGap) + (SkillBarPad * 2f);

    /// <summary>
    /// Frame rectangle for <paramref name="visibleSlotCount"/> active skill slots positioned directly above the
    /// Level / HP / MP portion of the vitals cluster (left-aligned with <see cref="GetVitalsStartX"/>) (ADR-048).
    /// Returns <see cref="RectangleF.Empty"/> when <c>0</c>.
    /// </summary>
    internal static RectangleF GetSkillBarFrameRect(int viewportWidth, int viewportHeight, int visibleSlotCount = SkillBarSlotCount)
    {
        if (visibleSlotCount <= 0)
        {
            return default;
        }

        int maxCols = GetSkillBarMaxColumns(viewportWidth);
        int cols = Math.Min(visibleSlotCount, maxCols);
        int rows = (visibleSlotCount + maxCols - 1) / maxCols;
        float width = GetSkillBarFrameWidth(cols);
        float height = (rows * SkillBarSlotSize) + ((rows - 1) * SkillBarGap) + (SkillBarPad * 2f);
        float x = MathF.Max(EdgeMargin, GetVitalsStartX(viewportWidth));
        float y = GetVitalsTop(viewportHeight) - Gap - height;
        return new RectangleF(x, y, width, height);
    }

    /// <summary>Slot rectangle for <paramref name="visibleIndex"/> inside <paramref name="frame"/>.</summary>
    internal static RectangleF GetSkillBarSlotRect(in RectangleF frame, int visibleIndex, int viewportWidth)
    {
        int maxCols = GetSkillBarMaxColumns(viewportWidth);
        int row = visibleIndex / maxCols;
        int col = visibleIndex % maxCols;
        return new RectangleF(
            frame.X + SkillBarPad + (col * (SkillBarSlotSize + SkillBarGap)),
            frame.Y + SkillBarPad + (row * (SkillBarSlotSize + SkillBarGap)),
            SkillBarSlotSize,
            SkillBarSlotSize);
    }

    /// <summary>
    /// Gets the oxygen bar (ADR-032 D13): centred cleanly above the vitals cluster and active skill bar so it never overlaps either.
    /// </summary>
    /// <param name="viewportWidth">Viewport width in pixels.</param>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    /// <returns>The bar rectangle.</returns>
    internal static RectangleF GetOxygenBarRect(int viewportWidth, int viewportHeight) =>
        new(
            MathF.Floor((viewportWidth - OxygenBarWidth) * 0.5f),
            GetVitalsTop(viewportHeight) - (Gap * 2f) - SkillBarFrameHeight - OxygenBarHeight,
            OxygenBarWidth,
            OxygenBarHeight);

    /// <summary>Width of the widest card of the right-hand column (the quest card).</summary>
    internal const float CardColumnWidth = 300f;

    /// <summary>Distance of the column's cards from the right screen edge.</summary>
    internal const float CardMargin = 14f;

    /// <summary>Top of the toasts while the column's cards show: under the clock-line banners, above the player.</summary>
    internal const float ToastBesideCardsTop = 168f;

    /// <summary>Gets the right edge of the toasts while the column's cards show: left of the widest card.</summary>
    internal static float GetToastRightBesideCards(int viewportWidth) => viewportWidth - CardMargin - CardColumnWidth - Gap;

    /// <summary>Gets the top of the first toast, under the column and the last status-strip row.</summary>
    internal static float GetToastTop(int viewportWidth, bool showMinimap, int statusRows, float columnInset = 0f) =>
        GetStackBottom(viewportWidth, showMinimap, statusRows, columnInset) + 8f;

    /// <summary>Gets the lowest top the right-edge skill bar may use so it never covers the column or the status strip.</summary>
    internal static float GetSkillBarMinTop(int viewportWidth, bool showMinimap, int statusRows, float columnInset = 0f) =>
        GetStackBottom(viewportWidth, showMinimap, statusRows, columnInset) + 10f;
}
