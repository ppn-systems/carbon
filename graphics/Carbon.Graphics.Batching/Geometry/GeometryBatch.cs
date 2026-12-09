// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Shaders;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Buffers;
using Carbon.Graphics.OpenGL.States;
using Silk.NET.OpenGL;
using VertexArray = Carbon.Graphics.OpenGL.Buffers.VertexArray;

namespace Carbon.Graphics.Batching.Geometry;

/// <summary>
/// Renders 2D primitives and procedural shapes (lines, rectangles, circles, polygons) optimized with dynamic vertex batching.
/// </summary>
public sealed class GeometryBatch : IDisposable
{
    // Sized for a dense forest view (trees, canopies, shadows and weather in one world batch) so the batch does not
    // split into extra draw calls. Flushes replace the buffers at the size in use, so capacity costs no upload time.
    private const int MaxVertices = 32768;
    private const int MaxIndices = 65536;

    /// <summary>Largest convex polygon accepted by <see cref="FillConvexPolygonBanded"/>.</summary>
    public const int MaxBandedVertices = ConvexBandClipper.MaxInputVertices;

    private const int MaxLutSegments = 64;
    private static readonly Vector2[][] s_unitCircleLut = BuildUnitCircleLut(MaxLutSegments);

    private static Vector2[][] BuildUnitCircleLut(int maxSegments)
    {
        Vector2[][] table = new Vector2[maxSegments][];
        for (int s = 3; s < maxSegments; s++)
        {
            Vector2[] points = new Vector2[s];
            float step = MathF.PI * 2.0f / s;
            for (int i = 0; i < s; i++)
            {
                float angle = i * step;
                points[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            }

            table[s] = points;
        }

        return table;
    }

    private readonly IGraphicsDevice _device;
    private readonly GlStateCache _stateCache;
    private readonly VertexBuffer<VertexColor> _vbo;
    private readonly IndexBuffer _ebo;
    private readonly VertexArray _vao;
    private readonly IShader _colorShader;

    private readonly VertexColor[] _vertices = new VertexColor[MaxVertices];
    private readonly ushort[] _indices = new ushort[MaxIndices];
    private int _vertexCount;
    private int _indexCount;

    private bool _hasBegun;
    private BlendState _blendState;
    private Matrix4x4 _transformMatrix;
    private Matrix4x4 _lastUploadedViewProj;
    private bool _hasUploadedViewProj;
    private readonly int _uViewProjLocation;
    private bool _disposed;

    /// <summary>
    /// Gets or sets the minimum line thickness in world units (zero = no minimum). <see cref="DrawLine"/> widens thinner
    /// strokes to it, so rectangles and circles drawn from lines keep their outlines too. Pixel-art mode sets it to one
    /// low-resolution pixel (ADR-051).
    /// </summary>
    public float MinLineThickness { get; set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="GeometryBatch"/> class.
    /// </summary>
    /// <param name="device">The graphics device used for rendering.</param>
    public GeometryBatch(IGraphicsDevice device)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _stateCache = device.StateCache ?? throw new ArgumentException("The graphics device must expose a valid StateCache.", nameof(device));

        _stateCache.BindVertexArray(0);
        _colorShader = BuiltinShaders.CreateColorShader(device.Gl, _stateCache);
        _uViewProjLocation = _colorShader.GetUniformLocation("uViewProjection");
        _vbo = new VertexBuffer<VertexColor>(device.Gl, _stateCache, MaxVertices, BufferUsage.DynamicDraw);
        _ebo = new IndexBuffer(device.Gl, _stateCache, MaxIndices, DrawElementsType.UnsignedShort, BufferUsage.DynamicDraw);
        _vao = new VertexArray(device.Gl, _stateCache);

        _vao.AttachVertexBuffer(_vbo, VertexColor.Layout);
        _vao.AttachIndexBuffer(_ebo);
        _stateCache.BindVertexArray(0);
    }

    /// <summary>
    /// Begins a geometry rendering pass.
    /// </summary>
    /// <param name="transformMatrix">Transformation matrix (typically from <see cref="Camera.Camera2D.ViewProjectionMatrix"/>).</param>
    /// <param name="blendState">Optional blend state, defaults to non-premultiplied alpha.</param>
    public void Begin(in Matrix4x4? transformMatrix = null, BlendState? blendState = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_hasBegun)
        {
            throw new InvalidOperationException("GeometryBatch.Begin cannot be called again before End is called.");
        }

        _vertexCount = 0;
        _indexCount = 0;
        _transformMatrix = transformMatrix ?? Matrix4x4.Identity;
        _blendState = blendState ?? BlendState.NonPremultiplied;

        _hasBegun = true;
    }

