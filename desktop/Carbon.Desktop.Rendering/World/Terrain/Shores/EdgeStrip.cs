// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>
/// Paints a strip beside an edge inside one cell: column by column of art pixels, joining neighbours that cover the same
/// pixels into one rectangle.
/// </summary>
internal static class EdgeStrip
{
    /// <summary>The columns between two readings of a swinging reach.</summary>
    public const int Block = 8;

    // How many columns to each side the far end of a cut's band is held against.
    private const int Smooth = 4;

    private const float Diagonal = 1.41421356f;

    /// <summary>
    /// Paints <paramref name="strip"/> along <paramref name="edge"/>, whose line is <paramref name="line"/>. A swinging
    /// reach worked out for one cell is kept in <paramref name="reaches"/> for the next (zeroed, one per <see cref="Block"/> columns).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void Paint(ChunkMeshBuilder builder, in CellRect cell, in GroundEdge edge, ReadOnlySpan<sbyte> line, in Strip strip, Span<byte> reaches = default)
    {
        float low = edge.Upright ? cell.Top : cell.Left;
        float high = edge.Upright ? cell.Bottom : cell.Right;
        float near = edge.Upright ? cell.Left : cell.Top;
        float far = edge.Upright ? cell.Right : cell.Bottom;
        // An edge that runs on into the next tile needs no cap there: the next one draws it.
        if (!Reaches(in edge, in strip, near, far))
        {
            return;
        }

        float past = strip.Caps ? GroundEdge.Cap * ArtPixels.Size : 0f;
        float start = MathF.Max(low, edge.From - (edge.RunsOnFrom ? 0f : past));
        float end = MathF.Min(high, edge.To + (edge.RunsOnTo ? 0f : past));
        if (end <= start)
        {
            return;
        }

        int firstColumn = edge.FirstColumn;
        int first = Math.Max(ArtPixels.At(start), firstColumn);
        int last = Math.Min((int)MathF.Ceiling(end / ArtPixels.Size), firstColumn + line.Length);

        float runStart = 0f;
        float runEnd = 0f;
        float runNear = 0f;
        float runFar = 0f;
        for (int column = first; column < last; column++)
        {
            float centre = (column + 0.5f) * ArtPixels.Size;
            float outside = MathF.Max(edge.From - centre, centre - edge.To) / ArtPixels.Size;
            float s0 = MathF.Max(column * ArtPixels.Size, low);
            float s1 = MathF.Min((column + 1) * ArtPixels.Size, high);
            // Without caps the strip stops at the ends of the edge, in the middle of a pixel if it must.
            if (!strip.Caps)
            {
                (s0, s1, outside) = (MathF.Max(s0, edge.From), MathF.Min(s1, edge.To), 0f);
            }

            if (s1 <= s0 || !Cover(in edge, line, column, centre, outside, in strip, reaches, out float p0, out float p1))
            {
                continue;
            }

            p0 = MathF.Max(p0, near);
            p1 = MathF.Min(p1, far);
            if (p1 <= p0)
            {
                continue;
            }

            if (p0 == runNear && p1 == runFar && s0 <= runEnd + 0.01f && runEnd > runStart)
            {
                runEnd = s1;
                continue;
            }

            Emit(builder, in edge, in strip, runStart, runEnd, runNear, runFar);
            (runStart, runEnd, runNear, runFar) = (s0, s1, p0, p1);
        }

        Emit(builder, in edge, in strip, runStart, runEnd, runNear, runFar);
    }

    // Whether any of the strip lies between near and far across the edge: it goes from a line at most a seam's depth
    // from the edge as far as its reach, to the one side or the other.
    private static bool Reaches(in GroundEdge edge, in Strip strip, float near, float far)
    {
        int line = GroundEdge.DeepestLine + 1;
        int reach = strip.Kind == StripKind.Band ? strip.Most + strip.Beyond + 3 : 0;
        int toLand = line + (strip.Sign > 0 ? reach : 0);
        int toWater = line + (strip.Sign < 0 ? reach : 0);
        float low = MathF.Min(edge.PerpFrom, edge.PerpTo) - ((edge.Inland > 0 ? toWater : toLand) * ArtPixels.Size);
        float high = MathF.Max(edge.PerpFrom, edge.PerpTo) + ((edge.Inland > 0 ? toLand : toWater) * ArtPixels.Size);
        return high > near && low < far;
    }

