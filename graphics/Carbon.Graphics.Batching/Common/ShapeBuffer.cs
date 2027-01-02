// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Vertices;

namespace Carbon.Graphics.Batching.Common;

/// <summary>
/// The vertices and triangle indices of the shapes queued for one draw call, and whether another shape still fits.
/// </summary>
internal sealed class ShapeBuffer
{
    // Sized for a dense forest view (trees, canopies, shadows and weather in one world batch) so the batch does not
    // split into extra draw calls. Flushes replace the buffers at the size in use, so capacity costs no upload time.
    public const int MaxVertices = 32768;
    public const int MaxIndices = 65536;

    private readonly VertexColor[] _vertices = new VertexColor[MaxVertices];
    private readonly ushort[] _indices = new ushort[MaxIndices];
    // The triangles of a group while they are being split at a line.
    private readonly ushort[] _split = new ushort[MaxIndices];
    private int _vertexCount;
    private int _indexCount;

    // Vertices less opaque than this cast no edge: a shadow or a glow is not the body.
    private const uint SolidAlpha = 200u;

    // A triangle cut by three straight lines has six corners at most.
    private const int MostCorners = 6;
    private const float OnTheCurve = 0.01f;

    /// <summary>Gets the queued vertices.</summary>
    public ReadOnlySpan<VertexColor> Vertices => _vertices.AsSpan(0, _vertexCount);

    /// <summary>Gets the queued indices, three per triangle.</summary>
    public ReadOnlySpan<ushort> Indices => _indices.AsSpan(0, _indexCount);

    /// <summary>Gets the index the next vertex gets.</summary>
    public int NextVertex => _vertexCount;

    /// <summary>Whether a shape of <paramref name="vertices"/> and <paramref name="indices"/> still fits.</summary>
    public bool Fits(int vertices, int indices) =>
        _vertexCount + vertices <= MaxVertices && _indexCount + indices <= MaxIndices;

    /// <summary>Queues a vertex.</summary>
    public void AddVertex(float x, float y, uint color) => _vertices[_vertexCount++] = new VertexColor(x, y, color);

    /// <summary>Queues a triangle over three queued vertices.</summary>
    public void AddTriangle(int first, int second, int third)
    {
        _indices[_indexCount++] = (ushort)first;
        _indices[_indexCount++] = (ushort)second;
        _indices[_indexCount++] = (ushort)third;
    }

    /// <summary>Queues a convex polygon of at least three points as a fan of one colour; the caller has made sure it fits.</summary>
    public void AddFan(ReadOnlySpan<Vector2> points, uint color)
    {
        int first = _vertexCount;
        Span<VertexColor> vertices = _vertices.AsSpan(first, points.Length);
        for (int i = 0; i < points.Length; i++)
        {
            vertices[i] = new VertexColor(in points[i], color);
        }

        Span<ushort> indices = _indices.AsSpan(_indexCount, (points.Length - 2) * 3);
        for (int i = 0, corner = first + 1; i + 2 < indices.Length; i += 3, corner++)
        {
            indices[i] = (ushort)first;
            indices[i + 1] = (ushort)corner;
            indices[i + 2] = (ushort)(corner + 1);
        }

        _vertexCount += points.Length;
        _indexCount += indices.Length;
    }

    /// <summary>
    /// Changes the vertices queued since <paramref name="first"/>: their height is held between <paramref name="top"/> and
    /// <paramref name="bottom"/>, and their colour goes <paramref name="mix"/> of the way to <paramref name="colour"/>,
    /// keeping its alpha.
    /// </summary>
    public void Veil(int first, float top, float bottom, uint colour, float mix)
    {
        uint share = (uint)(Math.Clamp(mix, 0f, 1f) * 256f);
        for (int i = Math.Max(0, first); i < _vertexCount; i++)
        {
            VertexColor vertex = _vertices[i];
            uint c = vertex.Color;
            if (share > 0u)
            {
                c = Towards(c, colour, share);
            }

            _vertices[i] = new VertexColor(vertex.Position.X, Math.Clamp(vertex.Position.Y, top, bottom), c);
        }
    }

