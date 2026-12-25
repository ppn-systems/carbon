// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.VectorArt.Compilation;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Per-frame animated overlays drawn on top of the static, baked terrain meshes.
/// </summary>
internal static class AmbientAnimator
{
    private static readonly ColorRgba[] s_skyKeys =
    [
        new(96, 122, 190, 255),  // midnight
        new(110, 130, 196, 255), // before dawn
        new(255, 196, 160, 255), // dawn
        new(214, 236, 255, 255), // morning
        new(214, 236, 255, 255), // afternoon
        new(255, 200, 140, 255), // sunset
        new(110, 120, 196, 255), // dusk
        new(96, 122, 190, 255),  // midnight
    ];

    private const float FaceHeight = 14f;

    /// <summary>
    /// Falling water on every waterfall curtain: droplets sliding down the face, a shimmering foam lip,
    /// and splash rings spreading at the foot.
    /// </summary>
    public static void DrawWaterfalls(
        GeometryBatch batch,
        ReadOnlySpan<ChunkTerrainRenderer.WaterfallEdge> edges,
        float time,
        float minX,
        float maxX,
        float minY,
        float maxY)
    {
        float cullMinX = minX - 24f;
        float cullMaxX = maxX + 24f;
        float cullMinY = minY - 24f;
        float cullMaxY = maxY + 24f;

        for (int e = 0; e < edges.Length; e++)
        {
            ChunkTerrainRenderer.WaterfallEdge edge = edges[e];
            float edgeMinX = MathF.Min(edge.A.X, edge.B.X);
            float edgeMaxX = MathF.Max(edge.A.X, edge.B.X);
            float edgeMinY = MathF.Min(edge.A.Y, edge.B.Y);
            float edgeMaxY = MathF.Max(edge.A.Y, edge.B.Y);
            if (edgeMaxX < cullMinX || edgeMinX > cullMaxX || edgeMaxY < cullMinY || edgeMinY > cullMaxY)
            {
                continue;
            }

            Vector2 dir = edge.B - edge.A;
            uint seed = (uint)edge.Seed;

            // Streaks sliding down the curtain, each on its own phase
            for (int i = 0; i < 6; i++)
            {
                float jitter = Hash01(seed, i) - 0.5f;
                float t = ((i + 0.5f) / 6f) + (jitter * 0.1f);
                float phase = Frac((time * 1.9f) + Hash01(seed, i + 10));
                Vector2 p = edge.A + (dir * t) + new Vector2(0f, 1f + (phase * (FaceHeight - 3f)));
                byte alpha = (byte)(230f * (1f - (phase * 0.7f)));
                batch.FillRectangle(new RectangleF(p.X - 1f, p.Y, 2f, 3f + (phase * 2f)), new ColorRgba(235, 250, 255, alpha));
            }

            // Foam lip shimmer: bubbles drifting along the edge
            for (int i = 0; i < 3; i++)
            {
                float t = Frac((time * 0.35f) + (i / 3f) + Hash01(seed, i + 20));
                Vector2 p = edge.A + (dir * t);
                float pulse = 0.5f + (0.5f * MathF.Sin((time * 5f) + i));
                batch.FillRectangle(new RectangleF(p.X - 2f, p.Y - 2f, 4f, 2.5f), new ColorRgba(255, 255, 255, (byte)(140 + (pulse * 100f))));
            }

            // Splash rings at the foot of the fall
            for (int i = 0; i < 2; i++)
            {
                float phase = Frac((time * 1.1f) + (i * 0.5f) + Hash01(seed, 30));
                Vector2 foot = edge.A + (dir * (0.3f + (0.4f * Hash01(seed, 31 + i)))) + new Vector2(0f, FaceHeight + 3f);
                float w = 6f + (phase * 16f);
                batch.DrawRectangle(new RectangleF(foot.X - (w * 0.5f), foot.Y - (phase * 1.5f), w, 2f + (phase * 3f)), new ColorRgba(255, 255, 255, (byte)(170f * (1f - phase))), 1f);
            }
        }
    }

    /// <summary>Draws the foam that breaks on the coast; the light on open water is <c>Water</c>'s.</summary>
    /// <param name="batch">The world geometry batch.</param>
    /// <param name="spots">The chunk's water spots.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="tileSize">Tile size in world units.</param>
    /// <param name="stillFoam">Whether shore foam lies still (the Low preset).</param>
    /// <param name="minX">Visible world minimum X bound.</param>
    /// <param name="maxX">Visible world maximum X bound.</param>
    /// <param name="minY">Visible world minimum Y bound.</param>
    /// <param name="maxY">Visible world maximum Y bound.</param>
    public static void DrawShoreFoam(
        GeometryBatch batch,
        ReadOnlySpan<ChunkTerrainRenderer.RippleSpot> spots,
        float time,
        float tileSize,
        bool stillFoam,
        float minX,
        float maxX,
        float minY,
        float maxY)
    {
        float pad = tileSize * 2.5f;
        for (int i = 0; i < spots.Length; i++)
        {
            ChunkTerrainRenderer.RippleSpot spot = spots[i];
            if (spot.IsShore && spot.Centre.X >= minX - pad && spot.Centre.X <= maxX + pad && spot.Centre.Y >= minY - pad && spot.Centre.Y <= maxY + pad)
            {
                ShoreFoamRenderer.Draw(batch, in spot, time, tileSize, stillFoam);
            }
        }
    }

    /// <summary>
    /// Gets the colour open water reflects at an hour: pale sky blue by day, warm gold around sunset and dawn, cool
    /// moonlit blue at night.
    /// </summary>
    /// <param name="hour">Hour of day, wrapped to 0..24.</param>
    /// <param name="bloodMoon">Blood Moon active strength, 0..1.</param>
    /// <returns>The reflected sky colour (opaque).</returns>
    public static ColorRgba SkyTint(float hour, float bloodMoon = 0f)
    {
        float h = ((hour % 24f) + 24f) % 24f;
        ReadOnlySpan<float> hours = [0f, 5f, 6.5f, 9f, 16.5f, 18.5f, 20.5f, 24f];
        ColorRgba baseSky = s_skyKeys[^1];
        for (int i = 0; i + 1 < hours.Length; i++)
        {
            if (h <= hours[i + 1])
            {
                float t = (h - hours[i]) / (hours[i + 1] - hours[i]);
                ColorRgba a = s_skyKeys[i];
                ColorRgba c = s_skyKeys[i + 1];
                baseSky = new ColorRgba((byte)(a.R + ((c.R - a.R) * t)), (byte)(a.G + ((c.G - a.G) * t)), (byte)(a.B + ((c.B - a.B) * t)), 255);
                break;
            }
        }

        if (bloodMoon <= 0.001f)
        {
            return baseSky;
        }

        float mix = Math.Clamp(bloodMoon, 0f, 1f);
        return new ColorRgba(
            (byte)(baseSky.R + ((148f - baseSky.R) * mix)),
            (byte)(baseSky.G + ((42f - baseSky.G) * mix)),
            (byte)(baseSky.B + ((48f - baseSky.B) * mix)),
            255);
    }

    /// <summary>Fractional part.</summary>
    public static float Frac(float v) => v - MathF.Floor(v);

    /// <summary>Stable pseudo-random value in [0, 1] for a seed and an index.</summary>
    public static float Hash01(uint seed, int i) => VectorArtHash.Hash01(seed, i);
}
