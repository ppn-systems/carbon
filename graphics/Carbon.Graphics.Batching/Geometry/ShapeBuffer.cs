// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Vertices;

namespace Carbon.Graphics.Batching.Geometry;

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
    private int _vertexCount;
    private int _indexCount;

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

    /// <summary>
    /// Changes the vertices queued since <paramref name="first"/>: their height is held between <paramref name="top"/> and
    /// <paramref name="bottom"/>, and their colour goes <paramref name="mix"/> of the way to <paramref name="colour"/>,
    /// keeping its alpha.
    /// </summary>
    public void Veil(int first, float top, float bottom, uint colour, float mix)
    {
        uint share = (uint)(Math.Clamp(mix, 0f, 1f) * 256f);
        uint keep = 256u - share;
        for (int i = Math.Max(0, first); i < _vertexCount; i++)
        {
            VertexColor vertex = _vertices[i];
            uint c = vertex.Color;
            if (share > 0u)
            {
                uint low = ((((c & 0x00FF00FFu) * keep) + ((colour & 0x00FF00FFu) * share)) >> 8) & 0x00FF00FFu;
                uint green = ((((c & 0x0000FF00u) * keep) + ((colour & 0x0000FF00u) * share)) >> 8) & 0x0000FF00u;
                c = (c & 0xFF000000u) | low | green;
            }

            _vertices[i] = new VertexColor(vertex.Position.X, Math.Clamp(vertex.Position.Y, top, bottom), c);
        }
    }

    /// <summary>Forgets every queued shape.</summary>
    public void Clear()
    {
        _vertexCount = 0;
        _indexCount = 0;
    }
}
