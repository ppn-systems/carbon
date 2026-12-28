// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Graphics.Batching.Procedural;

/// <summary>
/// Assembles procedural terrain cells, tiles, and walls into a high-performance static <see cref="ChunkMesh2D"/>.
/// </summary>
public sealed class ChunkMeshBuilder
{
    private const int InitialVertexCapacity = 16384;
    private const int InitialIndexCapacity = 24576;

    private readonly List<GroundVertex> _vertices = new(InitialVertexCapacity);
    private readonly List<uint> _indices = new(InitialIndexCapacity);

    // The first index of the raised layer, or -1 while only the base has been recorded.
    private int _raisedStart = -1;

    /// <summary>
    /// Gets the number of vertices currently recorded in this builder.
    /// </summary>
    public int VertexCount => _vertices.Count;

    /// <summary>
    /// Gets a read-only span over the vertices currently recorded in this builder, in draw order.
    /// </summary>
    internal ReadOnlySpan<GroundVertex> Vertices => CollectionsMarshal.AsSpan(_vertices);

    /// <summary>
    /// Gets a read-only span over the indices currently recorded in this builder, three per triangle.
    /// </summary>
    internal ReadOnlySpan<uint> Indices => CollectionsMarshal.AsSpan(_indices);

    /// <summary>
    /// Gets the number of indices of the base layer: all of them until <see cref="StartRaised"/> is called.
    /// </summary>
    internal int RaisedStart => _raisedStart < 0 ? _indices.Count : _raisedStart;

    /// <summary>
    /// Starts the raised layer: what is added from now on is drawn by <see cref="ChunkMesh2D.DrawRaised"/>, apart from the
    /// base added before, so that the bases of several meshes can all be drawn before any of their raised layers.
    /// </summary>
    public void StartRaised() => _raisedStart = _indices.Count;

    /// <summary>
    /// Adds a 2D/2.5D rectangular tile to the chunk mesh.
    /// </summary>
    /// <param name="position">Top-left world coordinate of the tile.</param>
    /// <param name="size">Width and height of the tile in world units.</param>
    /// <param name="uvRect">Normalized UV rectangle on the texture atlas (0.0 to 1.0).</param>
    /// <param name="color">Vertex tint color.</param>
    /// <param name="mark">The <see cref="GroundVertex.Mark"/> of its vertices.</param>
    public void AddTile(Vector2 position, Vector2 size, in RectangleF uvRect, ColorRgba color, float mark = 0f)
    {
        _ = uvRect;
        uint baseIndex = (uint)_vertices.Count;
        uint packedColor = color.PackedValue;

        float x0 = position.X;
        float y0 = position.Y;
        float x1 = position.X + size.X;
        float y1 = position.Y + size.Y;

        _vertices.Add(new GroundVertex(new Vector2(x0, y0), mark, packedColor));
        _vertices.Add(new GroundVertex(new Vector2(x1, y0), mark, packedColor));
        _vertices.Add(new GroundVertex(new Vector2(x1, y1), mark, packedColor));
        _vertices.Add(new GroundVertex(new Vector2(x0, y1), mark, packedColor));

        _indices.Add(baseIndex + 0);
        _indices.Add(baseIndex + 1);
        _indices.Add(baseIndex + 2);
        _indices.Add(baseIndex + 2);
        _indices.Add(baseIndex + 3);
        _indices.Add(baseIndex + 0);
    }

    /// <summary>
    /// Adds a solid colored axis-aligned rectangle to the chunk mesh.
    /// </summary>
    /// <param name="rect">Rectangle world bounds.</param>
    /// <param name="color">Vertex tint color.</param>
    /// <param name="mark">The <see cref="GroundVertex.Mark"/> of its vertices.</param>
    public void AddRectangle(in RectangleF rect, ColorRgba color, float mark = 0f) =>
        this.AddTile(new Vector2(rect.Left, rect.Top), new Vector2(rect.Width, rect.Height), new RectangleF(0f, 0f, 1f, 1f), color, mark);

