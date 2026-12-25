// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Shores;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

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
    public static void Draw(GeometryBatch batch, in ChunkTerrainRenderer.RippleSpot spot, float time, float tileSize, bool still)
    {
        ShoreFoamSpot shore = spot.Shore;
        Span<(int From, int Length)> dashes = stackalloc (int, int)[Dashes];
        int count = Layout((uint)spot.Seed, shore.Length, dashes);
        int left = shore.Rects;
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
        for (int i = 0; i < count && left > 0; i += stride)
        {
            int along = shore.Along + dashes[i].From;
            int column = ArtPixels.At(edge.From) + along;
            Vector2 point = edge.PointAt((column + 0.5f) * ArtPixels.Size);
            (float run, float alpha) = still ? (1f, 0.7f) : Wave(Phase(time, point, tileSize));
            if (alpha <= 0.02f)
            {
                continue;
            }

            // The line nearer the water of the dash's two ends, so no part of it lies on the land.
            int line = Math.Min(
                ShoreLine.At(in edge, column, shore.Corners), ShoreLine.At(in edge, column + dashes[i].Length - 1, shore.Corners));
            int offset = line - shore.Out - 1 - (int)MathF.Round(RunPixels * (1f - run));
            left -= Fill(batch, in edge, column, dashes[i].Length, offset, color.WithAlpha((byte)(strength * alpha)), left);
            if (surf && !still && run >= 1f && left > 0)
            {
                left -= Fill(batch, in edge, column, dashes[i].Length, line, s_wet.WithAlpha((byte)(70f * alpha)), left);
            }
        }
    }

    // A dash of one pixel's width, `offset` art pixels from the edge into the land. Along a cut it goes in steps of two
    // pixels. Returns how many rectangles it took, at most `most`.
    private static int Fill(
        GeometryBatch batch, in GroundEdge edge, int column, int length, int offset, ColorRgba color, int most)
    {
        int step = edge.IsDiagonal ? 2 : length;
        int used = 0;
        for (int at = 0; at < length && used < most; at += step)
        {
            int width = Math.Min(step, length - at);
            float along = (column + at) * ArtPixels.Size;
            float perp = ArtPixels.Snap(edge.PerpAt(along + (width * ArtPixels.Size * 0.5f)));
            float slope = edge.IsDiagonal ? 1.41421356f : 1f;
            float from = perp + (edge.Inland * ArtPixels.Size * MathF.Round(offset * slope));
            float low = MathF.Min(from, from + (edge.Inland * ArtPixels.Size));
            float run = width * ArtPixels.Size;
            RectangleF area = edge.Upright
                ? new RectangleF(low, along, ArtPixels.Size, run)
                : new RectangleF(along, low, run, ArtPixels.Size);
            batch.FillRectangle(area, color);
            used++;
        }

        return used;
    }
}
