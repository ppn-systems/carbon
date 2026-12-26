// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Graphics.Batching.ArtPixels;

/// <summary>
/// The art pixels of one geometry pass: how deep in scopes it is, the shapes queued for the grid, the squares they have
/// touched and the picture they are painted into. The batch asks it at a scope, a flush and the end, and does the drawing.
/// </summary>
internal sealed class ArtPixelPass : IDisposable
{
    private readonly IGraphicsDevice _device;
    private ShapeBuffer? _shapes;
    private ArtPixelSurface? _surface;
    private ArtPixelGrid _grid;
    private (int Column, int Row) _first;
    private (int Column, int Row) _end;
    private bool _painted;
    private int _depth;
    private float _sharpMinLine;

    public ArtPixelPass(IGraphicsDevice device) => _device = device;

    /// <summary>Gets whether a scope lives.</summary>
    public bool Inside => _depth > 0;

    /// <summary>Gets the shapes queued for the grid; there once a scope was entered.</summary>
    public ShapeBuffer Shapes => _shapes ??= new ShapeBuffer();

    /// <summary>Forgets what an earlier pass left.</summary>
    public void Reset()
    {
        _shapes?.Clear();
        _depth = 0;
        _painted = false;
    }

    /// <summary>
    /// Enters a scope on a grid of squares of <paramref name="cell"/> screen pixels over <paramref name="window"/>. The
    /// outermost keeps <paramref name="minLine"/> and widens it to one square. False when there is no grid to draw on.
    /// </summary>
    public bool TryEnter((int Width, int Height) window, int cell, in Matrix4x4 toWindow, ref float minLine)
    {
        if (_depth == 0)
        {
            if (cell < 2 || window.Width <= 0 || window.Height <= 0)
            {
                return false;
            }

            _grid = new ArtPixelGrid(window.Width, window.Height, cell);
            _sharpMinLine = minLine;
            minLine = _grid.CellLength(in toWindow);
        }

        _depth++;
        return true;
    }

    /// <summary>Leaves a scope; true when it was the outermost, which gives <paramref name="minLine"/> back.</summary>
    public bool Leave(ref float minLine)
    {
        if (_depth == 0 || --_depth > 0)
        {
            return false;
        }

        minLine = _sharpMinLine;
        return true;
    }

    /// <summary>Returns <paramref name="point"/> on the grid while a scope lives, else as it is.</summary>
    public Vector2 Snap(Vector2 point, in Matrix4x4 toWindow) => _depth > 0 ? _grid.Snap(point, in toWindow) : point;

    /// <summary>
    /// Turns painting to the picture for the queued shapes and gives the <paramref name="projection"/> to draw them with;
    /// false when none are queued. <see cref="EndPaint"/> follows the draw.
    /// </summary>
    public bool TryBeginPaint(in Matrix4x4 toWindow, out Matrix4x4 projection)
    {
        if (_shapes is null || _shapes.Indices.IsEmpty)
        {
            projection = default;
            return false;
        }

        this.GrowBounds(_shapes.Vertices, in toWindow);
        _surface ??= new ArtPixelSurface(_device);
        _surface.Bind(in _grid, fresh: !_painted);
        _painted = true;
        projection = _grid.Projection(in toWindow);
        return true;
    }

    /// <summary>Turns painting back and empties the queue.</summary>
    public void EndPaint()
    {
        _shapes?.Clear();
        _surface?.Unbind();
    }

    /// <summary>Lays what the pass painted over the window.</summary>
    public void Lay()
    {
        if (_painted)
        {
            _surface!.Lay(in _grid, _first, _end);
            _painted = false;
        }
    }

    public void Dispose()
    {
        _shapes?.Clear();
        _surface?.Dispose();
    }

    // The squares the pass has touched, so only they are laid back over the window.
    private void GrowBounds(ReadOnlySpan<VertexColor> vertices, in Matrix4x4 toWindow)
    {
        Vector2 low = new(float.MaxValue);
        Vector2 high = new(float.MinValue);
        foreach (ref readonly VertexColor vertex in vertices)
        {
            Vector2 at = _grid.ToScreen(vertex.Position, in toWindow);
            low = Vector2.Min(low, at);
            high = Vector2.Max(high, at);
        }

        (int Column, int Row) first = (
            Math.Clamp((int)MathF.Floor(low.X / _grid.Cell), 0, _grid.Columns),
            Math.Clamp((int)MathF.Floor(low.Y / _grid.Cell), 0, _grid.Rows));
        (int Column, int Row) end = (
            Math.Clamp((int)MathF.Ceiling(high.X / _grid.Cell), 0, _grid.Columns),
            Math.Clamp((int)MathF.Ceiling(high.Y / _grid.Cell), 0, _grid.Rows));
        _first = _painted ? (Math.Min(_first.Column, first.Column), Math.Min(_first.Row, first.Row)) : first;
        _end = _painted ? (Math.Max(_end.Column, end.Column), Math.Max(_end.Row, end.Row)) : end;
    }
}
