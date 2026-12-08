// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>
/// Extracts simple and compound TrueType glyph contours from <c>glyf</c>/<c>loca</c> tables,
/// flattens quadratic Bézier curves, and scan-converts outlines into anti-aliased alpha coverage bitmaps.
/// </summary>
internal sealed class TrueTypeGlyphRasterizer
{
    private readonly List<EdgeSegment> _edges = new(64);
    private readonly List<int> _endPoints = new(8);
    private readonly List<byte> _flags = new(64);
    private readonly List<Vector2> _points = new(64);
    private readonly List<Vector2> _flattened = new(64);

    public TrueTypeGlyphBitmap RasterizeGlyph(
        TrueTypeTableReader face,
        int codePoint,
        int glyphId,
        float pixelSize,
        float baselinePx,
        float spaceAdvance)
    {
        float scale = pixelSize / face.UnitsPerEm;
        float advance = face.ReadAdvanceWidth(glyphId) * scale;
        bool isCombiningMark = UnicodeGlyphRanges.CombiningDiacriticalMarks.Contains(codePoint);
        float finalAdvance = isCombiningMark ? MathF.Max(0f, advance) : MathF.Max(1f, advance);

        if (codePoint == ' ' || !this.TryBuildGlyphEdges(
            face.Data,
            face.LocaOffset,
            face.GlyfOffset,
            face.IndexToLocFormat,
            face.NumGlyphs,
            glyphId,
            Matrix3x2.Identity,
            _edges,
            _endPoints,
            _flags,
            _points,
            out short xMin,
            out short yMin,
            out short xMax,
            out short yMax))
        {
            return new TrueTypeGlyphBitmap(codePoint, 0, 0, 0f, 0f, codePoint == ' ' ? spaceAdvance : finalAdvance, []);
        }

        int gx0 = (int)MathF.Floor(xMin * scale);
        int gx1 = (int)MathF.Ceiling(xMax * scale);
        int gy0 = (int)MathF.Floor(yMin * scale);
        int gy1 = (int)MathF.Ceiling(yMax * scale);
        int gw = Math.Max(1, gx1 - gx0);
        int gh = Math.Max(1, gy1 - gy0);

        byte[] alpha = RasterizeEdgesToAlpha(_edges, gx0, gy1, gw, gh, scale);
        float xOffset = gx0;
        float yOffset = baselinePx - gy1;
        return new TrueTypeGlyphBitmap(codePoint, gw, gh, xOffset, yOffset, finalAdvance, alpha);
    }

