// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>
/// The cell-sized offscreen pictures of the title scene: still layers are painted once per window size, the camp's
/// figures each frame, all are composed into one frame picture, and that is blown up to the window with hard edges.
/// </summary>
internal sealed class SceneSurfaces : IDisposable
{
    // Painting into a clear target keeps its colours multiplied by their alpha; blowing them up adds them that way.
    /// <summary>Gets the blend of everything drawn into a picture.</summary>
    public static BlendState PaintBlend { get; } = new(
        BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);

    private static readonly BlendState s_blit = new(
        BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);

    // Gives what is already painted the colour drawn over it, and leaves clear cells clear.
    private static readonly BlendState s_recolour = new(
        BlendingFactor.DstAlpha, BlendingFactor.Zero, BlendingFactor.Zero, BlendingFactor.One);

    // Paints behind what is already there.
    private static readonly BlendState s_under = new(
        BlendingFactor.OneMinusDstAlpha, BlendingFactor.One, BlendingFactor.OneMinusDstAlpha, BlendingFactor.One);

    private readonly IGraphicsDevice _device;
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _painter;
    private readonly GeometryCellCanvas _canvas;
    private readonly Dictionary<SceneLayer, RenderTarget2D> _stills = [];
    private RenderTarget2D? _figures;
    private RenderTarget2D? _frame;

