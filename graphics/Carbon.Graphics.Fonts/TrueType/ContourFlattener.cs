// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>Turns the quadratic curves of glyph contours into straight edges. The buffers are reused.</summary>
internal sealed class ContourFlattener
{
    private const int CurveSteps = 6;

    private readonly List<OutlineEdge> _edges = new(64);
    private readonly List<Vector2> _flattened = new(64);

    /// <summary>Flattens every contour.</summary>
    /// <param name="points">The points of all contours.</param>
    /// <param name="contourEnds">For each contour, the index just past its last point.</param>
    /// <returns>The non-horizontal edges, valid until the next call.</returns>
    public ReadOnlySpan<OutlineEdge> Flatten(ReadOnlySpan<OutlinePoint> points, ReadOnlySpan<int> contourEnds)
    {
        _edges.Clear();
        int start = 0;
        for (int c = 0; c < contourEnds.Length; c++)
        {
            this.AppendContour(points, start, contourEnds[c] - 1);
            start = contourEnds[c];
        }

        return CollectionsMarshal.AsSpan(_edges);
    }

    private void AppendContour(ReadOnlySpan<OutlinePoint> points, int startIdx, int endIdx)
    {
        int count = endIdx - startIdx + 1;
        if (count < 2)
        {
            return;
        }

        _flattened.Clear();
        Vector2 firstPt = points[startIdx].Position;
        bool firstOn = points[startIdx].OnCurve;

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
            Vector2 lastPt = points[endIdx].Position;
            bool lastOn = points[endIdx].OnCurve;
            prevPt = lastOn ? lastPt : (lastPt + firstPt) * 0.5f;
            iterStart = 0;
            _flattened.Add(prevPt);
        }

        for (int k = iterStart; k < count; k++)
        {
            int idx = startIdx + k;
            Vector2 p = points[idx].Position;
            bool onCurve = points[idx].OnCurve;
            if (onCurve)
            {
                _flattened.Add(p);
                prevPt = p;
            }
            else
            {
                int nextIdx = startIdx + ((k + 1) % count);
                Vector2 next = points[nextIdx].Position;
                bool nextOn = points[nextIdx].OnCurve;
                Vector2 end = nextOn ? next : (p + next) * 0.5f;
                this.AddCurve(prevPt, p, end);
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
                    _edges.Add(new OutlineEdge(a, b));
                }
            }
        }
    }

    private void AddCurve(Vector2 p0, Vector2 ctrl, Vector2 p2)
    {
        for (int s = 1; s <= CurveSteps; s++)
        {
            float t = s / (float)CurveSteps;
            float inv = 1f - t;
            _flattened.Add((inv * inv * p0) + (2f * inv * t * ctrl) + (t * t * p2));
        }
    }
}
