// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>
/// Scan-converts the edges of a glyph into an anti-aliased coverage bitmap. The working buffers are reused, so it is not safe
/// to share between threads.
/// </summary>
internal sealed class GlyphCoverage
{
    // A pixel is sampled on a square of this many points a side.
    private const int SubSamples = 1 << SubShift;
    private const int SubShift = 2;
    private const float SubStep = 1f / SubSamples;

    private ScanEdge[] _edges = [];
    private ScanEdge[] _rowEdges = [];
    private Crossing[] _crossings = [];
    private byte[] _rowHits = [];

    /// <summary>Gets the coverage of each pixel of a bitmap, row by row from the top, under the non-zero rule.</summary>
    /// <param name="edges">The edges of the glyph in font units.</param>
    /// <param name="gx0">Left edge of the bitmap in pixels from the pen.</param>
    /// <param name="gy1">Top edge of the bitmap in pixels above the baseline.</param>
    /// <param name="width">Bitmap width.</param>
    /// <param name="height">Bitmap height.</param>
    /// <param name="scale">Pixels per font unit.</param>
    public byte[] Rasterize(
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

        this.Reserve(edges.Length, width);
        int edgeCount = this.LoadEdges(edges);
        float invScale = 1f / scale;
        Span<byte> rowHits = _rowHits.AsSpan(0, width);

        for (int py = 0; py < height; py++)
        {
            float highest = SampleY(gy1, py, 0, invScale);
            float lowest = SampleY(gy1, py, SubSamples - 1, invScale);
            int rowEdgeCount = this.SelectRowEdges(edgeCount, lowest, highest);
            if (rowEdgeCount < 2)
            {
                continue;
            }

            rowHits.Clear();
            for (int sy = 0; sy < SubSamples; sy++)
            {
                int crossingCount = this.Cross(rowEdgeCount, SampleY(gy1, py, sy, invScale));
                AddSpans(_crossings.AsSpan(0, crossingCount), gx0, scale, rowHits);
            }

            WriteRow(rowHits, alpha.AsSpan(py * width, width));
        }

        return alpha;
    }

    // The height in font units of one row of samples; a higher row index is lower in the glyph.
    private static float SampleY(int gy1, int py, int sy, float invScale) =>
        (gy1 - (py + (sy * SubStep) + (SubStep * 0.5f))) * invScale;

    private void Reserve(int edgeCount, int width)
    {
        if (_edges.Length < edgeCount)
        {
            int capacity = Math.Max(edgeCount, _edges.Length * 2);
            _edges = new ScanEdge[capacity];
            _rowEdges = new ScanEdge[capacity];
            _crossings = new Crossing[capacity];
        }

        if (_rowHits.Length < width)
        {
            _rowHits = new byte[Math.Max(width, _rowHits.Length * 2)];
        }
    }

    // Keeps the edges that are not horizontal, each from its lower end, with the way it winds.
    private int LoadEdges(ReadOnlySpan<OutlineEdge> edges)
    {
        int count = 0;
        for (int i = 0; i < edges.Length; i++)
        {
            OutlineEdge e = edges[i];
            if (e.A.Y < e.B.Y)
            {
                _edges[count++] = new ScanEdge(e.A.Y, e.B.Y, e.A.X, (e.B.X - e.A.X) / (e.B.Y - e.A.Y), 1);
            }
            else if (e.B.Y < e.A.Y)
            {
                _edges[count++] = new ScanEdge(e.B.Y, e.A.Y, e.B.X, (e.A.X - e.B.X) / (e.A.Y - e.B.Y), -1);
            }
        }

        return count;
    }

    // The edges that some row of samples between the two heights can cross, in their order.
    private int SelectRowEdges(int edgeCount, float lowest, float highest)
    {
        int count = 0;
        for (int i = 0; i < edgeCount; i++)
        {
            ScanEdge e = _edges[i];
            if (e.MinY <= highest && lowest < e.MaxY)
            {
                _rowEdges[count++] = e;
            }
        }

        return count;
    }

    // Where the edges of the row cross one height, left to right; crossings at one place keep the order of their edges.
    private int Cross(int rowEdgeCount, float y)
    {
        int count = 0;
        for (int i = 0; i < rowEdgeCount; i++)
        {
            ScanEdge e = _rowEdges[i];
            if (e.MinY <= y && y < e.MaxY)
            {
                float x = e.XAtMinY + ((y - e.MinY) * e.DxPerY);
                int at = count++;
                for (; at > 0 && _crossings[at - 1].X > x; at--)
                {
                    _crossings[at] = _crossings[at - 1];
                }

                _crossings[at] = new Crossing(x, e.Dir);
            }
        }

        return count;
    }

    // Counts the samples of one height that lie inside the outline, pixel by pixel.
    private static void AddSpans(ReadOnlySpan<Crossing> crossings, int gx0, float scale, Span<byte> rowHits)
    {
        int winding = 0;
        float spanStartX = 0f;
        for (int i = 0; i < crossings.Length; i++)
        {
            Crossing c = crossings[i];
            int nextWinding = winding + c.Dir;
            if (winding == 0 && nextWinding != 0)
            {
                spanStartX = c.X;
            }
            else if (winding != 0 && nextWinding == 0)
            {
                AddSpan(((spanStartX * scale) - gx0) * SubSamples, ((c.X * scale) - gx0) * SubSamples, rowHits);
            }

            winding = nextWinding;
        }
    }

    // Adds the samples whose middles lie strictly between two places, both in samples from the left of the bitmap.
    private static void AddSpan(float from, float to, Span<byte> rowHits)
    {
        int first = Math.Max(0, (int)MathF.Floor(from - 0.5f) + 1);
        int last = Math.Min((rowHits.Length * SubSamples) - 1, (int)MathF.Ceiling(to - 0.5f) - 1);
        if (first > last)
        {
            return;
        }

        int firstPixel = first >> SubShift;
        int lastPixel = last >> SubShift;
        if (firstPixel == lastPixel)
        {
            rowHits[firstPixel] += (byte)(last - first + 1);
            return;
        }

        rowHits[firstPixel] += (byte)(SubSamples - (first & (SubSamples - 1)));
        for (int px = firstPixel + 1; px < lastPixel; px++)
        {
            rowHits[px] += SubSamples;
        }

        rowHits[lastPixel] += (byte)((last & (SubSamples - 1)) + 1);
    }

    // Turns the hits of a row of pixels into coverage; what is all but full counts as full.
    private static void WriteRow(ReadOnlySpan<byte> rowHits, Span<byte> alpha)
    {
        for (int px = 0; px < rowHits.Length; px++)
        {
            int coverage = rowHits[px] * 255 / (SubSamples * SubSamples);
            alpha[px] = coverage >= 245 ? byte.MaxValue : (byte)coverage;
        }
    }

    private readonly record struct ScanEdge(float MinY, float MaxY, float XAtMinY, float DxPerY, int Dir);

    private readonly record struct Crossing(float X, int Dir);
}
