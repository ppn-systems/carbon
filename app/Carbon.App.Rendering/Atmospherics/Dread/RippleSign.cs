// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Atmospherics.Dread;

/// <summary>A ring that spreads on still water where nobody is, and a second after it.</summary>
internal static class RippleSign
{
    private const int Dots = 28;
    private const float RingSeconds = 2.2f;

    private static readonly ColorRgba s_ring = new(0xA8, 0xC4, 0xE0, 0xB0);

    /// <summary>Draws the rings.</summary>
    public static void Draw(GeometryBatch batch, in Sign sign, float tileSize, float pixel)
    {
        for (int ring = 0; ring < 2; ring++)
        {
            float age = (sign.Age - (ring * 0.8f)) / RingSeconds;
            if (age is <= 0f or >= 1f)
            {
                continue;
            }

            float radius = tileSize * (0.15f + (1.1f * age));
            ColorRgba color = new(s_ring.R, s_ring.G, s_ring.B, (byte)(s_ring.A * (1f - age)));
            for (int i = 0; i < Dots; i++)
            {
                (float sin, float cos) = MathF.SinCos(i * MathF.Tau / Dots);
                Vector2 at = WildPixels.Snap(sign.Place + new Vector2(cos * radius, sin * radius * 0.55f), pixel);
                batch.FillRectangle(new RectangleF(at.X, at.Y, pixel * 2f, pixel), color);
            }
        }
    }
}
