// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Menu.Backdrop.Camp;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>
/// The cell-sized pictures of the title scene (<see cref="CellSurfaces"/>): still layers are painted once per window size, the camp's
/// figures each frame, all are composed into one frame picture, and that is blown up to the window with hard edges.
/// </summary>
internal sealed class SceneSurfaces : IDisposable
{
    // Gives what is already painted the colour drawn over it, and leaves clear cells clear.
    private static readonly BlendState s_recolour = new(
        BlendingFactor.DstAlpha, BlendingFactor.Zero, BlendingFactor.Zero, BlendingFactor.One);

    // Paints behind what is already there.
    private static readonly BlendState s_under = new(
        BlendingFactor.OneMinusDstAlpha, BlendingFactor.One, BlendingFactor.OneMinusDstAlpha, BlendingFactor.One);

    private readonly CellSurfaces _cells;
    private readonly Dictionary<SceneLayer, RenderTarget2D> _stills = [];
    private RenderTarget2D? _figures;

    public SceneSurfaces(IGraphicsDevice device) => _cells = new CellSurfaces(device);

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
                _cells.Begin(this.Target(layer, layout.Grid));
            }

            _cells.Painter.Begin(CellSurfaces.Projection(layout.Grid.LayerColumns, layout.Rows, Matrix4x4.CreateTranslation(CellGrid.Margin, 0f, 0f)), CellSurfaces.PaintBlend);
            if (layer.Painting is { } painting)
            {
                painting.Paint(_cells.Canvas, layout);
            }
            else
            {
                CampScenery.Draw(_cells.Painter, art!, layout);
            }

            _cells.Painter.End();
        }

        _cells.End();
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

        _cells.Begin(_figures);
        Matrix4x4 margin = Matrix4x4.CreateTranslation(CellGrid.Margin, 0f, 0f);

        // The hero's shape one cell toward the fire, filled with its colour: what the hero then leaves of it is the rim.
        Matrix4x4 rim = Matrix4x4.CreateTranslation(CellGrid.Margin - 1, 0f, 0f);
        _cells.Painter.Begin(CellSurfaces.Projection(grid.LayerColumns, grid.Rows, rim), CellSurfaces.PaintBlend);
        figures.DrawHero(_cells.Painter, art, layout, time);
        _cells.Painter.End();
        _cells.Painter.Begin(CellSurfaces.Projection(grid.LayerColumns, grid.Rows, margin), s_recolour);
        _cells.Painter.FillRectangle(new RectangleF(layout.Left, 0f, grid.LayerColumns, grid.Rows), CampFigures.RimLight);
        _cells.Painter.End();

        _cells.Painter.Begin(CellSurfaces.Projection(grid.LayerColumns, grid.Rows, margin), CellSurfaces.PaintBlend);
        figures.DrawHero(_cells.Painter, art, layout, time);
        _cells.Painter.End();

        // Added last and only where nothing is painted, so the shadow lies under the hero and takes no rim.
        _cells.Painter.Begin(CellSurfaces.Projection(grid.LayerColumns, grid.Rows, margin), s_under);
        CampFigures.DrawShadow(_cells.Painter, layout);
        _cells.Painter.End();
        _cells.End();
    }

    /// <summary>Draws the flame straight into the frame: it gives light and takes none of the night's tint.</summary>
    public void DrawFlame(SceneLayout layout, int offset, float time)
    {
        CellGrid grid = layout.Grid;
        _cells.Painter.MinLineThickness = CampFigures.FlameLineThickness;
        Matrix4x4 place = CampFigures.FlamePlacement(layout) * Matrix4x4.CreateTranslation(offset, 0f, 0f);
        _cells.Painter.Begin(CellSurfaces.Projection(grid.Columns, grid.Rows, place), CellSurfaces.PaintBlend);
        CampFigures.DrawFlame(_cells.Painter, time);
        _cells.Painter.End();
        _cells.Painter.MinLineThickness = 1f;
    }

    /// <summary>Starts this frame's picture, one pixel a cell; the layers are composed into it from the back.</summary>
    public void BeginFrame(CellGrid grid) => _cells.BeginFrame(grid);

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
        _cells.Compose(this.Grid, target, new RectangleF(offset - CellGrid.Margin, 0, target.Width, target.Height), tint);
    }

    /// <summary>Blows the frame up to the window.</summary>
    public void Present(int width, int height) => _cells.Present(this.Grid, width, height, 0, this.Grid.Rows);

    public void Dispose()
    {
        this.ReleaseTargets();
        _cells.Dispose();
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
        _cells.ReleaseFrame();
        this.Grid = default;
        this.ArtVersion = -1;
    }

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

    private RenderTarget2D Create(CellGrid grid) => _cells.Create(grid.LayerColumns, grid.Rows);
}
