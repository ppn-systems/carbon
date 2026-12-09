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

    /// <summary>
    /// Ripples on open water: pairs of light glints that swell, drift with the current and fade, each on
    /// its own phase so the surface twinkles instead of pulsing in unison.
    /// </summary>
    /// <param name="batch">The world geometry batch.</param>
    /// <param name="spots">The chunk's ripple spots.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="tileSize">Tile size in world units.</param>
    /// <param name="sky">The sky colour the open water reflects (<see cref="SkyTint"/>).</param>
    /// <param name="minX">Visible world minimum X bound.</param>
    /// <param name="maxX">Visible world maximum X bound.</param>
    /// <param name="minY">Visible world minimum Y bound.</param>
    /// <param name="maxY">Visible world maximum Y bound.</param>
    public static void DrawRipples(
        GeometryBatch batch,
        ReadOnlySpan<ChunkTerrainRenderer.RippleSpot> spots,
        float time,
        float tileSize,
        ColorRgba sky,
        float minX,
        float maxX,
        float minY,
        float maxY)
    {
        float pad = tileSize * 2.5f;
        float cullMinX = minX - pad;
        float cullMaxX = maxX + pad;
        float cullMinY = minY - pad;
        float cullMaxY = maxY + pad;

        for (int i = 0; i < spots.Length; i++)
        {
            ChunkTerrainRenderer.RippleSpot spot = spots[i];
            if (spot.Centre.X < cullMinX || spot.Centre.X > cullMaxX || spot.Centre.Y < cullMinY || spot.Centre.Y > cullMaxY)
            {
                continue;
            }

            uint seed = (uint)spot.Seed;
            if (spot.IsShore)
            {
                DrawShoreFoam(batch, in spot, time, tileSize);
                continue;
            }

            if (!spot.IsDeep)
            {
                DrawCaustic(batch, in spot, time, tileSize);
            }

            DrawSheen(batch, in spot, time, tileSize, sky);

            float phase = Frac((time * (0.22f + (Hash01(seed, 1) * 0.12f))) + Hash01(seed, 2));
            float life = MathF.Sin(phase * MathF.PI);
            if (life < 0.05f)
            {
                continue;
            }

            float drift = (phase - 0.5f) * 10f;
            Vector2 c = spot.Centre + new Vector2(((Hash01(seed, 3) - 0.5f) * 18f) + drift, (Hash01(seed, 4) - 0.5f) * 18f);
            float w = 6f + (life * 8f);
            byte a = (byte)(life * (spot.IsDeep ? 70f : 120f));
            ColorRgba glint = spot.IsDeep ? new ColorRgba(150, 190, 230, a) : new ColorRgba(230, 248, 255, a);
            batch.FillRectangle(new RectangleF(c.X - (w * 0.5f), c.Y, w, 1.5f), glint);
            batch.FillRectangle(new RectangleF(c.X - (w * 0.3f) + 4f, c.Y + 4f, w * 0.6f, 1.5f), new ColorRgba(glint.R, glint.G, glint.B, (byte)(a * 0.6f)));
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

    // Open water: a broad, slowly breathing band of reflected sky with a thin specular streak riding its crest.
    private static void DrawSheen(GeometryBatch batch, in ChunkTerrainRenderer.RippleSpot spot, float time, float tileSize, ColorRgba sky)
    {
        uint seed = (uint)spot.Seed;
        float phase = Frac((time * (0.05f + (Hash01(seed, 8) * 0.04f))) + Hash01(seed, 9));
        float life = MathF.Sin(phase * MathF.PI);
        float drift = (phase - 0.5f) * tileSize * 0.8f;
        Vector2 c = spot.Centre + new Vector2(drift, (Hash01(seed, 10) - 0.5f) * tileSize);
        byte band = (byte)(life * (spot.IsDeep ? 30f : 40f));
        batch.FillRadialGradient(c, tileSize * 2.2f, sky.WithAlpha(band), sky.WithAlpha(0), 18, 0.22f);

        float streak = tileSize * (0.6f + (life * 0.7f));
        byte glint = (byte)(life * life * (spot.IsDeep ? 80f : 120f));
        batch.FillRectangle(new RectangleF(c.X - (streak * 0.5f), c.Y - 0.75f, streak, 1.5f), new ColorRgba(255, 252, 240, glint));
    }

    /// <summary>
    /// Gets the lapping wave on a shoreline tile at <paramref name="time"/>: how far the crest has rolled toward the
    /// shore (0 = tile centre, 1 = the waterline) and how bright the foam is. A wave rolls in over the first 60 % of
    /// its cycle, then its wash fades at the waterline; neighbouring tiles are out of step.
    /// </summary>
    /// <param name="seed">The tile's seed.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <returns>The crest position and the foam alpha, 0..1.</returns>
    public static (float Crest, float Alpha) ShoreWave(uint seed, float time)
    {
        float period = 3.2f + (Hash01(seed, 5) * 1.2f);
        float phase = Frac((time / period) + Hash01(seed, 6));
        if (phase < 0.6f)
        {
            float t = phase / 0.6f;
            float crest = 1f - ((1f - t) * (1f - t)); // eases in as it reaches the shore
            return (crest, 0.35f + (0.65f * t));
        }

        return (1f, 1f - ((phase - 0.6f) / 0.4f));
    }

    // A foam crest rolling in along the tile toward the shore, then a fading wash line at the waterline.
    private static void DrawShoreFoam(GeometryBatch batch, in ChunkTerrainRenderer.RippleSpot spot, float time, float tileSize)
    {
        uint seed = (uint)spot.Seed;
        (float crest, float alpha) = ShoreWave(seed, time);
        Vector2 across = new(-spot.ToShore.Y, spot.ToShore.X);
        float half = tileSize * 0.30f;
        Vector2 line = spot.Centre + (spot.ToShore * (crest * tileSize * 0.38f));
        float wobble = MathF.Sin((time * 2.1f) + Hash01(seed, 7)) * 0.9f;
        Vector2 a = line - (across * half) + (spot.ToShore * wobble);
        Vector2 b = line + (across * half) - (spot.ToShore * wobble);
        batch.DrawLine(a, b, new ColorRgba(240, 252, 255, (byte)(115f * alpha)), 1.5f);

        // Bubbly trail a little behind the crest.
        Vector2 trail = line - (spot.ToShore * 3.5f);
        batch.DrawLine(trail - (across * half * 0.65f), trail + (across * half * 0.55f), new ColorRgba(220, 244, 250, (byte)(56f * alpha)), 1.0f);
    }

    // Shallow water: soft horizontal sunlight glints drifting across the bottom.
    private static void DrawCaustic(GeometryBatch batch, in ChunkTerrainRenderer.RippleSpot spot, float time, float tileSize)
    {
        uint seed = (uint)spot.Seed;
        for (int k = 0; k < 2; k++)
        {
            float drift = MathF.Sin((time * (0.45f + (k * 0.14f))) + (Hash01(seed, 40 + k) * MathF.Tau)) * tileSize * 0.20f;
            float offsetY = ((Hash01(seed, 45 + k) - 0.5f) * tileSize * 0.45f) + (k == 0 ? -3f : 3.5f);
            float pulse = 0.5f + (0.5f * MathF.Sin((time * 1.6f) + k + Hash01(seed, 50)));
            float len = 5f + (Hash01(seed, 55 + k) * 3f);
            byte alpha = (byte)(18f + (26f * pulse));
            batch.FillRectangle(new RectangleF(spot.Centre.X + drift - (len * 0.5f), spot.Centre.Y + offsetY, len, 1.4f), new ColorRgba(225, 250, 255, alpha));
        }
    }

    /// <summary>Fractional part.</summary>
    public static float Frac(float v) => v - MathF.Floor(v);

    /// <summary>Stable pseudo-random value in [0, 1] for a seed and an index.</summary>
    public static float Hash01(uint seed, int i) => VectorArtHash.Hash01(seed, i);
}
