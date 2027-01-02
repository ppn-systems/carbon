// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Camera;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.World.Underground;

/// <summary>
/// The two ways of the underworld (ADR-227 D1): a cold glow and pale motes breathing out of the shaft, and a cold pale light from far above
/// on the ascent. Allocation-free.
/// </summary>
internal static class DeepWayLights
{
    private const float GlowSpan = 150f;
    private const int Motes = 22;
    private const float MouthHalfWidth = 14f;
    private const float Rise = 58f;
    private const float Cell = 1.5f;

    private static readonly ColorRgba s_below = new(110, 210, 220, 255);
    private static readonly ColorRgba s_mote = new(205, 248, 246, 255);
    private static readonly ColorRgba s_above = new(190, 206, 232, 255);

    /// <summary>Draws the ways in view and adds their light.</summary>
    public static void Draw(
        GeometryBatch batch, List<PointLight> lights, ReadOnlySpan<(int Tx, int Ty)> shafts, ReadOnlySpan<(int Tx, int Ty)> ascents,
        float tileSize, in ViewBounds view, float time, bool reduceMotion, bool collectLights)
    {
        CaveExitDaylight.Shine(batch, lights, ascents, tileSize, in view, s_above, 0.7f, time, reduceMotion, collectLights);
        ViewBounds near = view.Grown(GlowSpan);
        float clock = reduceMotion ? 0f : time;
        float breath = reduceMotion ? 0f : MathF.Sin(time * 1.3f);
        for (int i = 0; i < shafts.Length; i++)
        {
            (int tx, int ty) = shafts[i];
            Vector2 heart = new((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize);
            if (!near.Holds(heart))
            {
                continue;
            }

            Breath(batch, heart, clock, i);
            if (collectLights)
            {
                lights.Add(new PointLight(heart, GlowSpan, s_below, 0.75f + (0.15f * breath)));
            }
        }
    }

    // The cold air coming up the shaft: pale motes that lift out of the mouth, drift aside and are gone.
    private static void Breath(GeometryBatch batch, Vector2 heart, float time, int shaft)
    {
        for (int i = 0; i < Motes; i++)
        {
            int seed = (shaft * Motes) + i;
            float rise = ((time * float.Lerp(0.18f, 0.32f, AmbientAnimator.Hash01(1423u, seed))) + AmbientAnimator.Hash01(1427u, seed)) % 1f;
            float aside = ((AmbientAnimator.Hash01(1429u, seed) * 2f) - 1f) * MouthHalfWidth;
            float drift = MathF.Sin((rise * MathF.Tau) + seed) * 2.5f;
            Vector2 cell = WildPixels.Snap(heart + new Vector2(aside + drift, 2f - (rise * Rise)), Cell);
            float size = i % 3 == 0 ? Cell * 3f : Cell * 2f;
            byte alpha = (byte)(MathF.Sin(rise * MathF.PI) * 235f);
            batch.FillRectangle(new RectangleF(cell.X, cell.Y, size, size), s_mote with { A = alpha });
        }
    }
}
