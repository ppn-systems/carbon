// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// The water at a hull: its shadow with a hard edge, the ring of a boat at rest or just boarded, and the line of light
/// cells where the water touches the planks.
/// </summary>
internal static class BoatWaterPainter
{
    private const float RingEvery = 2.6f;
    private const float RingLasts = 1.3f;
    private const int Runs = 7;

    private static readonly ColorRgba s_shade = new(18, 22, 40, 90);
    private static readonly ColorRgba s_foam = new(222, 240, 255, 215);

    /// <summary>Draws the shadow and the rings, under the hull.</summary>
    public static void DrawUnder(GeometryBatch batch, in BoatScene scene, bool detailed)
    {
        (Vector2 centre, float across, float along) = BoatShape.Footprint(in scene);
        centre.Y += 2f;
        PixelGround.Disk(batch, centre, across, along, s_shade.WithAlpha((byte)(s_shade.A * scene.Boarding.Rise)));
        if (!detailed || scene.Still)
        {
            return;
        }

        if (scene.Boarding.Ring >= 0f)
        {
            float spread = 0.6f + (0.8f * scene.Boarding.Ring);
            BrokenRing(batch, centre, across * spread, along * spread * 1.3f, s_foam.WithAlpha((byte)(215f * (1f - scene.Boarding.Ring))), 0f);
        }
        else if (scene.Underway <= 0.05f)
        {
            float age = (scene.Time + (scene.Key % 5 * 0.4f)) % RingEvery;
            if (age < RingLasts)
            {
                float p = age / RingLasts;
                BrokenRing(batch, centre, across + 2f + (p * 7f), (along * 1.25f) + 2f + (p * 4f), s_foam.WithAlpha((byte)(150f * (1f - p))), 0.4f);
            }
        }
    }

    /// <summary>Draws the light cells along the near side of the hull, over it.</summary>
    public static void DrawTouching(GeometryBatch batch, in BoatScene scene)
    {
        if (scene.Boarding.Rise < 1f)
        {
            return;
        }

        (Vector2 centre, float across, float along) = BoatShape.Footprint(in scene);
        centre.Y += 2f;
        float creep = scene.Still ? 0f : MathF.Floor(scene.Time * 3f) % 2f * 0.14f;
        for (int i = 0; i < Runs; i++)
        {
            // Runs of light with gaps between them, on the lower half only: the far side is hidden by the hull.
            float from = 0.15f + (i * ((MathF.PI - 0.3f) / Runs)) + creep;
            PixelGround.Arc(batch, centre, across - 1f, along, from, i % 3 == 1 ? 0.14f : 0.26f, s_foam.WithAlpha((byte)(i % 2 == 0 ? 190 : 120)));
        }
    }

    private static void BrokenRing(GeometryBatch batch, Vector2 centre, float rx, float ry, ColorRgba color, float turn)
    {
        for (int i = 0; i < Runs; i++)
        {
            PixelGround.Arc(batch, centre, rx, ry, turn + (i * (MathF.Tau / Runs)), 0.45f, color);
        }
    }
}
