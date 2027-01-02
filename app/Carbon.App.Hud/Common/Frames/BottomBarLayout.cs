// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Common.Frames;

/// <summary>
/// Screen rectangles of the bottom of the HUD: the vitals cluster, the skill bar above it and the oxygen bar, shared by
/// drawing, hit testing and the panels that keep clear of them. Margins and gap come from <see cref="RightColumnLayout"/>.
/// </summary>
internal static class BottomBarLayout
{
    /// <summary>Width of the oxygen bar (ADR-032).</summary>
    internal const float OxygenBarWidth = 220f;

    /// <summary>Height of the oxygen bar.</summary>
    internal const float OxygenBarHeight = 14f;

    /// <summary>Width of the cast bar of a journey.</summary>
    internal const float JourneyBarWidth = 260f;

    /// <summary>Height of the cast bar of a journey.</summary>
    internal const float JourneyBarHeight = 18f;

    internal const float SoakBarWidth = 180f;

    internal const float SoakBarHeight = 8f;

    /// <summary>Maximum number of equipped active skill slots on the HUD bar (ADR-048).</summary>
    internal const int SkillBarSlotCount = 9;

    /// <summary>Width of the health and of the mana bar.</summary>
    internal const float VitalsBarWidth = 230f;

    /// <summary>Width of a food or rest tile.</summary>
    internal const float VitalsTileWidth = 24f;

    /// <summary>Space between the columns of the vitals cluster.</summary>
    internal const float VitalsGap = 6f;

    /// <summary>
    /// Width of the centered hotbar / vitals cluster: two bars and two tiles with the gaps between, which is the hotbar's
    /// <c>9 * 54 + 8 * 5</c>.
    /// </summary>
    internal const float VitalsClusterWidth = (VitalsBarWidth * 2f) + (VitalsTileWidth * 2f) + (VitalsGap * 3f);

    /// <summary>Square size of one active skill slot above the Level/HP/MP vitals row.</summary>
    internal const float SkillBarSlotSize = 40f;

    /// <summary>Gap between active skill slots.</summary>
    internal const float SkillBarGap = 3f;

    /// <summary>Inner padding around the active skill bar.</summary>
    internal const float SkillBarPad = 5f;

    /// <summary>Total pixel height of a single-row active skill bar frame.</summary>
    internal static float SkillBarFrameHeight => SkillBarSlotSize + (SkillBarPad * 2f);

    /// <summary>Height of the row of the vitals cluster.</summary>
    internal const float VitalsRowHeight = 30f;

    /// <summary>Top of the vitals cluster (level, health, mana, stamina, food, rest) above the hotbar and XP strip.</summary>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    /// <returns>The cluster's top edge.</returns>
    internal static float GetVitalsTop(int viewportHeight) => viewportHeight - 54f - 16f - 15f - VitalsRowHeight;

    /// <summary>Left edge of the centered vitals / hotbar cluster, flush with the Level badge.</summary>
    internal static float GetVitalsStartX(int viewportWidth) => MathF.Floor((viewportWidth - VitalsClusterWidth) * 0.5f);

    /// <summary>Maximum columns per row at <paramref name="viewportWidth"/> fitting within the vitals cluster width.</summary>
    internal static int GetSkillBarMaxColumns(int viewportWidth)
    {
        float available = MathF.Max(
            SkillBarSlotSize + (SkillBarPad * 2f),
            MathF.Min(VitalsClusterWidth, viewportWidth - (RightColumnLayout.EdgeMargin * 2f)));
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
        float x = MathF.Max(RightColumnLayout.EdgeMargin, GetVitalsStartX(viewportWidth));
        float y = GetVitalsTop(viewportHeight) - RightColumnLayout.Gap - height;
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
            GetVitalsTop(viewportHeight) - (RightColumnLayout.Gap * 2f) - SkillBarFrameHeight - OxygenBarHeight,
            OxygenBarWidth,
            OxygenBarHeight);

    /// <summary>Gets the cast bar of a journey (ADR-187): above where the oxygen bar stands, with room for its hint below.</summary>
    internal static RectangleF GetSoakBarRect(int viewportWidth, int viewportHeight)
    {
        RectangleF journey = GetJourneyBarRect(viewportWidth, viewportHeight);
        return new RectangleF(MathF.Floor((viewportWidth - SoakBarWidth) * 0.5f), journey.Y, SoakBarWidth, SoakBarHeight);
    }

    internal static RectangleF GetJourneyBarRect(int viewportWidth, int viewportHeight) =>
        new(
            MathF.Floor((viewportWidth - JourneyBarWidth) * 0.5f),
            GetOxygenBarRect(viewportWidth, viewportHeight).Y - (JourneyBarHeight * 2f) - RightColumnLayout.Gap - 6f,
            JourneyBarWidth,
            JourneyBarHeight);
}
