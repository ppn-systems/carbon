// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Minimap.WorldMap.Painters;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// The farthest zoom of the World Map: a view never touches more chunks in either direction than the terrain atlas holds,
/// whatever the window's size, so two visible chunks never share a slot.
/// </summary>
internal static class WorldMapZoomLimit
{
    // A stretch of this many tiles touches at most RingSize chunks, wherever it starts.
    private const float MaxSpanTiles = (WorldMapAtlasSlots.RingSize - 1) * Chunk2D.Size;

    /// <summary>Gets the farthest radius in tiles that <paramref name="mapRect"/> may show.</summary>
    public static float MaxRadius(in RectangleF mapRect)
    {
        float aspect = MathF.Max(1f, mapRect.Width / MathF.Max(1f, mapRect.Height));
        return MathF.Min(WorldMapCamera.MaxRadiusTiles, MaxSpanTiles / (2f * aspect));
    }
}
