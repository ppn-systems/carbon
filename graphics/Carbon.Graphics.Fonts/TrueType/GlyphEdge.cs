// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>
/// Makes the dark edge of a glyph from its coverage (ADR-146): what solid copies of the glyph at every whole offset inside a
/// square around it would add up to, the copy in its own place left out.
/// </summary>
internal static class GlyphEdge
{
    /// <summary>The width in texels of the edge of a font baked at <paramref name="texelsPerUnit"/>: one layout unit, never
    /// less than one texel.</summary>
    public static float WidthFor(float texelsPerUnit) => MathF.Max(1f, texelsPerUnit);

    /// <summary>The texels an edge cell has on each side beyond the face: the edge itself and one empty texel, so a scaled
    /// edge is not cut.</summary>
    public static int Margin(float width) => (int)MathF.Ceiling(width) + 1;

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
        int cellWidth = width + (margin * 2);
        int cellHeight = height + (margin * 2);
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
    // square is separable: products along the rows first, then down the columns.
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
        int cellWidth = width + (margin * 2);
        Span<float> whole = rows.AsSpan(0, cellWidth * height);
        Span<float> others = rows.AsSpan(cellWidth * height);
        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<byte> row = coverage.Slice(y * width, width);
            for (int x = 0; x < cellWidth; x++)
            {
                int centre = x - margin;
                float open = 1f;
                for (int at = Math.Max(0, centre - radius); at <= Math.Min(width - 1, centre + radius); at++)
                {
                    if (at != centre)
                    {
                        open *= 1f - (row[at] / 255f);
                    }
                }

                others[(y * cellWidth) + x] = open;
                whole[(y * cellWidth) + x] = centre >= 0 && centre < width ? open * (1f - (row[centre] / 255f)) : open;
            }
        }

        int cellHeight = height + (margin * 2);
        for (int cellY = 0; cellY < cellHeight; cellY++)
        {
            int centre = cellY - margin;
            int first = Math.Max(0, centre - radius);
            int last = Math.Min(height - 1, centre + radius);
            for (int x = 0; x < cellWidth; x++)
            {
                float open = 1f;
                for (int at = first; at <= last; at++)
                {
                    open *= (at == centre ? others : whole)[(at * cellWidth) + x];
                }

                edge[(cellY * cellWidth) + x] += (1f - open) * weight;
            }
        }
    }
}
