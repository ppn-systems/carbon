// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>Scan-converts the edges of a glyph into an anti-aliased coverage bitmap.</summary>
internal static class GlyphCoverage
{
    /// <summary>Gets the coverage of each pixel of a bitmap, row by row from the top, under the non-zero rule.</summary>
    /// <param name="edges">The edges of the glyph in font units.</param>
    /// <param name="gx0">Left edge of the bitmap in pixels from the pen.</param>
    /// <param name="gy1">Top edge of the bitmap in pixels above the baseline.</param>
    /// <param name="width">Bitmap width.</param>
    /// <param name="height">Bitmap height.</param>
    /// <param name="scale">Pixels per font unit.</param>
    public static byte[] Rasterize(
        ReadOnlySpan<OutlineEdge> edges,
        int gx0,
        int gy1,
        int width,
        int height,
        float scale)
    {
        byte[] alpha = new byte[width * height];
        if (edges.Length == 0 || width <= 0 || height <= 0)
        {
            return alpha;
        }

        const int subSamples = 4;
        float invScale = 1f / scale;
        const float subStep = 1f / subSamples;
        const float halfSub = subStep * 0.5f;

        // Precompute scanline edge equations once per glyph (only non-horizontal edges were added).
        ScanEdge[] scanEdgesArray = edges.Length <= 128 ? [] : new ScanEdge[edges.Length];
        Span<ScanEdge> scanEdges = edges.Length <= 128 ? stackalloc ScanEdge[128] : scanEdgesArray;
        int scanEdgeCount = 0;
        for (int i = 0; i < edges.Length; i++)
        {
            OutlineEdge e = edges[i];
            if (e.A.Y < e.B.Y)
            {
                scanEdges[scanEdgeCount++] = new ScanEdge(e.A.Y, e.B.Y, e.A.X, (e.B.X - e.A.X) / (e.B.Y - e.A.Y), 1);
            }
            else if (e.B.Y < e.A.Y)
            {
                scanEdges[scanEdgeCount++] = new ScanEdge(e.B.Y, e.A.Y, e.B.X, (e.A.X - e.B.X) / (e.A.Y - e.B.Y), -1);
            }
        }

        if (scanEdgeCount == 0)
        {
            return alpha;
        }

        int totalSubWidth = width * subSamples;
        byte[] rowHitsHeap = width <= 256 ? [] : new byte[width];
        Span<byte> rowHits = width <= 256 ? stackalloc byte[width] : rowHitsHeap;

        int maxCrossings = scanEdgeCount;
        Crossing[] crossingsHeap = maxCrossings <= 128 ? [] : new Crossing[maxCrossings];
        Span<Crossing> crossings = maxCrossings <= 128 ? stackalloc Crossing[128] : crossingsHeap;

        for (int py = 0; py < height; py++)
        {
            rowHits[..width].Clear();

            for (int sy = 0; sy < subSamples; sy++)
            {
                float sampleFontY = (gy1 - (py + (sy * subStep) + halfSub)) * invScale;
                int crossingCount = 0;

                for (int i = 0; i < scanEdgeCount; i++)
                {
                    ScanEdge e = scanEdges[i];
                    if (e.MinY <= sampleFontY && sampleFontY < e.MaxY)
                    {
                        float x = e.XAtMinY + ((sampleFontY - e.MinY) * e.DxPerY);
                        crossings[crossingCount++] = new Crossing(x, e.Dir);
                    }
                }

                if (crossingCount < 2)
                {
                    continue;
                }

                // Insertion sort: very small crossing counts (typically 2-8 per scanline).
                for (int i = 1; i < crossingCount; i++)
                {
                    Crossing key = crossings[i];
                    int j = i - 1;
                    while (j >= 0 && crossings[j].X > key.X)
                    {
                        crossings[j + 1] = crossings[j];
                        j--;
                    }

                    crossings[j + 1] = key;
                }

                int winding = 0;
                float spanStartX = 0f;
                for (int i = 0; i < crossingCount; i++)
                {
                    Crossing c = crossings[i];
                    int nextWinding = winding + c.Dir;
                    if (winding == 0 && nextWinding != 0)
                    {
                        spanStartX = c.X;
                    }
                    else if (winding != 0 && nextWinding == 0)
                    {
                        float uStart = (((spanStartX * scale) - gx0) * subSamples) - 0.5f;
                        float uEnd = (((c.X * scale) - gx0) * subSamples) - 0.5f;
                        int sStart = Math.Max(0, (int)MathF.Floor(uStart) + 1);
                        int sEnd = Math.Min(totalSubWidth - 1, (int)MathF.Ceiling(uEnd) - 1);
                        for (int s = sStart; s <= sEnd; s++)
                        {
                            rowHits[s >> 2]++;
                        }
                    }

                    winding = nextWinding;
                }
            }

            int rowBase = py * width;
            for (int px = 0; px < width; px++)
            {
                int hits = rowHits[px];
                if (hits > 0)
                {
                    int cov = hits * 255 / (subSamples * subSamples);
                    alpha[rowBase + px] = cov >= 245 ? (byte)255 : (byte)cov;
                }
            }
        }

        return alpha;
    }

    private readonly record struct ScanEdge(float MinY, float MaxY, float XAtMinY, float DxPerY, int Dir);

    private readonly record struct Crossing(float X, int Dir);
}