    private bool TryBuildGlyphEdges(
        ReadOnlySpan<byte> data,
        int locaOff,
        int glyfOff,
        short indexToLocFormat,
        ushort numGlyphs,
        int glyphId,
        Matrix3x2 transform,
        List<EdgeSegment> edges,
        List<int> endPoints,
        List<byte> flags,
        List<Vector2> points,
        out short xMin,
        out short yMin,
        out short xMax,
        out short yMax,
        int depth = 0)
    {
        if (depth == 0)
        {
            edges.Clear();
        }

        xMin = yMin = xMax = yMax = 0;
        if (glyphId < 0 || glyphId >= numGlyphs || depth > 4)
        {
            return false;
        }

        int gStart;
        int gEnd;
        if (indexToLocFormat == 0)
        {
            int lAddr = locaOff + (glyphId * 2);
            if (lAddr + 4 > data.Length)
            {
                return false;
            }

            gStart = TrueTypeTableReader.ReadU16(data, lAddr) * 2;
            gEnd = TrueTypeTableReader.ReadU16(data, lAddr + 2) * 2;
        }
        else
        {
            int lAddr = locaOff + (glyphId * 4);
            if (lAddr + 8 > data.Length)
            {
                return false;
            }

            gStart = (int)TrueTypeTableReader.ReadU32(data, lAddr);
            gEnd = (int)TrueTypeTableReader.ReadU32(data, lAddr + 4);
        }

        if (gStart >= gEnd || glyfOff + gStart + 10 > data.Length)
        {
            return false;
        }

        int go = glyfOff + gStart;
        short numberOfContours = TrueTypeTableReader.ReadS16(data, go);
        xMin = TrueTypeTableReader.ReadS16(data, go + 2);
        yMin = TrueTypeTableReader.ReadS16(data, go + 4);
        xMax = TrueTypeTableReader.ReadS16(data, go + 6);
        yMax = TrueTypeTableReader.ReadS16(data, go + 8);

        if (numberOfContours < 0)
        {
            return this.AppendCompoundGlyphEdges(
                data,
                locaOff,
                glyfOff,
                indexToLocFormat,
                numGlyphs,
                go + 10,
                transform,
                edges,
                depth);
        }

        if (numberOfContours == 0)
        {
            return false;
        }

        endPoints.Clear();
        int endPtsOff = go + 10;
        if (endPtsOff + (numberOfContours * 2) + 2 > data.Length)
        {
            return false;
        }

        for (int c = 0; c < numberOfContours; c++)
        {
            endPoints.Add(TrueTypeTableReader.ReadU16(data, endPtsOff + (c * 2)));
        }

        int numPoints = endPoints[^1] + 1;
        int insLen = TrueTypeTableReader.ReadU16(data, endPtsOff + (numberOfContours * 2));
        int fp = endPtsOff + (numberOfContours * 2) + 2 + insLen;
        if (fp > data.Length)
        {
            return false;
        }

        flags.Clear();
        while (flags.Count < numPoints && fp < data.Length)
        {
            byte fl = data[fp++];
            flags.Add(fl);
            if ((fl & 0x08) != 0 && fp < data.Length)
            {
                byte rep = data[fp++];
                for (int r = 0; r < rep && flags.Count < numPoints; r++)
                {
                    flags.Add(fl);
                }
            }
        }

        if (flags.Count < numPoints)
        {
            return false;
        }

        Span<int> xs = numPoints <= 256 ? stackalloc int[numPoints] : new int[numPoints];
        int cx = 0;
        for (int i = 0; i < numPoints; i++)
        {
            byte fl = flags[i];
            if ((fl & 0x02) != 0)
            {
                int dx = fp < data.Length ? data[fp++] : 0;
                if ((fl & 0x10) == 0)
                {
                    dx = -dx;
                }

                cx += dx;
            }
            else if ((fl & 0x10) == 0)
            {
                int dx = fp + 2 <= data.Length ? TrueTypeTableReader.ReadS16(data, fp) : 0;
                fp += 2;
                cx += dx;
            }

            xs[i] = cx;
        }

        points.Clear();
        int cy = 0;
        for (int i = 0; i < numPoints; i++)
        {
            byte fl = flags[i];
            if ((fl & 0x04) != 0)
            {
                int dy = fp < data.Length ? data[fp++] : 0;
                if ((fl & 0x20) == 0)
                {
                    dy = -dy;
                }

                cy += dy;
            }
            else if ((fl & 0x20) == 0)
            {
                int dy = fp + 2 <= data.Length ? TrueTypeTableReader.ReadS16(data, fp) : 0;
                fp += 2;
                cy += dy;
            }

            points.Add(Vector2.Transform(new Vector2(xs[i], cy), transform));
        }

        int expectedStart = 0;
        for (int c = 0; c < numberOfContours; c++)
        {
            int contourEnd = endPoints[c];
            if (contourEnd < expectedStart || contourEnd >= points.Count)
            {
                return false;
            }

            expectedStart = contourEnd + 1;
        }

        int contourStart = 0;
        for (int c = 0; c < numberOfContours; c++)
        {
            int contourEnd = endPoints[c];
            this.AppendContourEdges(points, flags, contourStart, contourEnd, edges);
            contourStart = contourEnd + 1;
        }

        return edges.Count > 0;
    }

    private bool AppendCompoundGlyphEdges(
        ReadOnlySpan<byte> data,
        int locaOff,
        int glyfOff,
        short indexToLocFormat,
        ushort numGlyphs,
        int offset,
        Matrix3x2 parentTransform,
        List<EdgeSegment> edges,
        int depth)
    {
        const ushort arg1And2AreWords = 0x0001;
        const ushort argsAreXyValues = 0x0002;
        const ushort weHaveAScale = 0x0008;
        const ushort moreComponents = 0x0020;
        const ushort weHaveAnXAndYScale = 0x0040;
        const ushort weHaveATwoByTwo = 0x0080;

        bool anyAdded = false;
        int cursor = offset;
        while (cursor + 4 <= data.Length)
        {
            ushort compFlags = TrueTypeTableReader.ReadU16(data, cursor);
            ushort compGlyphId = TrueTypeTableReader.ReadU16(data, cursor + 2);
            cursor += 4;

            float tx = 0f;
            float ty = 0f;
            if ((compFlags & arg1And2AreWords) != 0)
            {
                if (cursor + 4 > data.Length)
                {
                    break;
                }

                if ((compFlags & argsAreXyValues) != 0)
                {
                    tx = TrueTypeTableReader.ReadS16(data, cursor);
                    ty = TrueTypeTableReader.ReadS16(data, cursor + 2);
                }

                cursor += 4;
            }
            else
            {
                if (cursor + 2 > data.Length)
                {
                    break;
                }

                if ((compFlags & argsAreXyValues) != 0)
                {
                    tx = (sbyte)data[cursor];
                    ty = (sbyte)data[cursor + 1];
                }

                cursor += 2;
            }

            float m11 = 1f;
            float m12 = 0f;
            float m21 = 0f;
            float m22 = 1f;
            if ((compFlags & weHaveAScale) != 0 && cursor + 2 <= data.Length)
            {
                float s = TrueTypeTableReader.ReadF2Dot14(data, cursor);
                m11 = s;
                m22 = s;
                cursor += 2;
            }
            else if ((compFlags & weHaveAnXAndYScale) != 0 && cursor + 4 <= data.Length)
            {
                m11 = TrueTypeTableReader.ReadF2Dot14(data, cursor);
                m22 = TrueTypeTableReader.ReadF2Dot14(data, cursor + 2);
                cursor += 4;
            }
            else if ((compFlags & weHaveATwoByTwo) != 0 && cursor + 8 <= data.Length)
            {
                m11 = TrueTypeTableReader.ReadF2Dot14(data, cursor);
                m12 = TrueTypeTableReader.ReadF2Dot14(data, cursor + 2);
                m21 = TrueTypeTableReader.ReadF2Dot14(data, cursor + 4);
                m22 = TrueTypeTableReader.ReadF2Dot14(data, cursor + 6);
                cursor += 8;
            }

            Matrix3x2 local = new(m11, m12, m21, m22, tx, ty);
            Matrix3x2 combined = local * parentTransform;

            List<int> subEnds = [];
            List<byte> subFlags = [];
            List<Vector2> subPts = [];
            if (this.TryBuildGlyphEdges(
                data,
                locaOff,
                glyfOff,
                indexToLocFormat,
                numGlyphs,
                compGlyphId,
                combined,
                edges,
                subEnds,
                subFlags,
                subPts,
                out _,
                out _,
                out _,
                out _,
                depth + 1))
            {
                anyAdded = true;
            }

            if ((compFlags & moreComponents) == 0)
            {
                break;
            }
        }

        return anyAdded;
    }

