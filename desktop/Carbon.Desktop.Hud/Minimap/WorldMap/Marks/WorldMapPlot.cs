// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Marks;

/// <summary>The part of the map that shows terrain: not under the status strip, the side panel or the open legend.</summary>
internal readonly record struct WorldMapPlot(RectangleF Area, RectangleF Panel, RectangleF Legend)
{
    public static WorldMapPlot For(in WorldMapLayout layout, in WorldMapSidePanel panel, WorldMapUiState state)
    {
        RectangleF map = layout.MapViewport;
        return new WorldMapPlot(
            new RectangleF(map.X, map.Y, map.Width, map.Height - WorldMapLayout.StatusHeight),
            panel.Bounds,
            LegendArea(in layout, state.ShowLegend));
    }

    // The legend's button is always there; its card hangs below it while open.
    private static RectangleF LegendArea(in WorldMapLayout layout, bool open) =>
        open
            ? new RectangleF(layout.LegendCard.X, layout.LegendButton.Y, layout.LegendCard.Width, layout.LegendCard.Bottom - layout.LegendButton.Y)
            : layout.LegendButton;

    public bool Contains(Vector2 p, float margin) =>
        p.X >= this.Area.X + margin && p.X <= this.Area.Right - margin &&
        p.Y >= this.Area.Y + margin && p.Y <= this.Area.Bottom - margin &&
        !this.Panel.Contains(p) && !this.Legend.Contains(p);
}
