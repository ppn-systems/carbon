// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.ArtPixels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Shaders;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Buffers;
using Carbon.Graphics.OpenGL.States;
using Silk.NET.OpenGL;
using GlShader = Carbon.Graphics.OpenGL.Shaders.Shader;
using VertexArray = Carbon.Graphics.OpenGL.Buffers.VertexArray;

namespace Carbon.Graphics.Batching.Geometry;

/// <summary>
/// Renders 2D primitives and procedural shapes (lines, rectangles, circles, polygons) optimized with dynamic vertex batching.
/// </summary>
public sealed class GeometryBatch : IDisposable
{
    /// <summary>Largest convex polygon accepted by <see cref="FillConvexPolygonBanded"/>.</summary>
    public const int MaxBandedVertices = ConvexBandClipper.MaxInputVertices;

    private readonly IGraphicsDevice _device;
    private readonly GlStateCache _stateCache;
    private readonly VertexBuffer<VertexColor> _vbo;
    private readonly IndexBuffer _ebo;
    private readonly VertexArray _vao;
    private readonly GlShader _colorShader;

    private readonly ShapeBuffer _sharp = new();
    private readonly UnitCircle _circle = new();

    private bool _hasBegun;
    private BlendState _blendState;
    private Matrix4x4 _transformMatrix;
    private readonly int _uViewProjLocation;
    private bool _disposed;

    // The buffer drawn into now: the sharp one, or the art pixels' while a scope lives. Those two are laid at End.
    private ShapeBuffer _shapes;
    private ShapeBuffer? _art;
    private ArtPixelSurface? _surface;
    private ArtPixelGrid _grid;
    private (int Column, int Row) _artFirst;
    private (int Column, int Row) _artEnd;
    private bool _artPainted;
    private int _artDepth;
    private float _sharpMinLine;

    /// <summary>
    /// Gets or sets the side of one art pixel in screen pixels; below 2 what <see cref="ArtPixels"/> takes is drawn like
    /// everything else.
    /// </summary>
    public int ArtPixelSize { get; set; }

    /// <summary>
    /// Gets or sets the minimum line thickness in world units (zero = no minimum). <see cref="DrawLine"/>,
    /// <see cref="DrawRectangle"/> and <see cref="DrawCircle"/> widen thinner strokes to it, so outlines do not vanish.
    /// Pixel-art mode sets it to one low-resolution pixel (ADR-051).
    /// </summary>
    public float MinLineThickness { get; set; }

    /// <summary>Gets the vertices queued and not yet flushed.</summary>
    internal ReadOnlySpan<VertexColor> PendingVertices => _shapes.Vertices;

    /// <summary>Gets the indices queued and not yet flushed.</summary>
    internal ReadOnlySpan<ushort> PendingIndices => _shapes.Indices;

    /// <summary>Gets the vertices queued for the art-pixel grid and not yet painted.</summary>
    internal ReadOnlySpan<VertexColor> PendingArtVertices => _art is null ? default : _art.Vertices;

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
        _vbo = new VertexBuffer<VertexColor>(device.Gl, _stateCache, ShapeBuffer.MaxVertices, BufferUsage.DynamicDraw);
        _ebo = new IndexBuffer(device.Gl, _stateCache, ShapeBuffer.MaxIndices, DrawElementsType.UnsignedShort, BufferUsage.DynamicDraw);
        _vao = new VertexArray(device.Gl, _stateCache);

        _vao.AttachVertexBuffer(_vbo, VertexColor.Layout);
        _vao.AttachIndexBuffer(_ebo);
        _stateCache.BindVertexArray(0);
        _shapes = _sharp;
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

        _sharp.Clear();
        _art?.Clear();
        _shapes = _sharp;
        _artDepth = 0;
        _artPainted = false;
        _transformMatrix = transformMatrix ?? Matrix4x4.Identity;
        _blendState = blendState ?? BlendState.NonPremultiplied;

