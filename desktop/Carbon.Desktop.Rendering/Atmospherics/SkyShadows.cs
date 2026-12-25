// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>The shade the clouds and the birds throw on the ground (drawn right after the terrain, before props).</summary>
internal static class SkyShadows
{
    /// <summary>Draws the shade over the view.</summary>
    public static void Draw(GeometryBatch batch, LandBirdPainter? birds, in SkyFrame sky, float tileSize, float minX, float minY, float maxX, float maxY)
    {
        RectangleF view = new(minX, minY, maxX - minX, maxY - minY);
        if (sky.Rich)
        {
            CloudShade.Draw(batch, in view, sky.ReduceMotion ? 0f : sky.Time, sky.Night, sky.Rain);
        }

        birds?.DrawShadows(batch, in sky, in view, tileSize);
    }
}