    public SceneSurfaces(IGraphicsDevice device)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _sprites = new SpriteBatch(device);
        _painter = new GeometryBatch(device) { MinLineThickness = 1f };
        _canvas = new GeometryCellCanvas(_painter);
    }

    /// <summary>Gets the grid the pictures were painted for.</summary>
    public CellGrid Grid { get; private set; }

    /// <summary>Gets the art version the camp was painted with; -1 before it was.</summary>
    public int ArtVersion { get; private set; } = -1;

    /// <summary>
    /// Paints every still layer, the camp included when <paramref name="art"/> is loaded. Neighbouring paintings of the
    /// same depth share one picture, so a frame draws few of them.
    /// </summary>
    public void PaintStills(SceneLayout layout, IVectorArtLibrary? art, int artVersion)
    {
        this.Grid = layout.Grid;
        this.ArtVersion = art is null ? -1 : artVersion;
        SceneLayer? sheet = null;
        foreach (SceneLayer layer in TitleScene.Layers)
        {
            if (layer.Painting is null && !(layer.Kind == SceneLayerKind.Scenery && art is not null))
            {
                sheet = null;
                continue;
            }

            bool shares = layer.Painting is not null && sheet?.Painting is not null &&
                sheet.Depth == layer.Depth && sheet.Kind == layer.Kind;
            if (!shares)
            {
                sheet = layer;
                this.BeginTarget(this.Target(layer, layout.Grid));
            }

            _painter.Begin(Projection(layout.Grid.LayerColumns, layout.Rows, Matrix4x4.CreateTranslation(CellGrid.Margin, 0f, 0f)), PaintBlend);
            if (layer.Painting is { } painting)
            {
                painting.Paint(_canvas, layout);
            }
            else
            {
                CampScenery.Draw(_painter, art!, layout);
            }

            _painter.End();
        }

        _device.StateCache.BindFramebuffer(0);
    }

    /// <summary>Paints this frame's hero, with the light of the fire along the side that faces it.</summary>
    public void PaintFigures(SceneLayout layout, IVectorArtLibrary art, CampFigures figures, float time)
    {
        CellGrid grid = layout.Grid;
        if (_figures is null || _figures.Width != grid.LayerColumns || _figures.Height != grid.Rows)
        {
            _figures?.Dispose();
            _figures = this.Create(grid);
        }

        this.BeginTarget(_figures);
        Matrix4x4 margin = Matrix4x4.CreateTranslation(CellGrid.Margin, 0f, 0f);

        // The hero's shape one cell toward the fire, filled with its colour: what the hero then leaves of it is the rim.
        Matrix4x4 rim = Matrix4x4.CreateTranslation(CellGrid.Margin - 1, 0f, 0f);
        _painter.Begin(Projection(grid.LayerColumns, grid.Rows, rim), PaintBlend);
        figures.DrawHero(_painter, art, layout, time);
        _painter.End();
        _painter.Begin(Projection(grid.LayerColumns, grid.Rows, margin), s_recolour);
        _painter.FillRectangle(new RectangleF(layout.Left, 0f, grid.LayerColumns, grid.Rows), CampFigures.RimLight);
        _painter.End();

        _painter.Begin(Projection(grid.LayerColumns, grid.Rows, margin), PaintBlend);
        figures.DrawHero(_painter, art, layout, time);
        _painter.End();

        // Added last and only where nothing is painted, so the shadow lies under the hero and takes no rim.
        _painter.Begin(Projection(grid.LayerColumns, grid.Rows, margin), s_under);
        CampFigures.DrawShadow(_painter, layout);
        _painter.End();
        _device.StateCache.BindFramebuffer(0);
    }

    /// <summary>Draws the flame straight into the frame: it gives light and takes none of the night's tint.</summary>
    public void DrawFlame(SceneLayout layout, CampFigures figures, int offset, float time)
    {
        CellGrid grid = layout.Grid;
        _painter.MinLineThickness = CampFigures.FlameLineThickness;
        Matrix4x4 place = CampFigures.FlamePlacement(layout) * Matrix4x4.CreateTranslation(offset, 0f, 0f);
        _painter.Begin(Projection(grid.Columns, grid.Rows, place), PaintBlend);
        figures.DrawFlame(_painter, time);
        _painter.End();
        _painter.MinLineThickness = 1f;
    }

    /// <summary>Starts this frame's picture, one pixel a cell; the layers are composed into it from the back.</summary>
    public void BeginFrame(CellGrid grid)
    {
        if (_frame is null || _frame.Width != grid.Columns || _frame.Height != grid.Rows)
        {
            _frame?.Dispose();
            _frame = new RenderTarget2D(_device.Gl, _device.StateCache, (uint)grid.Columns, (uint)grid.Rows, TextureFilter.Nearest);
        }

        this.BeginTarget(_frame);
    }

    /// <summary>
    /// Adds a still layer to the frame, shifted by whole cells. A layer that shares the picture of the one before it has
    /// none of its own and adds nothing.
    /// </summary>
    public void Compose(SceneLayer layer, int offset, float alpha)
    {
        RenderTarget2D? target = layer.Kind == SceneLayerKind.Figures ? _figures : _stills.GetValueOrDefault(layer);
        if (target is null || alpha <= 0f)
        {
            return;
        }

        float a = 255f * Math.Min(alpha, 1f);

        // The catalog art is painted for daylight: the night takes some of its red and green.
        bool art = layer.Kind is SceneLayerKind.Scenery or SceneLayerKind.Figures;
        ColorRgba tint = art
            ? new ColorRgba((byte)(a * 0.70f), (byte)(a * 0.72f), (byte)(a * 0.86f), (byte)a)
            : new ColorRgba((byte)a, (byte)a, (byte)a, (byte)a);
        _sprites.Begin(blendState: s_blit, transformMatrix: Projection(this.Grid.Columns, this.Grid.Rows, Matrix4x4.Identity));
        _sprites.Draw(target.Texture, new RectangleF(offset - CellGrid.Margin, 0f, this.Grid.LayerColumns, this.Grid.Rows), tint);
        _sprites.End();
    }

    /// <summary>
    /// Blows the frame up to the window with hard edges. The grid may reach past the window by part of a cell, which the
    /// window clips.
    /// </summary>
    public void Present(int width, int height)
    {
        if (_frame is null)
        {
            return;
        }

        _device.StateCache.BindFramebuffer(0);
        _device.SetViewport(0, 0, (uint)width, (uint)height);
        int cell = this.Grid.Cell;
        _sprites.Begin(blendState: s_blit, transformMatrix: Matrix4x4.CreateOrthographicOffCenter(0f, width, height, 0f, -1f, 1f));
        _sprites.Draw(_frame.Texture, new RectangleF(0f, 0f, this.Grid.Columns * cell, this.Grid.Rows * cell), new ColorRgba(255, 255, 255, 255));
        _sprites.End();
    }

    public void Dispose()
    {
        this.ReleaseTargets();
        _sprites.Dispose();
        _painter.Dispose();
    }

    /// <summary>Frees the pictures; the next frame paints them again.</summary>
    public void ReleaseTargets()
    {
        foreach (RenderTarget2D target in _stills.Values)
        {
            target.Dispose();
        }

        _stills.Clear();
        _figures?.Dispose();
        _figures = null;
        _frame?.Dispose();
        _frame = null;
        this.Grid = default;
        this.ArtVersion = -1;
    }

    /// <summary>Returns the projection of a picture of <paramref name="width"/> by <paramref name="height"/> cells.</summary>
    public static Matrix4x4 Projection(int width, int height, in Matrix4x4 world) =>
        world * Matrix4x4.CreateOrthographicOffCenter(0f, width, 0f, height, -1f, 1f);

    private RenderTarget2D Target(SceneLayer layer, CellGrid grid)
    {
        if (_stills.TryGetValue(layer, out RenderTarget2D? target))
        {
            if (target.Width == grid.LayerColumns && target.Height == grid.Rows)
            {
                return target;
            }

            target.Dispose();
        }

        target = this.Create(grid);
        _stills[layer] = target;
        return target;
    }

    private RenderTarget2D Create(CellGrid grid) =>
        new(_device.Gl, _device.StateCache, (uint)grid.LayerColumns, (uint)grid.Rows, TextureFilter.Nearest);

    private void BeginTarget(RenderTarget2D target)
    {
        target.Bind();
        _device.SetClearColor(Vector4.Zero);
        _device.Clear(ClearBufferMask.ColorBufferBit);
    }
}
