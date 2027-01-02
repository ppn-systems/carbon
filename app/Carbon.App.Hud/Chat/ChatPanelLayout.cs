// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Chat;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Inventory;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Chat;

/// <summary>
/// Screen rectangles of the chat panel (ADR-058), in UI canvas units. The panel sits at the bottom-left corner, left of
/// the centred hotbar / vitals cluster, and never overlaps it: when the gap beside the hotbar is narrower than
/// <see cref="MinWidth"/> (narrow canvases), the panel moves up above the oxygen bar, the highest part of that cluster.
/// </summary>
internal static class ChatPanelLayout
{
    /// <summary>Widest panel.</summary>
    internal const float MaxWidth = 380f;

    /// <summary>Narrowest panel beside the hotbar before it moves above the cluster.</summary>
    internal const float MinWidth = 220f;

    /// <summary>Panel height.</summary>
    internal const float Height = 220f;

    /// <summary>Height of the tab row.</summary>
    internal const float TabHeight = 24f;

    /// <summary>Height of the input row.</summary>
    internal const float InputHeight = 26f;

    /// <summary>Inner padding.</summary>
    internal const float Pad = 8f;

    /// <summary>Gap kept between the panel and the hotbar frame.</summary>
    internal const float HotbarGap = 8f;

    /// <summary>The hotbar frame's margin around its slots (<see cref="HotbarWidget"/> draws its frame 7 units outside the slots).</summary>
    private const float HotbarFrameMargin = 7f;

    /// <summary>Gets the rectangle of the centred hotbar / vitals / skill bar / oxygen cluster the panel must avoid.</summary>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    /// <returns>The cluster bounds.</returns>
    internal static RectangleF GetBottomClusterRect(int viewportWidth, int viewportHeight)
    {
        float left = BottomBarLayout.GetVitalsStartX(viewportWidth) - HotbarFrameMargin;
        float top = BottomBarLayout.GetOxygenBarRect(viewportWidth, viewportHeight).Y;
        return new RectangleF(left, top, BottomBarLayout.VitalsClusterWidth + (HotbarFrameMargin * 2f), viewportHeight - top);
    }

    /// <summary>Gets the panel rectangle.</summary>
    /// <param name="viewportWidth">Canvas width.</param>
    /// <param name="viewportHeight">Canvas height.</param>
    /// <returns>The panel bounds.</returns>
    internal static RectangleF GetPanelRect(int viewportWidth, int viewportHeight)
    {
        RectangleF cluster = GetBottomClusterRect(viewportWidth, viewportHeight);
        float besideWidth = cluster.X - HotbarGap - RightColumnLayout.EdgeMargin;
        if (besideWidth >= MinWidth)
        {
            float width = MathF.Min(MaxWidth, besideWidth);
            return new RectangleF(RightColumnLayout.EdgeMargin, viewportHeight - RightColumnLayout.EdgeMargin - Height, width, Height);
        }

        // Narrow canvas: stack above the cluster instead of beside it.
        float stackedWidth = MathF.Max(0f, MathF.Min(MaxWidth, viewportWidth - (RightColumnLayout.EdgeMargin * 2f)));
        float bottom = cluster.Y - HotbarGap;
        float height = MathF.Min(Height, MathF.Max(0f, bottom - RightColumnLayout.TopMargin));
        return new RectangleF(RightColumnLayout.EdgeMargin, bottom - height, stackedWidth, height);
    }

    /// <summary>Lowest box: the tabs, one line and the input row.</summary>
    internal const float MinBoxHeight = 90f;

    /// <summary>What the box holds besides its lines: the tab row over them and the input row under them.</summary>
    internal const float ChromeHeight = 4f + TabHeight + 6f + InputHeight + 8f;

    /// <summary>Height of the strip at the foot that answers the mouse when no line stands there.</summary>
    internal const float HoverStripHeight = 58f;

    /// <summary>Height of the unread chip.</summary>
    internal const float ChipHeight = 22f;

    /// <summary>Gets the box: as tall as its lines, its foot at the panel's foot.</summary>
    /// <param name="panel">The panel at its largest (<see cref="GetPanelRect(int, int)"/>).</param>
    /// <param name="linesHeight">Height of all wrapped lines.</param>
    /// <returns>The box bounds.</returns>
    internal static RectangleF GetBoxRect(in RectangleF panel, float linesHeight)
    {
        float height = MathF.Min(panel.Height, Math.Clamp(ChromeHeight + linesHeight, MinBoxHeight, Height));
        return new RectangleF(panel.X, panel.Bottom - height, panel.Width, height);
    }

    /// <summary>Gets the bottom of the newest line, the same with and without the box.</summary>
    internal static float GetLinesBottom(in RectangleF panel) => panel.Bottom - InputHeight - 8f;

    /// <summary>Gets where the mouse opens the box: the foot strip, up to the highest line shown.</summary>
    /// <param name="panel">The panel at its largest.</param>
    /// <param name="shownLines">Height of the lines standing over the world.</param>
    /// <returns>The hover bounds.</returns>
    internal static RectangleF GetQuietRect(in RectangleF panel, float shownLines)
    {
        float top = MathF.Min(panel.Bottom - HoverStripHeight, GetLinesBottom(in panel) - shownLines);
        top = MathF.Max(panel.Y, top);
        return new RectangleF(panel.X, top, panel.Width, panel.Bottom - top);
    }

    /// <summary>Gets the unread chip in the lower left corner.</summary>
    internal static RectangleF GetChipRect(in RectangleF panel, float width) =>
        new(panel.X, panel.Bottom - ChipHeight, width, ChipHeight);

    /// <summary>Gets a tab's rectangle.</summary>
    /// <param name="panel">The panel.</param>
    /// <param name="tab">The tab.</param>
    /// <returns>The tab bounds.</returns>
    internal static RectangleF GetTabRect(in RectangleF panel, ChatTab tab)
    {
        float width = (panel.Width - (Pad * 2f)) / ChatTabs.Count;
        return new RectangleF(panel.X + Pad + ((int)tab * width), panel.Y + 4f, width - 2f, TabHeight);
    }

    /// <summary>Gets the scrollback area.</summary>
    /// <param name="panel">The panel.</param>
    /// <returns>The log bounds.</returns>
    internal static RectangleF GetLogRect(in RectangleF panel)
    {
        float top = panel.Y + 4f + TabHeight + 6f;
        float bottom = panel.Bottom - InputHeight - 8f;
        return new RectangleF(panel.X + Pad, top, MathF.Max(0f, panel.Width - (Pad * 2f) - 6f), MathF.Max(0f, bottom - top));
    }

    /// <summary>Gets the slim vertical scrollbar track beside the log.</summary>
    /// <param name="log">The scrollback area.</param>
    /// <returns>The scrollbar track bounds.</returns>
    internal static RectangleF GetScrollbarTrackRect(in RectangleF log) =>
        new(log.Right + 2f, log.Y + 2f, 3f, MathF.Max(0f, log.Height - 4f));

    /// <summary>Gets the input row.</summary>
    /// <param name="panel">The panel.</param>
    /// <returns>The input bounds.</returns>
    internal static RectangleF GetInputRect(in RectangleF panel) =>
        new(panel.X + Pad, panel.Bottom - InputHeight - 4f, MathF.Max(0f, panel.Width - (Pad * 2f)), InputHeight);
}
