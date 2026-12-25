// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>What a strip beside an edge covers, in art pixels from the line unless said otherwise.</summary>
internal enum StripKind
{
    /// <summary>From the line into the land, or into the water when negative, as far as the reach.</summary>
    Band,

    /// <summary>From the tile edge to a line that lies in the land: water over land.</summary>
    Flood,

    /// <summary>From a line that lies in the water to the tile edge: land over water.</summary>
    Spit,
}

/// <summary>
/// One strip to paint beside an edge.
/// </summary>
/// <param name="Kind">What it covers.</param>
/// <param name="Sign">For a band: +1 towards the land, -1 towards the water.</param>
/// <param name="Least">For a band: its shortest reach.</param>
/// <param name="Most">For a band: its longest.</param>
/// <param name="Salt">The wave its reach swings on.</param>
/// <param name="Beyond">Art pixels added to the reach.</param>
/// <param name="Caps">Whether it goes on past the ends of the edge, round the corner.</param>
/// <param name="Color">The colours at the two ends of the edge.</param>
/// <param name="Mark">The mark of its vertices.</param>
internal readonly record struct Strip(
    StripKind Kind, int Sign, int Least, int Most, uint Salt, int Beyond, bool Caps, ColorPair Color, float Mark);

/// <summary>
/// Paints a strip beside an edge inside one cell: column by column of art pixels, joining neighbours that cover the same
/// pixels into one rectangle.
/// </summary>
internal static class EdgeStrip
{
    private const float Diagonal = 1.41421356f;

    /// <summary>Paints <paramref name="strip"/> along <paramref name="edge"/>, whose line is <paramref name="line"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void Paint(ChunkMeshBuilder builder, in CellRect cell, in GroundEdge edge, ReadOnlySpan<sbyte> line, in Strip strip)
    {
        float low = edge.Upright ? cell.Top : cell.Left;
        float high = edge.Upright ? cell.Bottom : cell.Right;
        float near = edge.Upright ? cell.Left : cell.Top;
        float far = edge.Upright ? cell.Right : cell.Bottom;
        float past = strip.Caps ? GroundEdge.Cap * ArtPixels.Size : 0f;
        float start = MathF.Max(low, edge.From - past);
        float end = MathF.Min(high, edge.To + past);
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
            if (s1 <= s0 || (outside > 0f && !strip.Caps) ||
                !Cover(in edge, line[column - firstColumn], column, centre, outside, in strip, out float p0, out float p1))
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

    // The span across the edge that one column covers, in world units, lowest first. Every strip runs towards the land
    // (a band into the water: from the water towards the line); nothing where it would run the other way.
    private static bool Cover(
        in GroundEdge edge, int line, int column, float centre, float outside, in Strip strip, out float low, out float high)
    {
        float exact = edge.PerpAt(centre);
        float snapped = ArtPixels.Snap(exact);
        float slope = edge.IsDiagonal ? Diagonal : 1f;
        float step = edge.Inland * ArtPixels.Size;
        float at = snapped + (step * MathF.Round(line * slope));

        // A cut's hypotenuse is a smooth slant: a flood or spit starts one pixel beyond it, so none of it shows.
        float over = edge.IsDiagonal ? step : 0f;
        float from;
        float to;
        switch (strip.Kind)
        {
            case StripKind.Flood:
                (from, to) = (exact - over, outside > 0f ? snapped + (step * Rounded(line, outside)) : at);
                break;
            case StripKind.Spit:
                (from, to) = (outside > 0f ? snapped - (step * Rounded(-line, outside)) : at, exact + over);
                break;
            case StripKind.Band:
            default:
                float reach = ReachAt(in edge, column, exact, outside, in strip);
                float end = snapped + (step * MathF.Round((line + (strip.Sign * reach)) * slope));
                (from, to) = strip.Sign > 0 ? (at, end) : (end, at);
                break;
        }

        low = MathF.Min(from, to);
        high = MathF.Max(from, to);
        return edge.Inland * (to - from) > 0f;
    }

    // Past the end of the edge a flood or a spit rounds off too.
    private static float Rounded(int depth, float outside) =>
        outside < depth ? MathF.Round(MathF.Sqrt((depth * depth) - (outside * outside))) : 0f;

    // Past the end of the edge a band rounds off: it reaches as far as a circle about the end does.
    private static float ReachAt(in GroundEdge edge, int column, float exact, float outside, in Strip strip)
    {
        int pixelX = edge.Upright ? ArtPixels.At(exact) : column;
        int pixelY = edge.Upright ? column : ArtPixels.At(exact);
        float reach = (strip.Least == strip.Most
            ? strip.Least
            : ShoreLine.Reach(pixelX, pixelY, strip.Least, strip.Most, strip.Salt)) + strip.Beyond;
        if (outside <= 0f)
        {
            return reach;
        }

        return outside < reach ? MathF.Sqrt((reach * reach) - (outside * outside)) : 0f;
    }

    private static void Emit(
        ChunkMeshBuilder builder, in GroundEdge edge, in Strip strip, float s0, float s1, float p0, float p1)
    {
        if (s1 <= s0)
        {
            return;
        }

        float length = edge.To - edge.From;
        float t0 = Math.Clamp((s0 - edge.From) / length, 0f, 1f);
        float t1 = Math.Clamp((s1 - edge.From) / length, 0f, 1f);
        Vector2 a = edge.Upright ? new Vector2(p0, s0) : new Vector2(s0, p0);
        Vector2 size = edge.Upright ? new Vector2(p1 - p0, s1 - s0) : new Vector2(s1 - s0, p1 - p0);
        if (strip.Color.From.PackedValue == strip.Color.To.PackedValue)
        {
            builder.AddRectangle(new RectangleF(a.X, a.Y, size.X, size.Y), strip.Color.From, strip.Mark);
            return;
        }

        ColorRgba first = strip.Color.At(t0);
        ColorRgba last = strip.Color.At(t1);
        Vector2 across = edge.Upright ? new Vector2(size.X, 0f) : new Vector2(0f, size.Y);
        Vector2 along = edge.Upright ? new Vector2(0f, size.Y) : new Vector2(size.X, 0f);
        builder.AddTriangle(a, a + along, a + along + across, first, last, last, strip.Mark);
        builder.AddTriangle(a, a + along + across, a + across, first, last, first, strip.Mark);
    }
}
