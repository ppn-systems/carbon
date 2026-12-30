// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Menu.Backdrop.Camp;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Menu.Backdrop;

/// <summary>
/// The picture behind the account menus (docs/art/menu-ui.md rule 8): <see cref="TitleScene"/>, complete from the first
/// frame without a server. It belongs to <see cref="MenuFlow"/>, so it survives screen changes and never restarts. The
/// camp appears as soon as the art is compiled, which a worker does.
/// </summary>
internal sealed class MenuBackdrop : IDisposable
{
    private readonly SharedVectorArt _art;
    private readonly bool _motion;
    private readonly CampFigures _figures = new();
    private SceneSurfaces? _surfaces;
    private SceneLayout? _layout;
    private GeometryCellCanvas? _canvas;
    private GeometryBatch? _batch;
    private int _warming = -1;
    private bool _reduceFlashes;
    private bool _low;
    private bool _disposed;

    public MenuBackdrop(bool motion, SharedVectorArt art)
    {
        ArgumentNullException.ThrowIfNull(art);
        _motion = motion;
        _art = art;
        this.Clock.Still = !motion;
    }

    /// <summary>Gets the clock (time, pause state, pointer).</summary>
    public TitleSceneClock Clock { get; } = new();

    /// <summary>Gets a value indicating whether the last frame showed the whole picture, for screenshots.</summary>
    public bool IsSettled => _surfaces is { ArtVersion: >= 0 } surfaces && surfaces.ArtVersion == _art.Version;

    /// <summary>Gets a value indicating whether a frame drawn now would paint the whole picture for the first time.</summary>
    public bool CanPrepare => _art.IsReady && !this.IsSettled;

    /// <summary>Gets the races the hero is drawn with.</summary>
    public RaceCatalog? Races => _figures.Races;

    /// <summary>Takes what the player chose: the hero's look and the comfort and graphics settings.</summary>
    public void Apply(CharacterLook look, RaceCatalog? races, bool reduceMotion, bool reduceFlashes, bool low)
    {
        _figures.Look = look;
        _figures.Races = races;
        _reduceFlashes = reduceFlashes;
        _low = low;
        this.Clock.Still = !_motion || reduceMotion;
    }

    /// <summary>Advances time; <paramref name="pointer"/> is where the pointer is across the window, -1 to 1.</summary>
    public void Advance(float dt, float pointer = 0f) => this.Clock.Advance(dt, _low ? 0f : pointer);

    /// <summary>Freezes the backdrop (its scene left or lost focus).</summary>
    public void Pause() => this.Clock.Pause();

    /// <summary>Lets the backdrop move again (a menu scene entered).</summary>
    public void Resume() => this.Clock.Resume();

    /// <summary>
    /// Draws the backdrop over the whole viewport; <paramref name="geometry"/> must not be in a batch.
    /// Pass <paramref name="endBatch"/> = <see langword="false"/> to keep the window-pixel geometry batch open
    /// for full-bleed menu bands/scrims in the same GPU flush.
    /// </summary>
    public void Render(IGraphicsDevice device, GeometryBatch geometry, int width, int height, bool endBatch = true)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(geometry);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        this.DrawScene(device, geometry, width, height);
        if (!endBatch)
        {
            geometry.Begin(Matrix4x4.CreateOrthographicOffCenter(0f, width, height, 0f, -1f, 1f));
        }
    }

    /// <summary>Releases the GPU pictures (entering the world); a return to the menus paints them again.</summary>
    public void ReleaseGpu() => _surfaces?.ReleaseTargets();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _surfaces?.Dispose();
        _surfaces = null;
    }

    // The art, or null while a worker still compiles it: the first frame never waits for it.
    private IVectorArtLibrary? ReadyArt()
    {
        if (_art.IsReady)
        {
            return _art.Value;
        }

        if (_warming != _art.Version)
        {
            _warming = _art.Version;
            _ = _art.WarmAsync();
        }

        return null;
    }

    private void DrawScene(IGraphicsDevice device, GeometryBatch geometry, int width, int height)
    {
        CellGrid grid = CellGrid.For(width, height);
        SceneSurfaces surfaces = _surfaces ??= new SceneSurfaces(device);
        if (!ReferenceEquals(_batch, geometry))
        {
            _batch = geometry;
            _canvas = new GeometryCellCanvas(geometry);
        }

        if (_layout?.Grid != grid)
        {
            _layout = new SceneLayout(grid);
        }

        IVectorArtLibrary? art = this.ReadyArt();
        int artVersion = art is null ? -1 : _art.Version;
        if (surfaces.Grid != grid || surfaces.ArtVersion != artVersion)
        {
            surfaces.PaintStills(_layout, art, artVersion);
        }

        SceneMoment moment = new(this.Clock.Time, this.Clock.Dusk, _reduceFlashes || this.Clock.Still);
        SceneMoment still = new(7.3f, moment.Dusk, SteadyLight: true);
        if (art is not null)
        {
            // On the low preset the hero holds still; the flame moves.
            float heroTime = _low ? still.Time : moment.Time;
            surfaces.PaintFigures(_layout, art, _figures, heroTime);
        }

        surfaces.BeginFrame(grid);
        this.ComposeLayers(geometry, surfaces, moment, still);
        surfaces.Present(width, height);
    }

    // Moving parts that follow each other with the same blend share one batch.
    private void ComposeLayers(GeometryBatch geometry, SceneSurfaces surfaces, SceneMoment moment, SceneMoment still)
    {
        CellGrid grid = surfaces.Grid;
        Matrix4x4 cells = CellSurfaces.Projection(grid.Columns, grid.Rows, Matrix4x4.Identity);
        BlendState? open = null;

        // Indexed: walking the list through its interface would allocate an enumerator every frame.
        IReadOnlyList<SceneLayer> layers = TitleScene.Layers;
        for (int i = 0; i < layers.Count; i++)
        {
            SceneLayer layer = layers[i];
            int offset = this.Clock.Offset(layer.Depth);
            BlendState? wanted = layer.Part is null ? null
                : layer.Kind == SceneLayerKind.Light ? BlendState.Additive : CellSurfaces.PaintBlend;
            if (open is not null && !Nullable.Equals(open, wanted))
            {
                geometry.End();
                open = null;
            }

            if (layer.Part is not { } part)
            {
                surfaces.Compose(layer, offset, layer.Kind == SceneLayerKind.DuskStill ? moment.Dusk : 1f);
                if (layer.Kind == SceneLayerKind.Figures && surfaces.ArtVersion >= 0)
                {
                    surfaces.DrawFlame(_layout!, offset, moment.Time);
                }

                continue;
            }

            if (open is null)
            {
                geometry.Begin(cells, wanted);
                open = wanted;
            }

            _canvas!.Offset = offset;
            bool moves = !_low || layer.Kind == SceneLayerKind.Alive;
            part.Draw(_canvas, _layout!, moves ? moment : still);
        }

        if (open is not null)
        {
            geometry.End();
        }
    }
}
