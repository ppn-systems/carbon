// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Rendering.Cells;

/// <summary>
/// Cell-sized offscreen pictures: paints pictures of one pixel a cell, composes them into a frame and blows that up to the
/// window with hard edges. It owns its batches and the frame; the pictures belong to whoever asked for them.
/// </summary>
internal sealed class CellSurfaces : IDisposable
{
    // Painting into a clear target keeps its colours multiplied by their alpha; blowing them up adds them that way.
    /// <summary>Gets the blend of everything drawn into a picture.</summary>
    public static BlendState PaintBlend { get; } = new(
        BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);

    private static readonly BlendState s_blit = new(
        BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);

    private readonly IGraphicsDevice _device;
    private readonly SpriteBatch _sprites;
    private RenderTarget2D? _frame;

    public CellSurfaces(IGraphicsDevice device)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _sprites = new SpriteBatch(device);
        this.Painter = new GeometryBatch(device) { MinLineThickness = 1f };
        this.Canvas = new GeometryCellCanvas(this.Painter);
    }

    /// <summary>Gets the batch pictures are painted with: one unit is one cell of the target's projection.</summary>
    public GeometryBatch Painter { get; }

    /// <summary>Gets the cell canvas over <see cref="Painter"/>.</summary>
    public GeometryCellCanvas Canvas { get; }

    /// <summary>Returns the projection of a picture of <paramref name="width"/> by <paramref name="height"/> cells.</summary>
    public static Matrix4x4 Projection(int width, int height, in Matrix4x4 world) =>
        world * Matrix4x4.CreateOrthographicOffCenter(0f, width, 0f, height, -1f, 1f);

    /// <summary>Returns a new picture of <paramref name="width"/> by <paramref name="height"/> cells.</summary>
    public RenderTarget2D Create(int width, int height) =>
        new(_device.Gl, _device.StateCache, (uint)width, (uint)height, TextureFilter.Nearest);

    /// <summary>Makes <paramref name="target"/> the place painted on and clears it.</summary>
    public void Begin(RenderTarget2D target)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.Bind();
        _device.SetClearColor(Vector4.Zero);
        _device.Clear(ClearBufferMask.ColorBufferBit);
    }

    /// <summary>Goes back to painting on the window.</summary>
    public void End() => _device.StateCache.BindFramebuffer(0);

    /// <summary>Starts this frame's picture, one pixel a cell; pictures are composed into it from the back.</summary>
    public void BeginFrame(CellGrid grid)
    {
        if (_frame is null || _frame.Width != grid.Columns || _frame.Height != grid.Rows)
        {
            _frame?.Dispose();
            _frame = this.Create(grid.Columns, grid.Rows);
        }

        this.Begin(_frame);
    }

    /// <summary>Makes the frame the place painted on again after a picture was painted, keeping what it holds.</summary>
    public void ResumeFrame() => _frame?.Bind();

    /// <summary>
    /// Adds a picture to the frame in <paramref name="box"/>, in cells, stretched with hard edges where the box is larger
    /// than the picture, and tinted by <paramref name="tint"/>, whose colours are already multiplied by its alpha.
    /// </summary>
    public void Compose(CellGrid grid, RenderTarget2D picture, in RectangleF box, ColorRgba tint)
    {
        ArgumentNullException.ThrowIfNull(picture);
        _sprites.Begin(blendState: s_blit, transformMatrix: Projection(grid.Columns, grid.Rows, Matrix4x4.Identity));
        _sprites.Draw(picture.Texture, box, tint);
        _sprites.End();
    }

    /// <summary>
    /// Blows the rows <paramref name="fromRow"/> up to <paramref name="toRow"/> of the frame up to the window with hard
    /// edges, at <paramref name="opacity"/>. The grid may reach past the window by part of a cell, which the window clips.
    /// </summary>
    public void Present(CellGrid grid, int width, int height, int fromRow, int toRow, float opacity = 1f)
    {
        if (_frame is null)
        {
            return;
        }

        this.End();
        _device.SetViewport(0, 0, (uint)width, (uint)height);
        int from = Math.Clamp(fromRow, 0, grid.Rows);
        int rows = Math.Clamp(toRow, from, grid.Rows) - from;
        byte a = (byte)(255f * Math.Clamp(opacity, 0f, 1f));
        if (rows == 0 || a == 0)
        {
            return;
        }

        _sprites.Begin(blendState: s_blit, transformMatrix: Matrix4x4.CreateOrthographicOffCenter(0f, width, height, 0f, -1f, 1f));
        _sprites.Draw(
            _frame.Texture,
            new Vector2(0f, from * grid.Cell),
            new RectangleF(0f, from, grid.Columns, rows),
            new ColorRgba(a, a, a, a),
            0f,
            Vector2.Zero,
            new Vector2(grid.Cell, grid.Cell));
        _sprites.End();
    }

    /// <summary>Frees the frame; the next one is made again.</summary>
    public void ReleaseFrame()
    {
        _frame?.Dispose();
        _frame = null;
    }

    public void Dispose()
    {
        this.ReleaseFrame();
        _sprites.Dispose();
        this.Painter.Dispose();
    }
}
