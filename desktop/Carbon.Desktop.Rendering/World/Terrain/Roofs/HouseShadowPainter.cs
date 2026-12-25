// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>The shadow a house casts on the ground from its front.</summary>
internal sealed class HouseShadowPainter(float tileSize, HouseFrontLayout fronts)
{
    private const float ShadowLength = 28f;
    private const float LowShadowStrip = 5f;

    private readonly Vector2[] _poly = new Vector2[4];

    /// <summary>Draws the shadow of a room; a default <paramref name="sun"/> draws the fixed strip of the Low preset.</summary>
    public void Draw(GeometryBatch batch, int room, in SunShadow.State sun, float alpha)
    {
        ReadOnlySpan<HouseFrontLayout.Span> spans = fronts.SpansOf(room);
        for (int i = 0; i < spans.Length; i++)
        {
            float x0 = spans[i].X0 * tileSize;
            float x1 = spans[i].X1 * tileSize;
            float y1 = (spans[i].Row + 1) * tileSize;
            if (sun.Length <= 0f)
            {
                batch.Fill(x0, y1, x1 - x0, LowShadowStrip, SunShadow.Shade(70).WithAlphaFactor(alpha));
                continue;
            }

            byte dark = (byte)Math.Clamp(70f * sun.Opacity * alpha, 0f, 255f);
            if (dark == 0)
            {
                continue;
            }

            Vector2 cast = sun.Direction * (ShadowLength * sun.Length);
            _poly[0] = new Vector2(x0, y1 - 4f);
            _poly[1] = new Vector2(x1, y1 - 4f);
            _poly[2] = new Vector2(x1, y1) + cast;
            _poly[3] = new Vector2(x0, y1) + cast;
            batch.FillConvexPolygon(_poly, SunShadow.Shade(dark));
        }
    }
}
