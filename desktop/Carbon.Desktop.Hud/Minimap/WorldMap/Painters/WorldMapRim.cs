// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Painters;

/// <summary>The edge of the plot, where an arrow says that something lies beyond it.</summary>
internal static class WorldMapRim
{
    /// <summary>Gets the point of the rim nearest to <paramref name="beyond"/>, clear of the side panel and the legend.</summary>
    public static Vector2 Clamp(in WorldMapPlot plot, Vector2 beyond, float inset)
    {
        RectangleF area = plot.Area;
        Vector2 at = new(
            Math.Clamp(beyond.X, area.X + inset, area.Right - inset),
            Math.Clamp(beyond.Y, area.Y + inset, area.Bottom - inset));
        if (plot.Panel.Contains(at))
        {
            at.X = plot.Panel.X - inset;
        }

        // The arrow reaches the inset around its point. Along the top it moves right of the legend, down a side below it.
        RectangleF legend = plot.Legend;
        if (at.X - inset < legend.Right && at.X + inset > legend.X && at.Y - inset < legend.Bottom && at.Y + inset > legend.Y)
        {
            if (at.Y <= area.Y + inset && at.X > area.X + inset)
            {
                at.X = legend.Right + inset;
            }
            else
            {
                at.Y = legend.Bottom + inset;
            }
        }

        return at;
    }
}