    /// <summary>
    /// Draws a line segment between two world positions with configurable thickness.
    /// </summary>
    /// <param name="start">Start world coordinate.</param>
    /// <param name="end">End world coordinate.</param>
    /// <param name="color">Line color.</param>
    /// <param name="thickness">Line thickness in world units.</param>
    /// <param name="depth">Depth Z coordinate.</param>
    public void DrawLine(Vector2 start, Vector2 end, ColorRgba color, float thickness = 1f, float depth = 0f)
    {
        this.EnsureActive();
        thickness = MathF.Max(thickness, this.MinLineThickness);

        Vector2 delta = end - start;
        float length = delta.Length();

        if (length <= 0.00001f)
        {
            return;
        }

        Vector2 normal = new(-delta.Y / length, delta.X / length);
        Vector2 halfNormal = normal * (thickness * 0.5f);

        Vector2 p0 = start + halfNormal;
        Vector2 p1 = end + halfNormal;
        Vector2 p2 = end - halfNormal;
        Vector2 p3 = start - halfNormal;

        this.AddQuad(p0, p1, p2, p3, color, depth);
    }

    /// <summary>
    /// Draws an outlined rectangle.
    /// </summary>
    /// <param name="rect">The rectangle bounds.</param>
    /// <param name="color">Outline color.</param>
    /// <param name="thickness">Border thickness.</param>
    /// <param name="depth">Depth coordinate.</param>
    public void DrawRectangle(in RectangleF rect, ColorRgba color, float thickness = 1f, float depth = 0f)
    {
        this.EnsureActive();

        Vector2 tl = new(rect.Left, rect.Top);
        Vector2 tr = new(rect.Right, rect.Top);
        Vector2 br = new(rect.Right, rect.Bottom);
        Vector2 bl = new(rect.Left, rect.Bottom);

        this.DrawLine(tl, tr, color, thickness, depth);
        this.DrawLine(tr, br, color, thickness, depth);
        this.DrawLine(br, bl, color, thickness, depth);
        this.DrawLine(bl, tl, color, thickness, depth);
    }

    /// <summary>
    /// Draws a solid filled rectangle.
    /// </summary>
    /// <param name="rect">The rectangle bounds.</param>
    /// <param name="color">Fill color.</param>
    /// <param name="depth">Depth coordinate.</param>
    public void FillRectangle(in RectangleF rect, ColorRgba color, float depth = 0f)
    {
        this.EnsureActive();

        Vector2 tl = new(rect.Left, rect.Top);
        Vector2 tr = new(rect.Right, rect.Top);
        Vector2 br = new(rect.Right, rect.Bottom);
        Vector2 bl = new(rect.Left, rect.Bottom);

        this.AddQuad(tl, tr, br, bl, color, depth);
    }

    /// <summary>
    /// Draws a solid filled triangle.
    /// </summary>
    /// <param name="p0">First vertex coordinate.</param>
    /// <param name="p1">Second vertex coordinate.</param>
    /// <param name="p2">Third vertex coordinate.</param>
    /// <param name="color">Fill color.</param>
    /// <param name="depth">Depth coordinate.</param>
    public void FillTriangle(Vector2 p0, Vector2 p1, Vector2 p2, ColorRgba color, float depth = 0f)
    {
        this.EnsureActive();
        this.EnsureCapacity(3, 3);

        ushort baseIndex = (ushort)_vertexCount;
        uint packedColor = color.PackedValue;

        _vertices[_vertexCount++] = new VertexColor(p0.X, p0.Y, depth, packedColor);
        _vertices[_vertexCount++] = new VertexColor(p1.X, p1.Y, depth, packedColor);
        _vertices[_vertexCount++] = new VertexColor(p2.X, p2.Y, depth, packedColor);

        _indices[_indexCount++] = baseIndex;
        _indices[_indexCount++] = (ushort)(baseIndex + 1);
        _indices[_indexCount++] = (ushort)(baseIndex + 2);
    }