    /// <summary>
    /// Adds a solid colored triangle to the chunk mesh.
    /// </summary>
    /// <param name="p0">First vertex coordinate.</param>
    /// <param name="p1">Second vertex coordinate.</param>
    /// <param name="p2">Third vertex coordinate.</param>
    /// <param name="color">Vertex tint color.</param>
    /// <param name="mark">The <see cref="GroundVertex.Mark"/> of its vertices.</param>
    public void AddTriangle(Vector2 p0, Vector2 p1, Vector2 p2, ColorRgba color, float mark = 0f)
    {
        uint baseIndex = (uint)_vertices.Count;
        uint packedColor = color.PackedValue;

        _vertices.Add(new GroundVertex(p0, mark, packedColor));
        _vertices.Add(new GroundVertex(p1, mark, packedColor));
        _vertices.Add(new GroundVertex(p2, mark, packedColor));

        _indices.Add(baseIndex + 0);
        _indices.Add(baseIndex + 1);
        _indices.Add(baseIndex + 2);
    }

    /// <summary>
    /// Adds a triangle with a colour per vertex (interpolated across the face).
    /// </summary>
    /// <param name="p0">First vertex coordinate.</param>
    /// <param name="p1">Second vertex coordinate.</param>
    /// <param name="p2">Third vertex coordinate.</param>
    /// <param name="c0">Colour of the first vertex.</param>
    /// <param name="c1">Colour of the second vertex.</param>
    /// <param name="c2">Colour of the third vertex.</param>
    /// <param name="mark">The <see cref="GroundVertex.Mark"/> of its vertices.</param>
    public void AddTriangle(Vector2 p0, Vector2 p1, Vector2 p2, ColorRgba c0, ColorRgba c1, ColorRgba c2, float mark = 0f)
    {
        uint baseIndex = (uint)_vertices.Count;
        _vertices.Add(new GroundVertex(p0, mark, c0.PackedValue));
        _vertices.Add(new GroundVertex(p1, mark, c1.PackedValue));
        _vertices.Add(new GroundVertex(p2, mark, c2.PackedValue));

        _indices.Add(baseIndex + 0);
        _indices.Add(baseIndex + 1);
        _indices.Add(baseIndex + 2);
    }

    /// <summary>
    /// Adds an axis-aligned rectangle shaded with a colour per corner and one at its centre, as a fan of four
    /// triangles. Neighbouring rectangles that share corner colours blend seamlessly (soft terrain transitions).
    /// </summary>
    /// <param name="rect">Rectangle world bounds.</param>
    /// <param name="topLeft">Colour of the top-left corner.</param>
    /// <param name="topRight">Colour of the top-right corner.</param>
    /// <param name="bottomRight">Colour of the bottom-right corner.</param>
    /// <param name="bottomLeft">Colour of the bottom-left corner.</param>
    /// <param name="centre">Colour of the centre.</param>
    /// <param name="mark">The <see cref="GroundVertex.Mark"/> of its vertices.</param>
    public void AddGradientRectangle(
        in RectangleF rect,
        ColorRgba topLeft,
        ColorRgba topRight,
        ColorRgba bottomRight,
        ColorRgba bottomLeft,
        ColorRgba centre,
        float mark = 0f)
    {
        uint baseIndex = (uint)_vertices.Count;
        float x0 = rect.Left;
        float y0 = rect.Top;
        float x1 = rect.Right;
        float y1 = rect.Bottom;

        _vertices.Add(new GroundVertex(new Vector2(x0, y0), mark, topLeft.PackedValue));
        _vertices.Add(new GroundVertex(new Vector2(x1, y0), mark, topRight.PackedValue));
        _vertices.Add(new GroundVertex(new Vector2(x1, y1), mark, bottomRight.PackedValue));
        _vertices.Add(new GroundVertex(new Vector2(x0, y1), mark, bottomLeft.PackedValue));
        _vertices.Add(new GroundVertex(new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f), mark, centre.PackedValue));

