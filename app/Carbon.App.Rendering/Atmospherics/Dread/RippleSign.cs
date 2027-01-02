// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.Atmospherics.Dread;

/// <summary>
/// A ring that spreads on still water where nobody is, and a second after it. It is drawn on water only: the shore cuts
/// it off.
/// </summary>
internal static class RippleSign
{
    private const int Dots = 44;
    private const float RingSeconds = 2.2f;

    private static readonly ColorRgba s_ring = new(0xD8, 0xEC, 0xFF, 0xF0);

    /// <summary>Draws the rings.</summary>
    public static void Draw(GeometryBatch batch, in Sign sign, ChunkWorld2D world, float pixel)
    {
        float tileSize = world.TileSize;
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
                RectangleF cell = new(at.X, at.Y, pixel * 3f, pixel * 1.5f);
                if (LiesOnWater(world, in cell, tileSize))
                {
                    batch.FillRectangle(cell, color);
                }
            }
        }
    }

    // All four corners: a cell that only begins in the water would lie over the shore.
    private static bool LiesOnWater(ChunkWorld2D world, in RectangleF cell, float tileSize)
    {
        int left = (int)MathF.Floor(cell.X / tileSize);
        int right = (int)MathF.Floor((cell.X + cell.Width - 0.01f) / tileSize);
        int top = (int)MathF.Floor(cell.Y / tileSize);
        int bottom = (int)MathF.Floor((cell.Y + cell.Height - 0.01f) / tileSize);
        return OpenFloor.IsWater(world, left, top) && OpenFloor.IsWater(world, right, top) &&
            OpenFloor.IsWater(world, left, bottom) && OpenFloor.IsWater(world, right, bottom);
    }
}
