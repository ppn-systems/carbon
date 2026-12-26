// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>
/// Makes the dark edge of a glyph from its coverage (ADR-146): what solid copies of the glyph at every whole offset inside a
/// square around it would add up to, the copy in its own place left out.
/// </summary>
internal static class GlyphEdge
{
    // What a texel of each coverage leaves open.
    private static readonly float[] s_openBy = OpenByCoverage();

    /// <summary>The width in texels of the edge of a font baked at <paramref name="texelsPerUnit"/>: one layout unit, never
    /// less than one texel.</summary>
    public static float WidthFor(float texelsPerUnit) => MathF.Max(1f, texelsPerUnit);

    /// <summary>The texels an edge cell has on each side beyond the face: the edge itself and one empty texel, so a scaled
    /// edge is not cut.</summary>
    public static int Margin(float width) => (int)MathF.Ceiling(width) + 1;

    /// <summary>The texels of an edge cell along a side of <paramref name="faceSide"/> texels.</summary>
    public static int CellSize(int faceSide, int margin) => faceSide + (margin * 2);

    /// <summary>
    /// Gets the edge of a face bitmap, <see cref="Margin"/> texels wider on each side than the face, row by row from the
    /// top. A width between two whole numbers lies between their edges by the same fraction.
    /// </summary>
    /// <param name="coverage">The coverage of the face, row by row.</param>
    /// <param name="width">Face width.</param>
    /// <param name="height">Face height.</param>
    /// <param name="edgeWidth">Width of the edge in texels, at least one.</param>
    public static byte[] Bake(ReadOnlySpan<byte> coverage, int width, int height, float edgeWidth)
    {
        int margin = Margin(edgeWidth);
        int cellWidth = CellSize(width, margin);
        int cellHeight = CellSize(height, margin);
        int narrow = (int)edgeWidth;
        float fraction = edgeWidth - narrow;

        float[] rows = new float[cellWidth * height * 2];
        float[] edge = new float[cellWidth * cellHeight];
        AddSquare(coverage, width, height, margin, narrow, 1f - fraction, rows, edge);
        if (fraction > 0f)
        {
            AddSquare(coverage, width, height, margin, narrow + 1, fraction, rows, edge);
        }

        byte[] bytes = new byte[edge.Length];
        for (int i = 0; i < edge.Length; i++)
        {
            bytes[i] = (byte)MathF.Round(edge[i] * 255f);
        }

        return bytes;
    }

    // Adds, at the given weight, one minus the product of what the texels of a square around each texel leave open. The
    // square is separable: products along the rows first, then down the columns, a whole row of them at a time.
    private static void AddSquare(
        ReadOnlySpan<byte> coverage,
        int width,
        int height,
        int margin,
        int radius,
        float weight,
        float[] rows,
        float[] edge)
    {
        int cellWidth = CellSize(width, margin);
        Span<float> whole = rows.AsSpan(0, cellWidth * height);
        Span<float> others = rows.AsSpan(cellWidth * height);
        // One row of the face as what each texel leaves open, with nothing around it as far as a square reaches.
        float[] face = new float[cellWidth + (radius * 2)];
        face.AsSpan().Fill(1f);
        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<byte> row = coverage.Slice(y * width, width);
            for (int x = 0; x < width; x++)
            {
                face[x + margin + radius] = s_openBy[row[x]];
            }

            Span<float> without = others.Slice(y * cellWidth, cellWidth);
            without.Fill(1f);
            for (int offset = -radius; offset <= radius; offset++)
            {
                if (offset != 0)
                {
                    Multiply(without, face.AsSpan(radius + offset, cellWidth));
                }
            }

            Span<float> with = whole.Slice(y * cellWidth, cellWidth);
            without.CopyTo(with);
            Multiply(with, face.AsSpan(radius, cellWidth));
        }

        int cellHeight = CellSize(height, margin);
        float[] column = new float[cellWidth];
        for (int cellY = 0; cellY < cellHeight; cellY++)
        {
            int centre = cellY - margin;
            column.AsSpan().Fill(1f);
            for (int at = Math.Max(0, centre - radius); at <= Math.Min(height - 1, centre + radius); at++)
            {
                Multiply(column, (at == centre ? others : whole).Slice(at * cellWidth, cellWidth));
            }

            Span<float> into = edge.AsSpan(cellY * cellWidth, cellWidth);
            for (int x = 0; x < cellWidth; x++)
            {
                into[x] += (1f - column[x]) * weight;
            }
        }
    }

    private static void Multiply(Span<float> values, ReadOnlySpan<float> by)
    {
        int x = 0;
        for (; x <= values.Length - Vector<float>.Count; x += Vector<float>.Count)
        {
            (new Vector<float>(values[x..]) * new Vector<float>(by[x..])).CopyTo(values[x..]);
        }

        for (; x < values.Length; x++)
        {
            values[x] *= by[x];
        }
    }

    private static float[] OpenByCoverage()
    {
        float[] open = new float[256];
        for (int coverage = 0; coverage < open.Length; coverage++)
        {
            open[coverage] = 1f - (coverage / 255f);
        }

        return open;
    }
}
