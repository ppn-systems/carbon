// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Atmospherics.Dread;

/// <summary>
/// A shape that passes behind the edge of the light: a stooped darkness, darker than the ground, on the ground layer, so
/// that everything that stands is drawn over it.
/// </summary>
internal static class ShapeSign
{
    private static readonly ColorRgba s_core = new(0x02, 0x01, 0x04, 0xE0);
    private static readonly ColorRgba s_rim = new(0x02, 0x01, 0x04, 0x78);

    // The body by rows, from the top: where each starts and how wide it is, in blocks, facing east.
    private static ReadOnlySpan<int> Lefts => [3, 2, -1, -3, -4, -4, -4, -3, -3, -2];

    private static ReadOnlySpan<int> Widths => [3, 5, 8, 10, 10, 9, 8, 2, 2, 2];

    /// <summary>Draws the shape where it is now.</summary>
    public static void Draw(GeometryBatch batch, in Sign sign, float tileSize, float pixel)
    {
        float share = Math.Clamp(sign.Age / sign.Seconds, 0f, 1f);
        float shown = MathF.Sin(share * MathF.PI);
        Vector2 at = WildPixels.Snap(sign.Place + (sign.Toward * (share * 5f * tileSize)), pixel);
        float block = pixel * 3f;
        int facing = sign.Toward.X < 0f ? -1 : 1;
        float bob = MathF.Abs(MathF.Sin(sign.Age * 9f)) * block * 0.6f;
        for (int row = 0; row < Lefts.Length; row++)
        {
            bool leg = row >= 7;
            int left = facing > 0 ? Lefts[row] : -Lefts[row] - Widths[row];
            Vector2 corner = at + new Vector2(left * block, ((row - Lefts.Length) * block) - (leg ? 0f : bob));
            batch.FillRectangle(new RectangleF(corner.X - block, corner.Y, (Widths[row] + 2) * block, block), Fade(s_rim, shown));
            batch.FillRectangle(new RectangleF(corner.X, corner.Y, Widths[row] * block, block), Fade(s_core, shown));
            if (leg)
            {
                // The other leg, a stride away.
                batch.FillRectangle(new RectangleF(corner.X + (facing * 5f * block), corner.Y, Widths[row] * block, block), Fade(s_core, shown));
            }
        }
    }

    private static ColorRgba Fade(ColorRgba color, float share) => new(color.R, color.G, color.B, (byte)(color.A * share));
}
