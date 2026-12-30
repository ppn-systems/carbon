// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>The shade the clouds and the birds throw on the ground (drawn right after the terrain, before props).</summary>
internal static class SkyShadows
{
    /// <summary>Draws the shade over the view.</summary>
    public static void Draw(GeometryBatch batch, LandBirdPainter? birds, in SkyFrame sky, float tileSize, in ViewBounds view)
    {
        RectangleF seen = view.Rect;
        if (sky.Rich)
        {
            CloudShade.Draw(batch, in seen, sky.ReduceMotion ? 0f : sky.Time, sky.Night, sky.Rain);
        }

        birds?.DrawShadows(batch, in sky, in seen, tileSize);
    }
}
