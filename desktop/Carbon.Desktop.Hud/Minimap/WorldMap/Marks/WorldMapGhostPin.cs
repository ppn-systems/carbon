// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Marks;

/// <summary>The armed pin under the cursor, where a click would put it.</summary>
internal static class WorldMapGhostPin
{
    public static void Draw(GeometryBatch batch, WorldMapUiState state, in WorldMapPlot plot, Vector2 mouse)
    {
        if (state.ArmedPinIcon is MapPinIconKind armed && plot.Contains(mouse, 6f))
        {
            batch.DrawCircle(mouse, 11f, MapPinGlyphs.GetPinColor(armed) with { A = 190 }, 16, 1.3f);
            MapPinGlyphs.DrawPin(batch, mouse, armed, 6.5f);
        }
    }
}