    private void AppendContourEdges(
        List<Vector2> points,
        List<byte> flags,
        int startIdx,
        int endIdx,
        List<EdgeSegment> edges)
    {
        int count = endIdx - startIdx + 1;
        if (count < 2)
        {
            return;
        }

        _flattened.Clear();
        Vector2 firstPt = points[startIdx];
        bool firstOn = (flags[startIdx] & 1) != 0;

        Vector2 prevPt;
        int iterStart;
        if (firstOn)
        {
            prevPt = firstPt;
            iterStart = 1;
            _flattened.Add(prevPt);
        }
        else
        {
            Vector2 lastPt = points[endIdx];
            bool lastOn = (flags[endIdx] & 1) != 0;
            prevPt = lastOn ? lastPt : (lastPt + firstPt) * 0.5f;
            iterStart = 0;
            _flattened.Add(prevPt);
        }

        for (int k = iterStart; k < count; k++)
        {
            int idx = startIdx + k;
            Vector2 p = points[idx];
            bool onCurve = (flags[idx] & 1) != 0;
            if (onCurve)
            {
                _flattened.Add(p);
                prevPt = p;
            }
            else
            {
                int nextIdx = startIdx + ((k + 1) % count);
                Vector2 next = points[nextIdx];
                bool nextOn = (flags[nextIdx] & 1) != 0;
                Vector2 end = nextOn ? next : (p + next) * 0.5f;
                FlattenQuadraticBezier(prevPt, p, end, _flattened);
                prevPt = end;
                if (nextOn && k + 1 < count)
                {
                    k++;
                }
            }
        }

        if (_flattened.Count >= 2)
        {
            for (int i = 0; i < _flattened.Count; i++)
            {
                Vector2 a = _flattened[i];
                Vector2 b = _flattened[(i + 1) % _flattened.Count];
                if (MathF.Abs(a.Y - b.Y) > 1e-4f)
                {
                    edges.Add(new EdgeSegment(a, b));
                }
            }
        }
    }

    private static void FlattenQuadraticBezier(Vector2 p0, Vector2 ctrl, Vector2 p2, List<Vector2> output)
    {
        const int steps = 6;
        for (int s = 1; s <= steps; s++)
        {
            float t = s / (float)steps;
            float inv = 1f - t;
            Vector2 pt = (inv * inv * p0) + (2f * inv * t * ctrl) + (t * t * p2);
            output.Add(pt);
        }
    }

    private static byte[] RasterizeEdgesToAlpha(
        List<EdgeSegment> edges,
        int gx0,
        int gy1,
        int width,
        int height,
        float scale)
    {
        byte[] alpha = new byte[width * height];
        if (edges.Count == 0 || width <= 0 || height <= 0)
        {
            return alpha;
        }

        const int subSamples = 4;
        float invScale = 1f / scale;
        const float subStep = 1f / subSamples;
        const float halfSub = subStep * 0.5f;

        // Precompute scanline edge equations once per glyph (only non-horizontal edges were added).
        ScanEdge[] scanEdgesArray = edges.Count <= 128 ? [] : new ScanEdge[edges.Count];
        Span<ScanEdge> scanEdges = edges.Count <= 128 ? stackalloc ScanEdge[128] : scanEdgesArray;
        int scanEdgeCount = 0;
        for (int i = 0; i < edges.Count; i++)
        {
            EdgeSegment e = edges[i];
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

    private readonly record struct EdgeSegment(Vector2 A, Vector2 B);
}
