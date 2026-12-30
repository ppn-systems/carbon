// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>Draws the two cells of dust a pair of hooves, or a rider getting up or down, kicks off the ground.</summary>
internal static class MountDust
{
    private static readonly ColorRgba s_dust = new(214, 198, 164, 230);

    /// <summary>Draws one puff.</summary>
    /// <param name="batch">World batch.</param>
    /// <param name="at">Where the hooves struck.</param>
    /// <param name="away">Which way the dust drifts: -1 west, 1 east, 0 both ways.</param>
    /// <param name="age">0 to 1; outside it nothing is drawn.</param>
    public static void Draw(GeometryBatch batch, Vector2 at, float away, float age)
    {
        if (age < 0f || age >= 1f)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        ColorRgba color = s_dust.WithAlpha((byte)MathF.Round(s_dust.A * (1f - age)));
        for (int i = 0; i < 2; i++)
        {
            float side = away != 0f ? away : (i == 0 ? -1f : 1f);
            float size = px * (i == 0 ? 2f : 1f);
            Vector2 cell = at + new Vector2(side * (2f + (age * (6f + (i * 4f)))), -1f - (age * (3f + (i * 3f))) - (i * px));
            cell = new Vector2(MathF.Floor(cell.X / px) * px, MathF.Floor(cell.Y / px) * px);
            batch.FillRectangle(new RectangleF(cell.X, cell.Y, size, size), color);
        }
    }
}