        for (uint i = 0; i < 4; i++)
        {
            _indices.Add(baseIndex + 4);
            _indices.Add(baseIndex + i);
            _indices.Add(baseIndex + ((i + 1) & 3));
        }
    }

    /// <summary>
    /// Marks the vertices added since <paramref name="firstVertex"/> that stand above the lowest of them to sway with the
    /// wind (mark 1); those at the foot stay (mark 0). Only for shapes that are no ground.
    /// </summary>
    /// <param name="firstVertex">The first vertex of the shape.</param>
    /// <param name="footTolerance">How far above the lowest vertex still counts as the foot.</param>
    public void BendAboveFoot(int firstVertex, float footTolerance)
    {
        Span<GroundVertex> shape = CollectionsMarshal.AsSpan(_vertices)[firstVertex..];
        float foot = float.MinValue;
        foreach (GroundVertex vertex in shape)
        {
            foot = MathF.Max(foot, vertex.Position.Y);
        }

        for (int i = 0; i < shape.Length; i++)
        {
            float weight = shape[i].Position.Y < foot - footTolerance ? 1f : 0f;
            shape[i] = shape[i] with { Mark = weight };
        }
    }

    /// <summary>
    /// Marks the vertices added since <paramref name="firstVertex"/> by how far below the line a cloth hangs from they lie
    /// (<see cref="GroundVertex.HangMark"/>); those on the line or above it stay.
    /// </summary>
    /// <param name="firstVertex">The first vertex of the shape.</param>
    /// <param name="line">A point of the line it hangs from.</param>
    /// <param name="down">The way from that line to the hem, square to the line.</param>
    public void HangBelow(int firstVertex, Vector2 line, Vector2 down)
    {
        // A vertex this close to the line, as a share of the whole way down, is on it.
        const float OnLine = 0.01f;
        float length = down.LengthSquared();
        if (length <= 0f)
        {
            return;
        }

        Span<GroundVertex> shape = CollectionsMarshal.AsSpan(_vertices)[firstVertex..];
        for (int i = 0; i < shape.Length; i++)
        {
            float depth = Math.Clamp(Vector2.Dot(shape[i].Position - line, down) / length, 0f, 1f);
            shape[i] = shape[i] with { Mark = depth < OnLine ? 0f : GroundVertex.HangMark + depth };
        }
    }

    /// <summary>
    /// Moves the marks of the vertices added since <paramref name="firstVertex"/> into band <paramref name="band"/>
    /// (<see cref="GroundVertex.BandStride"/>); band 0 leaves them as they are.
    /// </summary>
    /// <param name="firstVertex">The first vertex of the shape.</param>
    /// <param name="band">The band, 0 or more.</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void LiftToBand(int firstVertex, int band)
    {
        // Band 0 is where every vertex starts. The loop is compiled fully on first call, like the bake loops that feed it.
        if (band == 0)
        {
            return;
        }

        Span<GroundVertex> shape = CollectionsMarshal.AsSpan(_vertices)[firstVertex..];
        float lift = band * GroundVertex.BandStride;
        for (int i = 0; i < shape.Length; i++)
        {
            shape[i] = shape[i] with { Mark = shape[i].Mark + lift };
        }
    }

    /// <summary>
    /// Like <see cref="LiftToBand"/>, but only the vertices in the upper <paramref name="share"/> of the shape go to
    /// <paramref name="band"/>; those below go to <paramref name="below"/>.
    /// </summary>
    /// <param name="firstVertex">The first vertex of the shape.</param>
    /// <param name="band">The band of the upper part.</param>
    /// <param name="below">The band of the rest.</param>
    /// <param name="share">The upper part of the shape's height, 0..1.</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void LiftTop(int firstVertex, int band, int below, float share)
    {
        if (band == 0 && below == 0)
        {
            return;
        }

        Span<GroundVertex> shape = CollectionsMarshal.AsSpan(_vertices)[firstVertex..];
        float top = float.MaxValue;
        float foot = float.MinValue;
        foreach (GroundVertex vertex in shape)
        {
            top = MathF.Min(top, vertex.Position.Y);
            foot = MathF.Max(foot, vertex.Position.Y);
        }

        float line = top + ((foot - top) * share);
        for (int i = 0; i < shape.Length; i++)
        {
            int to = shape[i].Position.Y <= line ? band : below;
            shape[i] = shape[i] with { Mark = shape[i].Mark + (to * GroundVertex.BandStride) };
        }
    }

    /// <summary>
    /// Compiles the accumulated tiles and geometry into an immutable GPU-backed <see cref="ChunkMesh2D"/>.
    /// </summary>
    /// <param name="device">The graphics device.</param>
    /// <param name="worldBounds">The spatial boundary rectangle of the chunk.</param>
    /// <returns>A new <see cref="ChunkMesh2D"/> instance.</returns>
    public ChunkMesh2D Build(IGraphicsDevice device, in RectangleF worldBounds)
    {
        ChunkMesh2D chunk = new(
            device,
            worldBounds,
            CollectionsMarshal.AsSpan(_vertices),
            CollectionsMarshal.AsSpan(_indices),
            this.RaisedStart);

        this.Clear();
        return chunk;
    }

    /// <summary>
    /// Clears all accumulated vertices and indices to prepare for building the next chunk mesh.
    /// </summary>
    public void Clear()
    {
        _vertices.Clear();
        _indices.Clear();
        _raisedStart = -1;
    }
}
