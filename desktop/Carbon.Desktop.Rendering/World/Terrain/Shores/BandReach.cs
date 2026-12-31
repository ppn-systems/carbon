// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;

namespace Carbon.Desktop.Rendering.World.Terrain.Shores;

/// <summary>How far a band beside an edge goes, column by column of art pixels, and so where its far end lies.</summary>
internal static class BandReach
{
    /// <summary>The columns between two readings of a swinging reach.</summary>
    public const int Block = 8;

    /// <summary>How many columns to each side the far end of a cut's band is held against.</summary>
    public const int Smooth = 4;

    private const float Diagonal = 1.41421356f;

    // Where a straight band ends, in art pixels into the land from the edge. It moves in steps of two, which costs half
    // the rectangles.
    public static int FarEnd(in GroundEdge edge, int line, int column, float outside, in Strip strip, Span<byte> reaches)
    {
        float deep = line + (strip.Sign * At(in edge, column, outside, in strip, reaches));
        return strip.Least == strip.Most ? (int)MathF.Round(deep) : 2 * (int)MathF.Round(deep * 0.5f);
    }

    // The same for a cut's band, column by column, from Smooth before the first to Smooth past the last: each read once.
    public static void ReadFarEnds(
        in GroundEdge edge, ReadOnlySpan<sbyte> lines, int first, int last, in Strip strip, Span<byte> reaches, Span<int> ends)
    {
        for (int column = first - Smooth; column < last + Smooth; column++)
        {
            float centre = (column + 0.5f) * ArtPixels.Size;
            float before = edge.RunsOnFrom ? 0f : edge.From - centre;
            float after = edge.RunsOnTo ? 0f : centre - edge.To;
            float outside = strip.Caps ? MathF.Max(before, after) / ArtPixels.Size : 0f;
            int near = Math.Clamp(column - edge.FirstColumn, 0, lines.Length - 1);
            float reach = At(in edge, column, outside, in strip, reaches) * Diagonal;
            ends[column - first + Smooth] = (int)MathF.Round(lines[near] + (strip.Sign * reach));
        }
    }

    // A cut's far end is held against its neighbours', so that it never steps further than two pixels past the slant.
    public static int Held(ReadOnlySpan<int> around)
    {
        int held = int.MaxValue;
        for (int k = -Smooth; k <= Smooth; k++)
        {
            held = Math.Min(held, around[k + Smooth] + Math.Abs(k));
        }

        return held;
    }

    // Past the end of the edge a band rounds off: it reaches as far as a circle about the end does.
    public static float At(in GroundEdge edge, int column, float outside, in Strip strip, Span<byte> reaches)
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
}
