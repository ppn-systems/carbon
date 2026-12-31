// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>The water that moves over the static, baked terrain meshes: what falls and what breaks on the coast.</summary>
internal static class MovingWater
{
    private const float FaceHeight = 14f;

    /// <summary>
    /// Falling water on every waterfall curtain: droplets sliding down the face, a shimmering foam lip,
    /// and splash rings spreading at the foot.
    /// </summary>
    public static void DrawWaterfalls(
        GeometryBatch batch,
        ReadOnlySpan<ChunkTerrainRenderer.WaterfallEdge> edges,
        float time,
        in ViewBounds view)
    {
        ViewBounds cull = view.Grown(24f);

        for (int e = 0; e < edges.Length; e++)
        {
            ChunkTerrainRenderer.WaterfallEdge edge = edges[e];
            float edgeMinX = MathF.Min(edge.A.X, edge.B.X);
            float edgeMaxX = MathF.Max(edge.A.X, edge.B.X);
            float edgeMinY = MathF.Min(edge.A.Y, edge.B.Y);
            float edgeMaxY = MathF.Max(edge.A.Y, edge.B.Y);
            if (!cull.Overlaps(edgeMinX, edgeMinY, edgeMaxX, edgeMaxY))
            {
                continue;
            }

            Vector2 dir = edge.B - edge.A;
            uint seed = (uint)edge.Seed;

            // Streaks sliding down the curtain, each on its own phase
            for (int i = 0; i < 6; i++)
            {
                float jitter = AmbientAnimator.Hash01(seed, i) - 0.5f;
                float t = ((i + 0.5f) / 6f) + (jitter * 0.1f);
                float phase = AmbientAnimator.Frac((time * 1.9f) + AmbientAnimator.Hash01(seed, i + 10));
                Vector2 p = edge.A + (dir * t) + new Vector2(0f, 1f + (phase * (FaceHeight - 3f)));
                byte alpha = (byte)(230f * (1f - (phase * 0.7f)));
                batch.FillRectangle(new RectangleF(p.X - 1f, p.Y, 2f, 3f + (phase * 2f)), new ColorRgba(235, 250, 255, alpha));
            }

            // Foam lip shimmer: bubbles drifting along the edge
            for (int i = 0; i < 3; i++)
            {
                float t = AmbientAnimator.Frac((time * 0.35f) + (i / 3f) + AmbientAnimator.Hash01(seed, i + 20));
                Vector2 p = edge.A + (dir * t);
                float pulse = 0.5f + (0.5f * MathF.Sin((time * 5f) + i));
                batch.FillRectangle(new RectangleF(p.X - 2f, p.Y - 2f, 4f, 2.5f), new ColorRgba(255, 255, 255, (byte)(140 + (pulse * 100f))));
            }

            // Splash rings at the foot of the fall
            for (int i = 0; i < 2; i++)
            {
                float phase = AmbientAnimator.Frac((time * 1.1f) + (i * 0.5f) + AmbientAnimator.Hash01(seed, 30));
                Vector2 foot = edge.A + (dir * (0.3f + (0.4f * AmbientAnimator.Hash01(seed, 31 + i)))) + new Vector2(0f, FaceHeight + 3f);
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
    /// <param name="view">The part of the world in view.</param>
    public static void DrawShoreFoam(
        GeometryBatch batch,
        ReadOnlySpan<ChunkTerrainRenderer.ShoreSpot> spots,
        float time,
        float tileSize,
        bool stillFoam,
        in ViewBounds view)
    {
        ViewBounds reach = view.Grown(tileSize * 2.5f);
        for (int i = 0; i < spots.Length; i++)
        {
            ChunkTerrainRenderer.ShoreSpot spot = spots[i];
            if (reach.Holds(spot.Centre))
            {
                ShoreFoamRenderer.Draw(batch, in spot, time, tileSize, stillFoam);
            }
        }
    }
}