    /// <summary>
    /// Draws a filled triangle with per-vertex colors.
    /// </summary>
    /// <param name="p0">First vertex coordinate.</param>
    /// <param name="p1">Second vertex coordinate.</param>
    /// <param name="p2">Third vertex coordinate.</param>
    /// <param name="c0">Color at <paramref name="p0"/>.</param>
    /// <param name="c1">Color at <paramref name="p1"/>.</param>
    /// <param name="c2">Color at <paramref name="p2"/>.</param>
    /// <param name="depth">Depth coordinate.</param>
    public void FillTriangle(Vector2 p0, Vector2 p1, Vector2 p2, ColorRgba c0, ColorRgba c1, ColorRgba c2, float depth = 0f)
    {
        this.EnsureActive();
        this.EnsureCapacity(3, 3);

        ushort baseIndex = (ushort)_vertexCount;
        _vertices[_vertexCount++] = new VertexColor(p0.X, p0.Y, depth, c0.PackedValue);
        _vertices[_vertexCount++] = new VertexColor(p1.X, p1.Y, depth, c1.PackedValue);
        _vertices[_vertexCount++] = new VertexColor(p2.X, p2.Y, depth, c2.PackedValue);

        _indices[_indexCount++] = baseIndex;
        _indices[_indexCount++] = (ushort)(baseIndex + 1);
        _indices[_indexCount++] = (ushort)(baseIndex + 2);
    }

