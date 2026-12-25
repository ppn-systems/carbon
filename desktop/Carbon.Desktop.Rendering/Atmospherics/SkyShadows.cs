// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>The shade the clouds and the birds throw on the ground (drawn right after the terrain, before props).</summary>
internal static class SkyShadows
{
    /// <summary>Draws the shade over the view.</summary>
    public static void Draw(GeometryBatch batch, in SkyFrame sky, float minX, float minY, float maxX, float maxY)
    {
        RectangleF view = new(minX, minY, maxX - minX, maxY - minY);
        if (sky.Rich)
        {
            CloudShade.Draw(batch, in view, sky.ReduceMotion ? 0f : sky.Time, sky.Night, sky.Rain);
        }

        AmbientLife.DrawBirdShadows(batch, sky.Time, new Vector2(minX, minY), new Vector2(maxX, maxY), AmbientLife.DayActivity(sky.Night, sky.Rain));
    }
}