    /// <summary>
    /// Takes the colours below <paramref name="line"/> of the triangles queued since <paramref name="first"/>
    /// <paramref name="mix"/> of the way to <paramref name="colour"/>, keeping their alpha. A triangle that crosses the
    /// line is split there, so no colour changes outside what was drawn.
    /// </summary>
    /// <returns>Where the solid triangles meet the line; left above right when none does.</returns>
    public (float Left, float Right) TintBelow(int first, float line, uint colour, float mix)
    {
        first = Math.Max(0, first);
        int start = _indexCount;
        while (start >= 3 && _indices[start - 3] >= first)
        {
            start -= 3;
        }

        int count = _indexCount - start;
        _indices.AsSpan(start, count).CopyTo(_split);
        _indexCount = start;

        int queued = _vertexCount;
        uint share = (uint)(Math.Clamp(mix, 0f, 1f) * 256f);
        (float Left, float Right) edge = (float.PositiveInfinity, float.NegativeInfinity);
        for (int t = 0; t < count; t += 3)
        {
            int a = _split[t];
            int b = _split[t + 1];
            int c = _split[t + 2];
            bool belowA = _vertices[a].Position.Y > line;
            bool belowB = _vertices[b].Position.Y > line;
            bool belowC = _vertices[c].Position.Y > line;
            if (belowA == belowB && belowB == belowC)
            {
                this.AddTriangle(a, b, c);
                continue;
            }

            // The corner alone on its side goes first.
            (int apex, int left, int right) = belowA != belowB && belowA != belowC ? (a, b, c) : belowB != belowC && belowB != belowA ? (b, c, a) : (c, a, b);
            if (!this.Fits(4, 9 + (count - t - 3)))
            {
                this.AddTriangle(a, b, c);
                continue;
            }

            this.Split(apex, left, right, line, colour, share, ref edge);
        }

        for (int i = first; i < queued; i++)
        {
            VertexColor vertex = _vertices[i];
            if (vertex.Position.Y > line)
            {
                _vertices[i] = new VertexColor(vertex.Position.X, vertex.Position.Y, Towards(vertex.Color, colour, share));
            }
        }

        return edge;
    }

    private void Split(int apex, int left, int right, float line, uint colour, uint share, ref (float Left, float Right) edge)
    {
        (Vector2 first, uint firstColor) = this.Meet(apex, left, line);
        (Vector2 second, uint secondColor) = this.Meet(apex, right, line);
        if ((_vertices[apex].Color >> 24) >= SolidAlpha)
        {
            edge = (MathF.Min(edge.Left, MathF.Min(first.X, second.X)), MathF.Max(edge.Right, MathF.Max(first.X, second.X)));
        }

        bool apexBelow = _vertices[apex].Position.Y > line;
        int upperFirst = _vertexCount;
        this.AddVertex(first.X, first.Y, firstColor);
        this.AddVertex(second.X, second.Y, secondColor);
        int lowerFirst = _vertexCount;
        this.AddVertex(first.X, first.Y, Towards(firstColor, colour, share));
        this.AddVertex(second.X, second.Y, Towards(secondColor, colour, share));

        // The apex's side is a triangle, the other side a quad.
        int tip = apexBelow ? lowerFirst : upperFirst;
        int foot = apexBelow ? upperFirst : lowerFirst;
        this.AddTriangle(apex, tip, tip + 1);
        this.AddTriangle(foot, left, right);
        this.AddTriangle(foot, right, foot + 1);
    }

    /// <summary>
    /// Removes what lies below <paramref name="curve"/> of the triangles queued since <paramref name="first"/>. The curve
    /// is straight between its points, which run left to right, and level beyond the first and the last. A triangle that
    /// crosses it is split, so nothing above it changes.
    /// </summary>
    /// <returns>Where the solid triangles meet the curve; left above right when none does.</returns>
    public (float Left, float Right) CutBelow(int first, ReadOnlySpan<Vector2> curve)
    {
        (float Left, float Right) edge = (float.PositiveInfinity, float.NegativeInfinity);
        if (curve.IsEmpty)
        {
            return edge;
        }

        first = Math.Max(0, first);
        int start = _indexCount;
        while (start >= 3 && _indices[start - 3] >= first)
        {
            start -= 3;
        }

        int count = _indexCount - start;
        _indices.AsSpan(start, count).CopyTo(_split);
        _indexCount = start;

        float highest = curve[0].Y;
        float lowest = curve[0].Y;
        foreach (Vector2 point in curve)
        {
            highest = MathF.Min(highest, point.Y);
            lowest = MathF.Max(lowest, point.Y);
        }

        // The most one triangle can become: a hexagon in each stretch of the curve.
        int most = (curve.Length + 1) * MostCorners;
        for (int t = 0; t < count; t += 3)
        {
            int a = _split[t];
            int b = _split[t + 1];
            int c = _split[t + 2];
            float ya = _vertices[a].Position.Y;
            float yb = _vertices[b].Position.Y;
            float yc = _vertices[c].Position.Y;
            if ((ya <= highest && yb <= highest && yc <= highest) || !this.Fits(most, (most * 3) + (count - t - 3)))
            {
                this.AddTriangle(a, b, c);
            }
            else if (ya < lowest || yb < lowest || yc < lowest)
            {
                this.Cut(a, b, c, curve, ref edge);
            }
        }

        return edge;
    }