    // The span across the edge that one column covers, in world units, lowest first. Every strip runs towards the land
    // (a band into the water: from the water towards the line); nothing where it would run the other way.
    private static bool Cover(
        in GroundEdge edge, ReadOnlySpan<sbyte> lines, int column, float centre, float outside, in Strip strip,
        Span<byte> reaches, out float low, out float high)
    {
        float exact = edge.PerpAt(centre);
        float step = edge.Inland * ArtPixels.Size;
        int line = lines[column - edge.FirstColumn];
        float at = edge.Across(centre, line);

        // A cut's hypotenuse is a smooth slant: a flood or spit starts one pixel beyond it, so none of it shows.
        float over = edge.IsDiagonal ? step : 0f;
        // Past the end of the edge a flood or a spit goes on only as far as it rounds off.
        if (outside > 0f && strip.Kind != StripKind.Band && Rounded(strip.Kind == StripKind.Flood ? line : -line, outside) <= 0f)
        {
            (low, high) = (0f, 0f);
            return false;
        }

        float from;
        float to;
        switch (strip.Kind)
        {
            case StripKind.Flood:
                (from, to) = (exact - over, outside > 0f ? edge.Across(centre, Rounded(line, outside)) : at);
                break;
            case StripKind.Spit:
                (from, to) = (outside > 0f ? edge.Across(centre, -Rounded(-line, outside)) : at, exact + over);
                break;
            case StripKind.Band:
            default:
                if (outside > 0f && ReachAt(in edge, column, outside, in strip, reaches) <= 0f)
                {
                    (low, high) = (0f, 0f);
                    return false;
                }

                // The far end follows the drawn line, wherever the near one is.
                float end = edge.Across(centre, FarEnd(in edge, lines, column, outside, in strip, reaches));
                if (strip.FromEdge)
                {
                    at = exact;
                }

                (from, to) = strip.Sign > 0 ? (at, end) : (end, at);
                break;
        }

        low = MathF.Min(from, to);
        high = MathF.Max(from, to);
        return edge.Inland * (to - from) > 0f;
    }

    // Where a band ends, in art pixels into the land from the edge. A straight one moves in steps of two, which costs
    // half the rectangles; a cut one is held so that it never steps further than that past its own slant.
    private static int FarEnd(
        in GroundEdge edge, ReadOnlySpan<sbyte> lines, int column, float outside, in Strip strip, Span<byte> reaches)
    {
        if (!edge.IsDiagonal)
        {
            float deep = lines[column - edge.FirstColumn] + (strip.Sign * ReachAt(in edge, column, outside, in strip, reaches));
            return strip.Least == strip.Most ? (int)MathF.Round(deep) : 2 * (int)MathF.Round(deep * 0.5f);
        }

        int held = int.MaxValue;
        for (int k = -Smooth; k <= Smooth; k++)
        {
            int near = Math.Clamp(column + k - edge.FirstColumn, 0, lines.Length - 1);
            float reach = ReachAt(in edge, column + k, outside, in strip, reaches) * Diagonal;
            held = Math.Min(held, (int)MathF.Round(lines[near] + (strip.Sign * reach)) + Math.Abs(k));
        }

        return held;
    }

    // Past the end of the edge a flood or a spit rounds off too.
    private static float Rounded(int depth, float outside) =>
        outside < depth ? MathF.Round(MathF.Sqrt((depth * depth) - (outside * outside))) : 0f;

    // Past the end of the edge a band rounds off: it reaches as far as a circle about the end does.
    private static float ReachAt(in GroundEdge edge, int column, float outside, in Strip strip, Span<byte> reaches)
    {
        float reach = strip.Least + strip.Beyond;
        if (strip.Least != strip.Most)
        {
            // The swing is slow: it is read every eight columns and runs straight between.
            int block = column & ~(Block - 1);
            float t = (column - block) / (float)Block;
            float here = Swing(in edge, block, in strip, reaches);
            reach = here + ((Swing(in edge, block + Block, in strip, reaches) - here) * t) + strip.Beyond;
        }

        if (outside <= 0f)
        {
            return reach;
        }

        return outside < reach ? MathF.Sqrt((reach * reach) - (outside * outside)) : 0f;
    }

    // One reading per block, whichever cell or neighbour asks.
    private static int Swing(in GroundEdge edge, int block, in Strip strip, Span<byte> reaches)
    {
        int slot = (block - (edge.FirstColumn & ~(Block - 1))) / Block;
        bool kept = (uint)slot < (uint)reaches.Length;
        if (kept && reaches[slot] != 0)
        {
            return reaches[slot] - 1;
        }

        // Carried on past the ends, so the next tile's edge reads the same.
        float slope = (edge.PerpTo - edge.PerpFrom) / (edge.To - edge.From);
        int perp = ArtPixels.At(edge.PerpFrom + (slope * (((block + 0.5f) * ArtPixels.Size) - edge.From)));
        int reach = ShoreLine.Reach(edge.Upright ? perp : block, edge.Upright ? block : perp, strip.Least, strip.Most, strip.Salt);
        if (kept)
        {
            reaches[slot] = (byte)(reach + 1);
        }

        return reach;
    }

    private static void Emit(
        ChunkMeshBuilder builder, in GroundEdge edge, in Strip strip, float s0, float s1, float p0, float p1)
    {
        if (s1 <= s0)
        {
            return;
        }

        // One colour a rectangle: the ground changes too slowly along a tile for a gradient to show.
        float middle = Math.Clamp((((s0 + s1) * 0.5f) - edge.From) / (edge.To - edge.From), 0f, 1f);
        RectangleF area = edge.Upright ? new RectangleF(p0, s0, p1 - p0, s1 - s0) : new RectangleF(s0, p0, s1 - s0, p1 - p0);
        builder.AddRectangle(area, strip.Color.At(middle), strip.Mark);
    }
}
