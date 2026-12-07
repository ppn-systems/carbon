// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Menu.Widgets;

/// <summary>
/// Shared scroll-offset clamping and track/thumb geometry calculations for paged menu lists (ADR-064).
/// </summary>
internal static class MenuListScrollbar
{
    /// <summary>Adjusts <paramref name="scrollOffset"/> so <paramref name="selectedIndex"/> remains visible inside the viewport.</summary>
    internal static int EnsureVisible(int selectedIndex, int totalCount, int visibleRows, int scrollOffset)
    {
        if (selectedIndex < 0 || totalCount <= 0 || visibleRows <= 0)
        {
            return 0;
        }

        if (selectedIndex < scrollOffset)
        {
            scrollOffset = selectedIndex;
        }
        else if (selectedIndex >= scrollOffset + visibleRows)
        {
            scrollOffset = selectedIndex - visibleRows + 1;
        }

        return Math.Clamp(scrollOffset, 0, Math.Max(0, totalCount - visibleRows));
    }

    /// <summary>Advances <paramref name="scrollOffset"/> by 1 row for non-zero vertical mouse wheel movement.</summary>
    internal static int StepWheel(float wheelDeltaY, int totalCount, int visibleRows, int scrollOffset)
    {
        if (totalCount <= visibleRows || visibleRows <= 0 || Math.Abs(wheelDeltaY) <= 0.01f)
        {
            return Math.Clamp(scrollOffset, 0, Math.Max(0, totalCount - visibleRows));
        }

        int delta = wheelDeltaY > 0f ? -1 : 1;
        return Math.Clamp(scrollOffset + delta, 0, Math.Max(0, totalCount - visibleRows));
    }

    /// <summary>Computes the 6 px scrollbar track and thumb rectangles when <paramref name="totalCount"/> exceeds <paramref name="visibleRows"/>.</summary>
    internal static void ComputeGeometry(
        float trackX,
        float trackY,
        float trackHeight,
        int totalCount,
        int visibleRows,
        int scrollOffset,
        out RectangleF track,
        out RectangleF thumb)
    {
        if (totalCount <= visibleRows || visibleRows <= 0 || trackHeight <= 0f)
        {
            track = default;
            thumb = default;
            return;
        }

        track = new RectangleF(trackX, trackY, 6f, trackHeight);
        float thumbH = MathF.Max(28f, trackHeight * visibleRows / totalCount);
        float ratio = scrollOffset / (float)Math.Max(1, totalCount - visibleRows);
        thumb = new RectangleF(trackX, trackY + ((trackHeight - thumbH) * ratio), 6f, thumbH);
    }
}