    // The part of one triangle above the curve, stretch by stretch.
    private void Cut(int a, int b, int c, ReadOnlySpan<Vector2> curve, ref (float Left, float Right) edge)
    {
        Span<VertexColor> shape = stackalloc VertexColor[MostCorners + 1];
        Span<VertexColor> cut = stackalloc VertexColor[MostCorners + 1];
        bool solid = (_vertices[a].Color >> 24) >= SolidAlpha;
        for (int stretch = 0; stretch <= curve.Length; stretch++)
        {
            Vector2 from = curve[Math.Max(0, stretch - 1)];
            Vector2 to = curve[Math.Min(curve.Length - 1, stretch)];
            float slope = to.X > from.X ? (to.Y - from.Y) / (to.X - from.X) : 0f;
            shape[0] = _vertices[a];
            shape[1] = _vertices[b];
            shape[2] = _vertices[c];

            // Each side of the stretch is a half-plane: x * nx + y * ny <= limit.
            int corners = 3;
            if (stretch > 0)
            {
                corners = Clip(shape, corners, cut, -1f, 0f, -from.X);
                cut[..corners].CopyTo(shape);
            }

            if (stretch < curve.Length)
            {
                corners = Clip(shape, corners, cut, 1f, 0f, to.X);
                cut[..corners].CopyTo(shape);
            }

            float level = from.Y - (slope * from.X);
            corners = Clip(shape, corners, cut, -slope, 1f, level);
            if (corners < 3)
            {
                continue;
            }

            int apex = _vertexCount;
            for (int i = 0; i < corners; i++)
            {
                Vector2 at = cut[i].Position;
                _vertices[_vertexCount++] = cut[i];
                if (solid && MathF.Abs(at.Y - ((slope * at.X) + level)) < OnTheCurve)
                {
                    edge = (MathF.Min(edge.Left, at.X), MathF.Max(edge.Right, at.X));
                }
            }

            for (int i = 1; i + 1 < corners; i++)
            {
                this.AddTriangle(apex, apex + i, apex + i + 1);
            }
        }
    }

    // A convex shape cut to one side of a line; returns how many corners are left.
    private static int Clip(ReadOnlySpan<VertexColor> shape, int corners, Span<VertexColor> into, float nx, float ny, float limit)
    {
        int kept = 0;
        for (int i = 0; i < corners; i++)
        {
            VertexColor from = shape[i];
            VertexColor to = shape[(i + 1) % corners];
            float here = (from.Position.X * nx) + (from.Position.Y * ny) - limit;
            float there = (to.Position.X * nx) + (to.Position.Y * ny) - limit;
            if (here <= 0f)
            {
                into[kept++] = from;
            }

            if ((here < 0f && there > 0f) || (here > 0f && there < 0f))
            {
                float share = here / (here - there);
                Vector2 at = Vector2.Lerp(from.Position, to.Position, share);
                into[kept++] = new VertexColor(at.X, at.Y, Towards(from.Color, to.Color, (uint)(share * 256f), alpha: true));
            }
        }

        return kept;
    }

    // Where the edge from one vertex to another crosses the line, and its colour there.
    private (Vector2 At, uint Color) Meet(int from, int to, float line)
    {
        Vector2 a = _vertices[from].Position;
        Vector2 b = _vertices[to].Position;
        float t = Math.Clamp((line - a.Y) / (b.Y - a.Y), 0f, 1f);
        return (new Vector2(a.X + ((b.X - a.X) * t), line), Towards(_vertices[from].Color, _vertices[to].Color, (uint)(t * 256f), alpha: true));
    }

    // Every channel of a colour, or every one but alpha, share/256 of the way to another.
    private static uint Towards(uint from, uint to, uint share, bool alpha = false)
    {
        uint keep = 256u - share;
        uint low = ((((from & 0x00FF00FFu) * keep) + ((to & 0x00FF00FFu) * share)) >> 8) & 0x00FF00FFu;
        uint green = ((((from & 0x0000FF00u) * keep) + ((to & 0x0000FF00u) * share)) >> 8) & 0x0000FF00u;
        uint opacity = alpha ? ((((from >> 24) * keep) + ((to >> 24) * share)) >> 8) << 24 : from & 0xFF000000u;
        return opacity | low | green;
    }

    /// <summary>Gets the box around the vertices queued since <paramref name="first"/>; empty when there are none.</summary>
    public RectangleF BoundsSince(int first)
    {
        first = Math.Max(0, first);
        if (first >= _vertexCount)
        {
            return default;
        }

        Vector2 low = new(float.MaxValue);
        Vector2 high = new(float.MinValue);
        for (int i = first; i < _vertexCount; i++)
        {
            low = Vector2.Min(low, _vertices[i].Position);
            high = Vector2.Max(high, _vertices[i].Position);
        }

        return new RectangleF(low.X, low.Y, high.X - low.X, high.Y - low.Y);
    }

    /// <summary>Forgets the vertices queued since <paramref name="first"/> and the triangles over them.</summary>
    public void DiscardSince(int first)
    {
        first = Math.Clamp(first, 0, _vertexCount);
        while (_indexCount >= 3 && _indices[_indexCount - 3] >= first)
        {
            _indexCount -= 3;
        }

        _vertexCount = first;
    }

    /// <summary>Forgets every queued shape.</summary>
    public void Clear()
    {
        _vertexCount = 0;
        _indexCount = 0;
    }
}
