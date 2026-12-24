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
/// The cell-sized offscreen pictures of the title scene: still layers are painted into one once per window size, the
/// camp's figures into one each frame, and they are blown up to the window with hard edges.
/// </summary>
internal sealed class SceneSurfaces : IDisposable
{
    // The campfire is the focal point of the picture, so its flame is drawn larger than the world shows it.
    private const float FlameScale = 1.5f;

    // Painting into a clear target keeps its colours multiplied by their alpha; blowing them up adds them that way.
    private static readonly BlendState s_paint = new(
        BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);

    private static readonly BlendState s_blit = new(
        BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);

    private readonly IGraphicsDevice _device;
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _painter;
    private readonly GeometryCellCanvas _canvas;
    private readonly Dictionary<SceneLayer, RenderTarget2D> _stills = [];
    private RenderTarget2D? _figures;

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

    /// <summary>Paints every still layer, the camp included when <paramref name="art"/> is loaded.</summary>
    public void PaintStills(SceneLayout layout, IVectorArtLibrary? art, int artVersion)
    {
        this.Grid = layout.Grid;
        this.ArtVersion = art is null ? -1 : artVersion;
        foreach (SceneLayer layer in TitleScene.Layers)
        {
            if (layer.Painting is null && !(layer.Kind == SceneLayerKind.Scenery && art is not null))
            {
                continue;
            }

            RenderTarget2D target = this.Target(layer, layout.Grid);
            this.BeginTarget(target);
            _painter.Begin(Projection(layout.Grid.LayerColumns, layout.Rows, Matrix4x4.CreateTranslation(CellGrid.Margin, 0f, 0f)), s_paint);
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

    /// <summary>Paints this frame's hero and flame.</summary>
    public void PaintFigures(SceneLayout layout, IVectorArtLibrary art, CampFigures figures, float time)
    {
        CellGrid grid = layout.Grid;
        if (_figures is null || _figures.Width != grid.LayerColumns || _figures.Height != grid.Rows)
        {
            _figures?.Dispose();
            _figures = this.Create(grid);
        }

        RenderTarget2D target = _figures;
        this.BeginTarget(target);
        Matrix4x4 margin = Matrix4x4.CreateTranslation(CellGrid.Margin, 0f, 0f);
        _painter.Begin(Projection(grid.LayerColumns, grid.Rows, margin), s_paint);
        figures.DrawHero(_painter, art, layout, time);
        _painter.End();

        Vector2 centre = CampFigures.FireCentre;
        Matrix4x4 flame = Matrix4x4.CreateTranslation(-centre.X, -centre.Y, 0f)
            * Matrix4x4.CreateScale(FlameScale / CampScenery.WorldPerCell)
            * Matrix4x4.CreateTranslation(layout.FireX + CellGrid.Margin, layout.Ground - 1, 0f);
        _painter.MinLineThickness = CampScenery.WorldPerCell / FlameScale;
        _painter.Begin(Projection(grid.LayerColumns, grid.Rows, flame), s_paint);
        figures.DrawFlame(_painter, time);
        _painter.End();
        _painter.MinLineThickness = 1f;
        _device.StateCache.BindFramebuffer(0);
    }

    /// <summary>Blows a painted layer up to the window, shifted by whole cells.</summary>
    public void Blit(SceneLayer layer, in Matrix4x4 window, int offset, float alpha)
    {
        RenderTarget2D? target = layer.Kind == SceneLayerKind.Figures ? _figures : _stills.GetValueOrDefault(layer);
        if (target is null)
        {
            return;
        }

        int cell = this.Grid.Cell;
        float a = 255f * Math.Clamp(alpha, 0f, 1f);

        // The catalog art is painted for daylight: the night takes some of its red and green.
        bool art = layer.Kind is SceneLayerKind.Scenery or SceneLayerKind.Figures;
        ColorRgba tint = art
            ? new ColorRgba((byte)(a * 0.70f), (byte)(a * 0.72f), (byte)(a * 0.86f), (byte)a)
            : new ColorRgba((byte)a, (byte)a, (byte)a, (byte)a);
        _sprites.Begin(blendState: s_blit, transformMatrix: window);
        _sprites.Draw(
            target.Texture,
            new RectangleF((offset - CellGrid.Margin) * cell, 0f, this.Grid.LayerColumns * cell, this.Grid.Rows * cell),
            tint);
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
        this.Grid = default;
        this.ArtVersion = -1;
    }

    private static Matrix4x4 Projection(int width, int height, in Matrix4x4 world) =>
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
