// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using Carbon.Desktop.Rendering.World.Terrain.Seams;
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
    StripKind Kind, int Sign, int Least, int Most, uint Salt, int Beyond, bool Caps, ColorPair Color, float Mark)
{
    /// <summary>
    /// Gets whether the band is measured from the tile edge instead of the line: a wide soft one on its own side of the
    /// coast, whose near end a flood or a spit covers. It costs far fewer rectangles.
    /// </summary>
    public bool FromEdge { get; init; }
}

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
        SwingingReach swing = default;
        for (int column = first; column < last; column++)
        {
            // A band along a cut goes in steps of a few pixels, wider ones for the soft bands under water; the waterline
            // itself keeps one.
            int wide = !edge.IsDiagonal || strip.Kind != StripKind.Band ? 1 : strip.Sign < 0 && strip.Most >= 8 ? 3 : 2;
            int sampled = wide == 1 ? column : Math.Max(column - (((column % wide) + wide) % wide), firstColumn);
            float centre = (sampled + (wide * 0.5f)) * ArtPixels.Size;
            float outside = MathF.Max(edge.From - centre, centre - edge.To) / ArtPixels.Size;
            float s0 = MathF.Max(column * ArtPixels.Size, low);
            float s1 = MathF.Min((column + 1) * ArtPixels.Size, high);
            // Without caps the strip stops at the ends of the edge, in the middle of a pixel if it must.
            if (!strip.Caps)
            {
                (s0, s1, outside) = (MathF.Max(s0, edge.From), MathF.Min(s1, edge.To), 0f);
            }

            if (s1 <= s0 ||
                !Cover(in edge, line[sampled - firstColumn], sampled, centre, outside, in strip, ref swing, out float p0, out float p1))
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
        int line = SeamLine.Bound + 1;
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
        in GroundEdge edge, int line, int column, float centre, float outside, in Strip strip,
        ref SwingingReach swing, out float low, out float high)
    {
        float exact = edge.PerpAt(centre);
        float snapped = ArtPixels.Snap(exact);
        float slope = edge.IsDiagonal ? Diagonal : 1f;
        float step = edge.Inland * ArtPixels.Size;
        float at = snapped + (step * MathF.Round(line * slope));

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
                (from, to) = (exact - over, outside > 0f ? snapped + (step * Rounded(line, outside)) : at);
                break;
            case StripKind.Spit:
                (from, to) = (outside > 0f ? snapped - (step * Rounded(-line, outside)) : at, exact + over);
                break;
            case StripKind.Band:
            default:
                float reach = ReachAt(in edge, column, exact, outside, in strip, ref swing);
                if (strip.FromEdge)
                {
                    at = snapped;
                    line = 0;
                }

                float deep = (line + (strip.Sign * reach)) * slope;

                // A far end that swings moves in steps of two pixels, which costs half the rectangles.
                float end = strip.Least == strip.Most
                    ? snapped + (step * MathF.Round(deep))
                    : ArtPixels.Snap(exact) + (step * 2f * MathF.Round(deep * 0.5f));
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
    private static float ReachAt(
        in GroundEdge edge, int column, float exact, float outside, in Strip strip, ref SwingingReach swing)
    {
        float reach = strip.Least + strip.Beyond;
        if (strip.Least != strip.Most)
        {
            // The swing is slow, so one reading serves four pixels.
            int block = column & ~3;
            if (!swing.Known || swing.Block != block)
            {
                int pixelX = edge.Upright ? ArtPixels.At(exact) : block;
                int pixelY = edge.Upright ? block : ArtPixels.At(exact);
                swing = new SwingingReach(true, block, ShoreLine.Reach(pixelX, pixelY, strip.Least, strip.Most, strip.Salt));
            }

            reach = swing.Reach + strip.Beyond;
        }

        if (outside <= 0f)
        {
            return reach;
        }

        return outside < reach ? MathF.Sqrt((reach * reach) - (outside * outside)) : 0f;
    }

    private readonly record struct SwingingReach(bool Known, int Block, int Reach);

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
