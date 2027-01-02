// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Common;

namespace Carbon.App.Rendering.World.Terrain.Shores.Edges;

/// <summary>
/// The shape of the coast, a pure function of world position: how far the drawn waterline lies from the tile edge, and
/// how far the bands beside it reach. The land bake, the water bake and the foam all ask here, so two chunks agree
/// without knowing each other.
/// </summary>
internal static class ShoreLine
{
    /// <summary>The most art pixels the line goes into the land or into the water.</summary>
    public const int Bound = 3;

    private const float LongPixels = 85f;
    private const float ShortPixels = 40f;
    private const float SwingPixels = 107f;
    private const float SwingRipplePixels = 39f;

    /// <summary>
    /// Gets the line of an edge at a column: art pixels into the land (positive) or into the water, -3 to 3, neighbours
    /// differing by at most 1. Rounded off at a corner that is not cut, and never into the water where the corner of the
    /// edge lies near deep water.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <param name="column">The art pixel along the edge's axis.</param>
    /// <param name="corners">How the edge ends.</param>
    public static int At(in GroundEdge edge, int column, in ShoreCorners corners)
    {
        float along = (column + 0.5f) * ArtPixels.Size;
        Vector2 point = edge.PointAt(along);
        int pixelX = edge.Upright ? ArtPixels.At(point.X) : column;
        int pixelY = edge.Upright ? column : ArtPixels.At(point.Y);
        float t = Math.Clamp((along - edge.From) / (edge.To - edge.From), 0f, 1f);
        float fromStart = (along - edge.From) / ArtPixels.Size;
        float fromEnd = (edge.To - along) / ArtPixels.Size;
        float value = Rounded(Rounded(Raw(pixelX, pixelY), corners.RoundFrom, fromStart), corners.RoundTo, fromEnd);
        float least = corners.FloorFrom + ((corners.FloorTo - corners.FloorFrom) * t);
        return (int)MathF.Round(Math.Clamp(value, least, Bound));
    }

    /// <summary>
    /// Gets how far the waves and the jitter push a coast at an art pixel, -<see cref="Bound"/> to <see cref="Bound"/>:
    /// for a coast that is not drawn edge by edge.
    /// </summary>
    public static float Wave(int pixelX, int pixelY) => Math.Clamp(Raw(pixelX, pixelY), -Bound, Bound);

    /// <summary>
    /// Gets how far, in art pixels from the line, a band ends at an art pixel: between <paramref name="least"/> and
    /// <paramref name="most"/> on its own long wave, so no band stays parallel to a tile edge.
    /// </summary>
    public static int Reach(int pixelX, int pixelY, int least, int most, uint salt)
    {
        float phase = salt % 97u / 97f;
        float along = pixelX + (0.73f * pixelY);
        float across = pixelY - (0.57f * pixelX);
        float wave = (0.72f * Sine((along / SwingPixels) + phase)) + (0.46f * Sine((across / SwingRipplePixels) + (phase * 3f)));
        float share = Math.Clamp(0.5f + (0.56f * wave) + (0.4f * Noise(pixelX, pixelY, 5, salt)), 0f, 1f);
        return least + (int)MathF.Round(share * (most - least));
    }

    /// <summary>Gets a sine of a number of turns.</summary>
    public static float Sine(float turns) => MathF.Sin(turns * MathF.Tau);

    /// <summary>Gets smooth value noise, -1..1, on a lattice of <paramref name="cell"/> art pixels.</summary>
    public static float Noise(int x, int y, int cell, uint salt)
    {
        int cx = x >= 0 ? x / cell : ((x + 1) / cell) - 1;
        int cy = y >= 0 ? y / cell : ((y + 1) / cell) - 1;
        float fx = (x - (cx * cell)) / (float)cell;
        float fy = (y - (cy * cell)) / (float)cell;
        float nw = Value(cx, cy, salt);
        float sw = Value(cx, cy + 1, salt);
        float top = nw + ((Value(cx + 1, cy, salt) - nw) * fx);
        float bottom = sw + ((Value(cx + 1, cy + 1, salt) - sw) * fx);
        return top + ((bottom - top) * fy);
    }

    private static float Raw(int pixelX, int pixelY)
    {
        float along = pixelX + (0.71f * pixelY);
        float across = pixelY - pixelX;
        float drift = 0.2f * Sine(((0.6f * pixelX) - pixelY) / 211f);
        return (1.3f * Sine((along / LongPixels) + drift)) + (1.8f * Sine((across / ShortPixels) - drift)) +
            (0.3f * Noise(pixelX, pixelY, 5, 0x5E02u));
    }

    // At least two pixels round the corner, falling away gently: the larger of two lines that step by one still does.
    private static float Rounded(float line, int turn, float pixelsFromCorner)
    {
        float round = 2f - (MathF.Max(0f, pixelsFromCorner - 0.5f) * 0.45f);
        return turn switch
        {
            > 0 => MathF.Max(line, round),
            < 0 => MathF.Min(line, -round),
            _ => line,
        };
    }

    private static float Value(int x, int y, uint salt) => ((TerrainSurface.Hash(x, y, salt) & 0xFFFF) / 32767.5f) - 1f;
}