    /// <summary>
    /// Draws an outlined circle.
    /// </summary>
    /// <param name="center">Circle center in world space.</param>
    /// <param name="radius">Circle radius.</param>
    /// <param name="color">Outline color.</param>
    /// <param name="segments">Number of line segments.</param>
    /// <param name="thickness">Line thickness.</param>
    /// <param name="depth">Depth coordinate.</param>
    public void DrawCircle(Vector2 center, float radius, ColorRgba color, int segments = 32, float thickness = 1f, float depth = 0f)
    {
        this.EnsureActive();
        ArgumentOutOfRangeException.ThrowIfLessThan(segments, 3, nameof(segments));

        thickness = MathF.Max(thickness, this.MinLineThickness);
        if (thickness <= 0.00001f)
        {
            return;
        }

        float half = thickness * 0.5f;
        float outerR = radius + half;
        float innerR = MathF.Max(0f, radius - half);
        uint packedColor = color.PackedValue;

        this.EnsureCapacity(segments * 2, segments * 6);
        ushort baseIndex = (ushort)_vertexCount;

        if ((uint)segments < (uint)s_unitCircleLut.Length)
        {
            Vector2[] unit = s_unitCircleLut[segments];
            for (int i = 0; i < segments; i++)
            {
                float ux = unit[i].X;
                float uy = unit[i].Y;
                _vertices[_vertexCount++] = new VertexColor(center.X + (ux * outerR), center.Y + (uy * outerR), depth, packedColor);
                _vertices[_vertexCount++] = new VertexColor(center.X + (ux * innerR), center.Y + (uy * innerR), depth, packedColor);
            }
        }
        else
        {
            float angleStep = MathF.PI * 2.0f / segments;
            float cosStep = MathF.Cos(angleStep);
            float sinStep = MathF.Sin(angleStep);
            float c = 1f;
            float s = 0f;
            for (int i = 0; i < segments; i++)
            {
                _vertices[_vertexCount++] = new VertexColor(center.X + (c * outerR), center.Y + (s * outerR), depth, packedColor);
                _vertices[_vertexCount++] = new VertexColor(center.X + (c * innerR), center.Y + (s * innerR), depth, packedColor);
                float nextC = (c * cosStep) - (s * sinStep);
                float nextS = (s * cosStep) + (c * sinStep);
                c = nextC;
                s = nextS;
            }
        }

        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            ushort o0 = (ushort)(baseIndex + (i * 2));
            ushort i0 = (ushort)(o0 + 1);
            ushort o1 = (ushort)(baseIndex + (next * 2));
            ushort i1 = (ushort)(o1 + 1);

            _indices[_indexCount++] = o0;
            _indices[_indexCount++] = o1;
            _indices[_indexCount++] = i1;
            _indices[_indexCount++] = i1;
            _indices[_indexCount++] = i0;
            _indices[_indexCount++] = o0;
        }
    }

    /// <summary>
    /// Draws a solid filled circle.
    /// </summary>
    /// <param name="center">Circle center in world space.</param>
    /// <param name="radius">Circle radius.</param>
    /// <param name="color">Fill color.</param>
    /// <param name="segments">Number of triangle segments.</param>
    /// <param name="depth">Depth coordinate.</param>
    public void FillCircle(Vector2 center, float radius, ColorRgba color, int segments = 32, float depth = 0f) =>
        this.FillRadialGradient(center, radius, color, color, segments, scaleY: 1f, depth);

    /// <summary>
    /// Draws a filled circle whose colour blends from <paramref name="innerColor"/> at the centre to
    /// <paramref name="outerColor"/> at the rim (soft lights, glows and contact shadows in a single fan).
    /// </summary>
    /// <param name="center">Circle center in world space.</param>
    /// <param name="radius">Circle radius.</param>
    /// <param name="innerColor">Colour at the centre.</param>
    /// <param name="outerColor">Colour at the rim (usually the same colour with zero alpha).</param>
    /// <param name="segments">Number of triangle segments.</param>
    /// <param name="scaleY">Vertical scale of the circle (below 1 for ground ellipses seen at an angle).</param>
    /// <param name="depth">Depth coordinate.</param>
    public void FillRadialGradient(Vector2 center, float radius, ColorRgba innerColor, ColorRgba outerColor, int segments = 24, float scaleY = 1f, float depth = 0f)
    {
        this.EnsureActive();
        ArgumentOutOfRangeException.ThrowIfLessThan(segments, 3, nameof(segments));

        this.EnsureCapacity(segments + 1, segments * 3);

        uint rimColor = outerColor.PackedValue;
        ushort centerIndex = (ushort)_vertexCount;
        _vertices[_vertexCount++] = new VertexColor(center.X, center.Y, depth, innerColor.PackedValue);

        ushort firstPerimeterIndex = (ushort)_vertexCount;
        float scaledRadiusY = radius * scaleY;
        if ((uint)segments < (uint)s_unitCircleLut.Length)
        {
            Vector2[] unit = s_unitCircleLut[segments];
            for (int i = 0; i < segments; i++)
            {
                _vertices[_vertexCount++] = new VertexColor(
                    center.X + (unit[i].X * radius),
                    center.Y + (unit[i].Y * scaledRadiusY),
                    depth,
                    rimColor);
            }
        }
        else
        {
            float angleStep = MathF.PI * 2.0f / segments;
            float cosStep = MathF.Cos(angleStep);
            float sinStep = MathF.Sin(angleStep);
            float c = 1f;
            float s = 0f;
            for (int i = 0; i < segments; i++)
            {
                _vertices[_vertexCount++] = new VertexColor(
                    center.X + (c * radius),
                    center.Y + (s * scaledRadiusY),
                    depth,
                    rimColor);
                float nextC = (c * cosStep) - (s * sinStep);
                float nextS = (s * cosStep) + (c * sinStep);
                c = nextC;
                s = nextS;
            }
        }

        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            _indices[_indexCount++] = centerIndex;
            _indices[_indexCount++] = (ushort)(firstPerimeterIndex + i);
            _indices[_indexCount++] = (ushort)(firstPerimeterIndex + next);
        }
    }

    /// <summary>
    /// Draws a solid filled convex polygon (e.g. procedural biome or cavern polygon).
    /// </summary>
    /// <param name="points">Span of 2D convex polygon vertices in clockwise or counter-clockwise order.</param>
    /// <param name="color">Fill color.</param>
    /// <param name="depth">Depth coordinate.</param>
    public void FillConvexPolygon(ReadOnlySpan<Vector2> points, ColorRgba color, float depth = 0f)
    {
        this.EnsureActive();

        if (points.Length < 3)
        {
            return;
        }

        int triangleCount = points.Length - 2;
        this.EnsureCapacity(points.Length, triangleCount * 3);

        ushort baseIndex = (ushort)_vertexCount;
        uint packedColor = color.PackedValue;

        for (int i = 0; i < points.Length; i++)
        {
            _vertices[_vertexCount++] = new VertexColor(points[i].X, points[i].Y, depth, packedColor);
        }

        for (ushort i = 1; i < (ushort)(points.Length - 1); i++)
        {
            _indices[_indexCount++] = baseIndex;
            _indices[_indexCount++] = (ushort)(baseIndex + i);
            _indices[_indexCount++] = (ushort)(baseIndex + i + 1);
        }
    }

    /// <summary>
    /// Draws a convex polygon as three flat-coloured horizontal bands for cel shading: a light top band, a middle band and a
    /// dark bottom band. Top is the smallest Y (screen space). No gradient is produced; each band is a single colour.
    /// </summary>
    /// <param name="points">Convex polygon vertices, at most <see cref="MaxBandedVertices"/> entries.</param>
    /// <param name="light">Colour of the top band.</param>
    /// <param name="mid">Colour of the middle band.</param>
    /// <param name="dark">Colour of the bottom band.</param>
    /// <param name="lightFrac">Fraction of the polygon height used by the top band.</param>
    /// <param name="darkFrac">Fraction of the polygon height used by the bottom band.</param>
    /// <param name="depth">Depth coordinate.</param>
    public void FillConvexPolygonBanded(ReadOnlySpan<Vector2> points, ColorRgba light, ColorRgba mid, ColorRgba dark, float lightFrac = 0.30f, float darkFrac = 0.25f, float depth = 0f)
    {
        this.EnsureActive();

        if (points.Length < 3)
        {
            return;
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(points.Length, MaxBandedVertices, nameof(points));
        ArgumentOutOfRangeException.ThrowIfNegative(lightFrac, nameof(lightFrac));
        ArgumentOutOfRangeException.ThrowIfNegative(darkFrac, nameof(darkFrac));
        if (lightFrac + darkFrac > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(darkFrac), "The light and dark band fractions must not sum to more than 1.");
        }

        // Worst case: each of the three slices has at most n + 2 vertices and n triangles.
        this.EnsureCapacity(3 * (points.Length + 2), 9 * (points.Length + 2));

        ConvexBandClipper.AppendBands(points, light, mid, dark, lightFrac, darkFrac, depth, _vertices, ref _vertexCount, _indices, ref _indexCount);
    }

    /// <summary>
    /// Flushes all queued geometry to the GPU.
    /// </summary>
    public void Flush()
    {
        this.EnsureActive();

        if (_vertexCount == 0 || _indexCount == 0)
        {
            return;
        }

        _colorShader.Bind();
        if (_uViewProjLocation != -1 && (!_hasUploadedViewProj || _lastUploadedViewProj != _transformMatrix))
        {
            _colorShader.SetUniform(_uViewProjLocation, in _transformMatrix);
            _lastUploadedViewProj = _transformMatrix;
            _hasUploadedViewProj = true;
        }

        _stateCache.SetBlendState(in _blendState);
        _stateCache.SetDepthStencilState(DepthStencilState.None);
        _vao.Bind();

        _vbo.ReplaceData(_vertices.AsSpan(0, _vertexCount));
        _ebo.ReplaceData(_indices.AsSpan(0, _indexCount));

        _device.DrawElements(PrimitiveType.Triangles, (uint)_indexCount, DrawElementsType.UnsignedShort);

        _vertexCount = 0;
        _indexCount = 0;
    }

    /// <summary>
    /// Ends the geometry batching pass and flushes queued primitives.
    /// </summary>
    public void End()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_hasBegun)
        {
            throw new InvalidOperationException("GeometryBatch.End called without matching Begin.");
        }

        this.Flush();
        _hasBegun = false;
    }

    private void EnsureActive()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (!_hasBegun)
        {
            throw new InvalidOperationException("GeometryBatch draw methods must be called between Begin and End.");
        }
    }

    private void AddQuad(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, ColorRgba color, float depth)
    {
        this.EnsureCapacity(4, 6);

        ushort baseIndex = (ushort)_vertexCount;
        uint packedColor = color.PackedValue;

        _vertices[_vertexCount++] = new VertexColor(p0.X, p0.Y, depth, packedColor);
        _vertices[_vertexCount++] = new VertexColor(p1.X, p1.Y, depth, packedColor);
        _vertices[_vertexCount++] = new VertexColor(p2.X, p2.Y, depth, packedColor);
        _vertices[_vertexCount++] = new VertexColor(p3.X, p3.Y, depth, packedColor);

        _indices[_indexCount++] = baseIndex;
        _indices[_indexCount++] = (ushort)(baseIndex + 1);
        _indices[_indexCount++] = (ushort)(baseIndex + 2);
        _indices[_indexCount++] = (ushort)(baseIndex + 2);
        _indices[_indexCount++] = (ushort)(baseIndex + 3);
        _indices[_indexCount++] = baseIndex;
    }

    private void EnsureCapacity(int neededVertices, int neededIndices)
    {
        if (_vertexCount + neededVertices > MaxVertices || _indexCount + neededIndices > MaxIndices)
        {
            this.Flush();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _vertexCount = 0;
            _indexCount = 0;
            _hasBegun = false;
            _vbo.Dispose();
            _ebo.Dispose();
            _vao.Dispose();
            _colorShader.Dispose();
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
