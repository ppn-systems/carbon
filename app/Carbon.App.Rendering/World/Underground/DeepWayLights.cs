// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.World.Underground;

/// <summary>
/// The two ways of the underworld (ADR-227 D1): a cold glow breathing out of the shaft, and a warm light falling from above
/// on the ascent. Allocation-free.
/// </summary>
internal static class DeepWayLights
{
    private const float GlowSpan = 150f;

    private static readonly ColorRgba s_below = new(110, 210, 220, 255);
    private static readonly ColorRgba s_above = new(255, 214, 150, 255);

    /// <summary>Draws the ways in view and adds their light.</summary>
    public static void Draw(
        GeometryBatch batch, List<PointLight> lights, ReadOnlySpan<(int Tx, int Ty)> shafts, ReadOnlySpan<(int Tx, int Ty)> ascents,
        float tileSize, in ViewBounds view, float time, bool reduceMotion, bool collectLights)
    {
        CaveExitDaylight.Shine(batch, lights, ascents, tileSize, in view, s_above, 0.9f, time, reduceMotion, collectLights);
        if (!collectLights)
        {
            return;
        }

        ViewBounds near = view.Grown(GlowSpan);
        float breath = reduceMotion ? 0f : MathF.Sin(time * 1.3f);
        foreach ((int tx, int ty) in shafts)
        {
            Vector2 heart = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            if (near.Holds(heart))
            {
                lights.Add(new PointLight(heart, GlowSpan, s_below, 0.75f + (0.15f * breath)));
            }
        }
    }
}