        _hasBegun = true;
    }

    /// <summary>
    /// Takes what is drawn until the scope ends onto the art-pixel grid: painted into a low-resolution picture, one texel
    /// a square of <see cref="ArtPixelSize"/> screen pixels, which <see cref="End"/> lays over the sharp shapes of the pass.
    /// Lines are at least one art pixel wide inside. Scopes nest; nothing changes while the size is below 2. A pass costs at
    /// most two draws more, whatever the number of scopes.
    /// </summary>
    public ArtPixelScope ArtPixels()
    {
        this.EnsureActive();
        if (_artDepth == 0)
        {
            (_, _, uint width, uint height) = _stateCache.Viewport;
            if (this.ArtPixelSize < 2 || width == 0 || height == 0)
            {
                return default;
            }

            _grid = new ArtPixelGrid((int)width, (int)height, this.ArtPixelSize);
            _art ??= new ShapeBuffer();
            _shapes = _art;
            _sharpMinLine = this.MinLineThickness;
            this.MinLineThickness = _grid.CellLength(in _transformMatrix);
        }

        _artDepth++;
        return new ArtPixelScope(this);
    }

    /// <summary>Returns <paramref name="point"/> moved onto the art-pixel grid, so what stands there does not swim.</summary>
    public Vector2 SnapToArtPixel(Vector2 point) => _artDepth > 0 ? _grid.Snap(point, in _transformMatrix) : point;

    internal void EndArtPixels()
    {
        if (_artDepth > 0 && --_artDepth == 0)
        {
            _shapes = _sharp;
            this.MinLineThickness = _sharpMinLine;
        }
    }

    /// <summary>
    /// Draws a line segment between two world positions with configurable thickness.
    /// </summary>
    /// <param name="start">Start world coordinate.</param>
    /// <param name="end">End world coordinate.</param>
    /// <param name="color">Line color.</param>
    /// <param name="thickness">Line thickness in world units.</param>
    public void DrawLine(Vector2 start, Vector2 end, ColorRgba color, float thickness = 1f)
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

        this.AddQuad(p0, p1, p2, p3, color);
    }

    /// <summary>
    /// Draws an outlined rectangle: one ring centred on the edge, with full corners.
    /// </summary>
    /// <param name="rect">The rectangle bounds.</param>
    /// <param name="color">Outline color.</param>
    /// <param name="thickness">Border thickness.</param>
    public void DrawRectangle(in RectangleF rect, ColorRgba color, float thickness = 1f)
    {
        this.EnsureActive();
        thickness = MathF.Max(thickness, this.MinLineThickness);
        if (thickness <= 0.00001f)
        {
            return;
        }

        this.EnsureCapacity(8, 24);

        float half = thickness * 0.5f;
        float centerX = rect.Left + (rect.Width * 0.5f);
        float centerY = rect.Top + (rect.Height * 0.5f);

        // A rectangle no wider than its outline closes the hole, so the ring never folds over itself.
        float innerLeft = MathF.Min(rect.Left + half, centerX);
        float innerTop = MathF.Min(rect.Top + half, centerY);
        float innerRight = MathF.Max(rect.Right - half, centerX);
        float innerBottom = MathF.Max(rect.Bottom - half, centerY);

        int first = _shapes.NextVertex;
        uint packedColor = color.PackedValue;
        this.AddRingCorner(rect.Left - half, rect.Top - half, innerLeft, innerTop, packedColor);
        this.AddRingCorner(rect.Right + half, rect.Top - half, innerRight, innerTop, packedColor);
        this.AddRingCorner(rect.Right + half, rect.Bottom + half, innerRight, innerBottom, packedColor);
        this.AddRingCorner(rect.Left - half, rect.Bottom + half, innerLeft, innerBottom, packedColor);
        this.AddRingTriangles(first, 4);
    }

    /// <summary>
    /// Draws a solid filled rectangle.
    /// </summary>
    /// <param name="rect">The rectangle bounds.</param>
    /// <param name="color">Fill color.</param>
    public void FillRectangle(in RectangleF rect, ColorRgba color)
    {
        this.EnsureActive();

        Vector2 tl = new(rect.Left, rect.Top);
        Vector2 tr = new(rect.Right, rect.Top);
        Vector2 br = new(rect.Right, rect.Bottom);
        Vector2 bl = new(rect.Left, rect.Bottom);

        this.AddQuad(tl, tr, br, bl, color);
    }

    /// <summary>
    /// Starts a group of shapes that <see cref="EndVeil"/> may cut and darken. The group is kept in one draw call as long as
    /// it has no more than <paramref name="vertices"/> vertices; no draw call is added when they still fit.
    /// </summary>
    /// <param name="vertices">Room the group may need.</param>
    /// <returns>The mark to hand to <see cref="EndVeil"/>.</returns>
    public int BeginVeil(int vertices = 4096)
    {
        this.EnsureActive();
        this.EnsureCapacity(vertices, vertices * 2);
        return _shapes.NextVertex;
    }

    /// <summary>
    /// Cuts what was drawn since <paramref name="mark"/> to the heights between <paramref name="top"/> and
    /// <paramref name="bottom"/>, and takes its colours <paramref name="mix"/> of the way to <paramref name="colour"/>.
    /// Vertices beyond a cut move onto it, so nothing is clipped exactly and nothing is added.
    /// </summary>
    /// <param name="mark">What <see cref="BeginVeil"/> returned.</param>
    /// <param name="top">Nothing is drawn above this height (screen space: smaller is higher).</param>
    /// <param name="bottom">Nothing is drawn below this height.</param>
    /// <param name="colour">The colour of the veil.</param>
    /// <param name="mix">How far the colours go to it, 0 to 1.</param>
    public void EndVeil(int mark, float top, float bottom, ColorRgba colour, float mix) =>
        _shapes.Veil(mark, top, bottom, colour.PackedValue, mix);

    /// <summary>
    /// Takes what was drawn since <paramref name="mark"/> below the height <paramref name="line"/> (screen space: larger
    /// is lower) <paramref name="mix"/> of the way to <paramref name="colour"/>. Shapes crossing the line are split at it.
    /// </summary>
    /// <param name="mark">What <see cref="BeginVeil"/> returned.</param>
    /// <param name="line">The height the colour changes at.</param>
    /// <param name="colour">The colour below the line.</param>
    /// <param name="mix">How far the colours go to it, 0 to 1.</param>
    /// <returns>Where the solid shapes meet the line; left above right when none does.</returns>
    public (float Left, float Right) TintBelow(int mark, float line, ColorRgba colour, float mix) =>
        _shapes.TintBelow(mark, line, colour.PackedValue, mix);

    /// <summary>
    /// Draws a solid filled triangle.
    /// </summary>
    /// <param name="p0">First vertex coordinate.</param>
    /// <param name="p1">Second vertex coordinate.</param>
    /// <param name="p2">Third vertex coordinate.</param>
    /// <param name="color">Fill color.</param>
    public void FillTriangle(Vector2 p0, Vector2 p1, Vector2 p2, ColorRgba color)
    {
        this.EnsureActive();
        this.EnsureCapacity(3, 3);

        int first = _shapes.NextVertex;
        uint packedColor = color.PackedValue;
        _shapes.AddVertex(p0.X, p0.Y, packedColor);
        _shapes.AddVertex(p1.X, p1.Y, packedColor);
        _shapes.AddVertex(p2.X, p2.Y, packedColor);
        _shapes.AddTriangle(first, first + 1, first + 2);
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
    public void FillTriangle(Vector2 p0, Vector2 p1, Vector2 p2, ColorRgba c0, ColorRgba c1, ColorRgba c2)
    {
        this.EnsureActive();
        this.EnsureCapacity(3, 3);

        int first = _shapes.NextVertex;
        _shapes.AddVertex(p0.X, p0.Y, c0.PackedValue);
        _shapes.AddVertex(p1.X, p1.Y, c1.PackedValue);
        _shapes.AddVertex(p2.X, p2.Y, c2.PackedValue);
        _shapes.AddTriangle(first, first + 1, first + 2);
    }

    /// <summary>
    /// Draws an outlined circle.
    /// </summary>
    /// <param name="center">Circle center in world space.</param>
    /// <param name="radius">Circle radius.</param>
    /// <param name="color">Outline color.</param>
    /// <param name="segments">Number of line segments.</param>
    /// <param name="thickness">Line thickness.</param>
    public void DrawCircle(Vector2 center, float radius, ColorRgba color, int segments = 32, float thickness = 1f)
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
        int first = _shapes.NextVertex;

        ReadOnlySpan<Vector2> unit = _circle.Of(segments);
        for (int i = 0; i < unit.Length; i++)
        {
            float ux = unit[i].X;
            float uy = unit[i].Y;
            this.AddRingCorner(center.X + (ux * outerR), center.Y + (uy * outerR), center.X + (ux * innerR), center.Y + (uy * innerR), packedColor);
        }

        this.AddRingTriangles(first, segments);
    }

    /// <summary>
    /// Draws a solid filled circle.
    /// </summary>
    /// <param name="center">Circle center in world space.</param>
    /// <param name="radius">Circle radius.</param>
    /// <param name="color">Fill color.</param>
    /// <param name="segments">Number of triangle segments.</param>
    public void FillCircle(Vector2 center, float radius, ColorRgba color, int segments = 32) =>
        this.FillRadialGradient(center, radius, color, color, segments, scaleY: 1f);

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
    public void FillRadialGradient(Vector2 center, float radius, ColorRgba innerColor, ColorRgba outerColor, int segments = 24, float scaleY = 1f)
    {
        this.EnsureActive();
        ArgumentOutOfRangeException.ThrowIfLessThan(segments, 3, nameof(segments));

        this.EnsureCapacity(segments + 1, segments * 3);

        uint rimColor = outerColor.PackedValue;
        int centerIndex = _shapes.NextVertex;
        _shapes.AddVertex(center.X, center.Y, innerColor.PackedValue);

        float scaledRadiusY = radius * scaleY;
        ReadOnlySpan<Vector2> unit = _circle.Of(segments);
        for (int i = 0; i < unit.Length; i++)
        {
            _shapes.AddVertex(center.X + (unit[i].X * radius), center.Y + (unit[i].Y * scaledRadiusY), rimColor);
        }

        int firstRim = centerIndex + 1;
        for (int i = 0; i < segments; i++)
        {
            _shapes.AddTriangle(centerIndex, firstRim + i, firstRim + ((i + 1) % segments));
        }
    }

    /// <summary>
    /// Draws a solid filled convex polygon (e.g. procedural biome or cavern polygon).
    /// </summary>
    /// <param name="points">Span of 2D convex polygon vertices in clockwise or counter-clockwise order.</param>
    /// <param name="color">Fill color.</param>
    public void FillConvexPolygon(ReadOnlySpan<Vector2> points, ColorRgba color)
    {
        this.EnsureActive();

        if (points.Length < 3)
        {
            return;
        }

        this.EnsureCapacity(points.Length, (points.Length - 2) * 3);

        int first = _shapes.NextVertex;
        uint packedColor = color.PackedValue;

        for (int i = 0; i < points.Length; i++)
        {
            _shapes.AddVertex(points[i].X, points[i].Y, packedColor);
        }

        for (int i = 1; i < points.Length - 1; i++)
        {
            _shapes.AddTriangle(first, first + i, first + i + 1);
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
    public void FillConvexPolygonBanded(ReadOnlySpan<Vector2> points, ColorRgba light, ColorRgba mid, ColorRgba dark, float lightFrac = 0.30f, float darkFrac = 0.25f)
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

        ConvexBandClipper.AppendBands(points, light, mid, dark, lightFrac, darkFrac, _shapes);
    }

    /// <summary>
    /// Flushes all queued geometry to the GPU.
    /// </summary>
    public void Flush()
    {
        this.EnsureActive();
        if (_artDepth > 0)
        {
            this.PaintArt();
            return;
        }

        if (_shapes.Indices.IsEmpty)
        {
            return;
        }

        _colorShader.Bind();
        _colorShader.SetUniform(_uViewProjLocation, in _transformMatrix);

        _stateCache.SetBlendState(in _blendState);
        _vao.Bind();

        _vbo.ReplaceData(_shapes.Vertices);
        _ebo.ReplaceData(_shapes.Indices);

        _device.DrawElements(PrimitiveType.Triangles, (uint)_shapes.Indices.Length, DrawElementsType.UnsignedShort);

        _shapes.Clear();
    }

    // Paints the queued art pixels into the picture, which keeps what an earlier paint of this pass left in it.
    private void PaintArt()
    {
        if (_art is null || _art.Indices.IsEmpty)
        {
            return;
        }

        this.GrowArtBounds(_art.Vertices);
        _surface ??= new ArtPixelSurface(_device);
        _surface.Bind(in _grid, fresh: !_artPainted);
        _artPainted = true;

        Matrix4x4 projection = _grid.Projection(in _transformMatrix);
        _colorShader.Bind();
        _colorShader.SetUniform(_uViewProjLocation, in projection);
        _stateCache.SetBlendState(in ArtPixelSurface.PaintBlend);
        _vao.Bind();
        _vbo.ReplaceData(_art.Vertices);
        _ebo.ReplaceData(_art.Indices);
        _device.DrawElements(PrimitiveType.Triangles, (uint)_art.Indices.Length, DrawElementsType.UnsignedShort);
        _art.Clear();
        _surface.Unbind();
    }

    // The squares the pass has touched, so only they are laid back over the window.
    private void GrowArtBounds(ReadOnlySpan<VertexColor> vertices)
    {
        Vector2 low = new(float.MaxValue);
        Vector2 high = new(float.MinValue);
        foreach (ref readonly VertexColor vertex in vertices)
        {
            Vector2 at = _grid.ToScreen(vertex.Position, in _transformMatrix);
            low = Vector2.Min(low, at);
            high = Vector2.Max(high, at);
        }

        (int Column, int Row) first = (
            Math.Clamp((int)MathF.Floor(low.X / _grid.Cell), 0, _grid.Columns),
            Math.Clamp((int)MathF.Floor(low.Y / _grid.Cell), 0, _grid.Rows));
        (int Column, int Row) end = (
            Math.Clamp((int)MathF.Ceiling(high.X / _grid.Cell), 0, _grid.Columns),
            Math.Clamp((int)MathF.Ceiling(high.Y / _grid.Cell), 0, _grid.Rows));
        _artFirst = _artPainted ? (Math.Min(_artFirst.Column, first.Column), Math.Min(_artFirst.Row, first.Row)) : first;
        _artEnd = _artPainted ? (Math.Max(_artEnd.Column, end.Column), Math.Max(_artEnd.Row, end.Row)) : end;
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

        if (_artDepth > 0)
        {
            throw new InvalidOperationException("GeometryBatch.End called inside an art-pixel scope.");
        }

        this.Flush();
        this.PaintArt();
        if (_artPainted)
        {
            _surface!.Lay(in _grid, _artFirst, _artEnd);
            _artPainted = false;
        }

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

    private void AddQuad(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, ColorRgba color)
    {
        this.EnsureCapacity(4, 6);

        int first = _shapes.NextVertex;
        uint packedColor = color.PackedValue;

        _shapes.AddVertex(p0.X, p0.Y, packedColor);
        _shapes.AddVertex(p1.X, p1.Y, packedColor);
        _shapes.AddVertex(p2.X, p2.Y, packedColor);
        _shapes.AddVertex(p3.X, p3.Y, packedColor);

        _shapes.AddTriangle(first, first + 1, first + 2);
        _shapes.AddTriangle(first + 2, first + 3, first);
    }

    // A ring is a pair of vertices per corner, the outer before the inner, and two triangles per side.
    private void AddRingCorner(float outerX, float outerY, float innerX, float innerY, uint color)
    {
        _shapes.AddVertex(outerX, outerY, color);
        _shapes.AddVertex(innerX, innerY, color);
    }

    private void AddRingTriangles(int first, int corners)
    {
        for (int i = 0; i < corners; i++)
        {
            int outer = first + (i * 2);
            int nextOuter = first + ((i + 1) % corners * 2);

            _shapes.AddTriangle(outer, nextOuter, nextOuter + 1);
            _shapes.AddTriangle(nextOuter + 1, outer + 1, outer);
        }
    }

    private void EnsureCapacity(int neededVertices, int neededIndices)
    {
        if (!_shapes.Fits(neededVertices, neededIndices))
        {
            this.Flush();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _sharp.Clear();
            _art?.Clear();
            _surface?.Dispose();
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
