// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics.Weather;

/// <summary>
/// Foam along the coast: a broken line one art pixel wide that runs up to the waterline and dissolves there, one wave
/// travelling along it; on sand it leaves the wet band a shade darker behind it. On the Low preset and with Reduce
/// Motion it lies still and sparser.
/// </summary>
internal static class ShoreFoamRenderer
{
    /// <summary>The most dashes one stretch of coast is laid out in.</summary>
    public const int Dashes = 8;

    private const float RunSeconds = 1.9f;
    private const float FadeSeconds = 1.3f;
    private const int RunPixels = 3;
    private const float WaveTiles = 7f;

    private static readonly ColorRgba s_foam = new(0xEA, 0xF8, 0xFF, 255);
    private static readonly ColorRgba s_grey = new(0xB8, 0xB0, 0xB8, 255);
    private static readonly ColorRgba s_wet = new(0x2A, 0x22, 0x1C, 255);

    /// <summary>
    /// Gets the wave at a moment of its cycle: how much of its run toward the shore is done (0..1, easing out) and how
    /// bright the foam is. It fades in while it starts, then dissolves at the waterline.
    /// </summary>
    /// <param name="phase">Position in the cycle, 0..1.</param>
    public static (float Run, float Alpha) Wave(float phase)
    {
        float seconds = phase * (RunSeconds + FadeSeconds);
        if (seconds < RunSeconds)
        {
            float t = seconds / RunSeconds;
            return (1f - ((1f - t) * (1f - t)), MathF.Min(1f, t * 3f));
        }

        return (1f, Math.Clamp(1f - ((seconds - RunSeconds) / FadeSeconds), 0f, 1f));
    }

    /// <summary>Gets where in its cycle the wave at a point of the coast is; it moves with x + y, so one wave runs along.</summary>
    public static float Phase(float time, Vector2 position, float tileSize) =>
        AmbientAnimator.Frac((time / (RunSeconds + FadeSeconds)) - ((position.X + position.Y) / (tileSize * WaveTiles)));

    /// <summary>
    /// Breaks a stretch of <paramref name="length"/> art pixels into dashes 2 to 8 long with uneven gaps between them;
    /// returns how many.
    /// </summary>
    public static int Layout(uint seed, int length, Span<(int From, int Length)> dashes)
    {
        ShoreRandom random = new(seed);
        int at = random.Next(0, 3);
        int count = 0;
        int gap = 0;
        while (count < dashes.Length && at + 2 <= length)
        {
            int dash = Math.Min(random.Next(2, 8), length - at);
            dashes[count++] = (at, dash);

            // Never the same gap twice running.
            int next = random.Next(2, 5);
            gap = next == gap ? next + 1 : next;
            at += dash + gap;
        }

        return count;
    }

    /// <summary>Draws the foam of one stretch of coast.</summary>
    public static void Draw(GeometryBatch batch, in ChunkTerrainRenderer.ShoreSpot spot, float time, float tileSize, bool still)
    {
        Span<(RectangleF Area, ColorRgba Color)> rects = stackalloc (RectangleF, ColorRgba)[ShoreFoamSpots.RectsPerTile];
        int count = Rects(in spot, time, tileSize, still, rects);
        for (int i = 0; i < count; i++)
        {
            batch.FillRectangle(rects[i].Area, rects[i].Color);
        }
    }

    /// <summary>
    /// Lays out what <see cref="Draw"/> draws at a moment, as many rectangles as the spot may; returns how many. The foam
    /// of every dash comes first: the wet band takes only what is left over.
    /// </summary>
    public static int Rects(
        in ChunkTerrainRenderer.ShoreSpot spot, float time, float tileSize, bool still,
        Span<(RectangleF Area, ColorRgba Color)> rects)
    {
        ShoreFoamSpot shore = spot.Shore;
        Span<(int From, int Length)> dashes = stackalloc (int, int)[Dashes];
        int count = Layout((uint)spot.Seed, shore.Length, dashes);
        int most = Math.Min(shore.Rects, rects.Length);
        bool surf = shore.Foam == ShoreFoam.Surf;
        (ColorRgba color, float strength) = shore.Foam switch
        {
            ShoreFoam.Surf => (s_foam, 235f),
            ShoreFoam.Thin => (s_foam, 118f),
            ShoreFoam.Grey => (s_grey, 165f),
            ShoreFoam.Stones or ShoreFoam.None or _ => (s_foam, 210f),
        };

        // Sparse foam leaves every other dash out: always when still, and on basalt.
        int stride = still || shore.Foam == ShoreFoam.Grey ? 2 : 1;
        GroundEdge edge = shore.Edge;
        int used = 0;
        for (int pass = 0; pass < (surf && !still ? 2 : 1); pass++)
        {
            for (int i = 0; i < count && used < most; i += stride)
            {
                int column = ArtPixels.At(edge.From) + shore.Along + dashes[i].From;
                Vector2 point = edge.PointAt((column + 0.5f) * ArtPixels.Size);
                (float run, float alpha) = still ? (1f, 0.7f) : Wave(Phase(time, point, tileSize));
                if (alpha <= 0.02f || (pass == 1 && run < 1f))
                {
                    continue;
                }

                // The line nearer the water of the dash's two ends, so no part of it lies on the land.
                int line = Math.Min(
                    ShoreLine.At(in edge, column, shore.Corners),
                    ShoreLine.At(in edge, column + dashes[i].Length - 1, shore.Corners));
                int offset = pass == 0 ? line - shore.Out - 1 - (int)MathF.Round(RunPixels * (1f - run)) : line;
                ColorRgba tint = pass == 0 ? color.WithAlpha((byte)(strength * alpha)) : s_wet.WithAlpha((byte)(70f * alpha));
                used += Fill(rects[used..most], in edge, column, dashes[i].Length, offset, tint);
            }
        }

        return used;
    }

    // A dash of one pixel's width, `offset` art pixels from the edge into the land. Along a cut it goes in steps of two
    // pixels. Returns how many rectangles it took, at most as many as there is room for.
    private static int Fill(
        Span<(RectangleF Area, ColorRgba Color)> rects, in GroundEdge edge, int column, int length, int offset, ColorRgba color)
    {
        int step = edge.IsDiagonal ? 2 : length;
        int used = 0;
        for (int at = 0; at < length && used < rects.Length; at += step)
        {
            int width = Math.Min(step, length - at);
            float along = (column + at) * ArtPixels.Size;
            float from = edge.Across(along + (width * ArtPixels.Size * 0.5f), offset);
            float low = MathF.Min(from, from + (edge.Inland * ArtPixels.Size));
            float run = width * ArtPixels.Size;
            rects[used++] = (edge.Upright
                ? new RectangleF(low, along, ArtPixels.Size, run)
                : new RectangleF(along, low, run, ArtPixels.Size), color);
        }

        return used;
    }
}
