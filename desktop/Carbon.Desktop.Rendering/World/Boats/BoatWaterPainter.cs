// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// The water at a hull: its shadow with a hard edge, the ring of a boat at rest or just boarded, and its
/// <see cref="HullWaterline"/>. Where there is no water only the shadow is drawn.
/// </summary>
internal static class BoatWaterPainter
{
    private const float RingEvery = 2.6f;
    private const float RingLasts = 1.3f;

    private static readonly ColorRgba s_shade = new(18, 22, 40, 90);
    private static readonly ColorRgba s_foam = new(222, 240, 255, 215);
    private static readonly ColorRgba s_edge = new(30, 58, 95, 170);

    /// <summary>Draws the shadow and the rings, under the hull.</summary>
    public static void DrawUnder(GeometryBatch batch, in BoatScene scene, ChunkWorld2D world, bool detailed)
    {
        ArgumentNullException.ThrowIfNull(world);
        (Vector2 centre, float across, float along) = BoatShape.Footprint(in scene);
        centre.Y += 2f;
        PixelGround.Disk(batch, centre, across, along, s_shade.WithAlpha((byte)(s_shade.A * scene.Boarding.Rise)));
        if (!detailed || scene.Still || world.Water.GetWaterDepthAt(scene.Hull) <= 0f)
        {
            return;
        }

        if (scene.Boarding.Ring >= 0f)
        {
            float spread = 0.6f + (0.8f * scene.Boarding.Ring);
            BrokenRing.Draw(batch, centre, across * spread, along * spread * 1.3f, s_foam.WithAlpha((byte)(215f * (1f - scene.Boarding.Ring))), 0f);
        }
        else if (scene.Underway <= 0.05f)
        {
            float age = (scene.Time + (scene.Key % 5 * 0.4f)) % RingEvery;
            if (age < RingLasts)
            {
                float p = age / RingLasts;
                BrokenRing.Draw(batch, centre, across + 2f + (p * 7f), (along * 1.25f) + 2f + (p * 4f), s_foam.WithAlpha((byte)(150f * (1f - p))), 0.4f);
            }
        }
    }

    /// <summary>Draws the waterline along the near side of the hull, over it.</summary>
    public static void DrawWaterline(GeometryBatch batch, in BoatScene scene, ChunkWorld2D world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (scene.Boarding.Rise < 1f)
        {
            return;
        }

        (Vector2 centre, float across, float along) = BoatShape.Waterline(in scene);
        float px = PixelGround.Pixel(batch);
        int middle = (int)MathF.Round(centre.X / px);
        int half = (int)MathF.Round(across / px);
        for (int column = -half; column <= half; column++)
        {
            float x = column * px;
            Vector2 at = new(centre.X + x, centre.Y + HullWaterline.Height(scene.View, x, across, along));
            if (world.Water.GetWaterDepthAt(at) <= 0f)
            {
                continue;
            }

            int row = (int)MathF.Round(at.Y / px);
            if (HullWaterline.Shaded(column))
            {
                PixelGround.Block(batch, px, middle + column, row, 1, 1, s_edge);
            }

            if (HullWaterline.Foams(column, scene.Time, scene.Still))
            {
                PixelGround.Block(batch, px, middle + column, row + 1, 1, 1, s_foam.WithAlpha(190));
            }
        }
    }
}
