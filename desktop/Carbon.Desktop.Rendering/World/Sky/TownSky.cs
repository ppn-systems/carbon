// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Sky.Clouds;
using Carbon.Desktop.Rendering.World.Sky.Islands;
using Carbon.Desktop.Rendering.World.Sky.Motes;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>
/// The sky a town floats over, in the order it lies: the air, the land far below, the stars, the clouds, the birds, then
/// the rock and the water of the islands; and, over the figures, the small life above the ground.
/// </summary>
internal sealed class TownSky
{
    private readonly SkyAtlas _atlas = new();
    private readonly OpenSkyCanvas _open;
    private readonly CloudPainter _clouds = new();
    private readonly FarLandPainter _farLand = new();
    private readonly IslandSky _islands;
    private readonly PetalPainter _petals;
    private readonly MotePainter _motes;
    private GeometryCellCanvas? _canvas;
    private GeometryBatch? _batch;
    private SkyView _view;
    private float _petalDrift;
    private float _cloudDrift;

    public TownSky()
    {
        _open = new OpenSkyCanvas(_atlas);
        _islands = new IslandSky(_atlas);
        _petals = new PetalPainter(_atlas);
        _motes = new MotePainter(_atlas);
    }

    /// <summary>Lets the wind carry the clouds and the petals for one frame.</summary>
    public void Advance(float windStrength, float dt)
    {
        _petalDrift = PetalDrift.Advance(_petalDrift, windStrength, dt);
        _cloudDrift += windStrength * dt / 0.62f;
    }

    /// <summary>Forgets what was found in a chunk whose tiles changed.</summary>
    public void Invalidate(int chunkX, int chunkY) => _atlas.Invalidate(chunkX, chunkY);

    /// <summary>Draws what lies under the figures, and remembers the view for what flies over them.</summary>
    public void DrawBelow(GeometryBatch batch, ChunkWorld2D world, in SkyView view)
    {
        ArgumentNullException.ThrowIfNull(world);
        _view = view;
        GeometryCellCanvas canvas = this.CanvasOn(batch, view.Cell);
        SkyTones tones = SkyTones.At(view.Hour, view.Night, view.Rain);
        _open.Begin(canvas, world, in view);
        _open.Fill(view.CellOf(view.Bounds.X) - 1, view.CellOf(view.Bounds.Y) - 1, view.CellOf(view.Bounds.Width) + 4, view.CellOf(view.Bounds.Height) + 4, tones.Backdrop);
        _farLand.Paint(_open, in view, in tones);
        StarPainter.Paint(_open, in view);
        ShootingStarPainter.Paint(_open, in view);
        if (!view.Low)
        {
            _clouds.Paint(_open, in view, CloudLayer.Far, _cloudDrift, tones.FarCloud);
        }

        _clouds.Paint(_open, in view, CloudLayer.Middle, _cloudDrift, tones.MidCloud);
        if (!view.Low)
        {
            BirdPainter.Paint(_open, in view);
            _clouds.Paint(_open, in view, CloudLayer.Near, _cloudDrift, tones.NearCloud);
        }

        _islands.Paint(canvas, world, in view, tones.NearCloud);
    }

    /// <summary>Draws the petals, motes, fireflies and sparks over canopies and roofs, with their lights.</summary>
    public void DrawAbove(GeometryBatch batch, ChunkWorld2D world, List<PointLight> lights, ShrineView spentShrines)
    {
        if (_view.Cell <= 0f)
        {
            return;
        }

        StarPainter.Light(lights, _atlas, world, in _view);
        GeometryCellCanvas canvas = this.CanvasOn(batch, _view.Cell);
        _petals.Paint(canvas, world, in _view, _petalDrift);
        _motes.Paint(canvas, world, lights, in _view);
        CrystalMotePainter.Paint(canvas, world, lights, in _view, in spentShrines);
    }

    private GeometryCellCanvas CanvasOn(GeometryBatch batch, float cell)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!ReferenceEquals(_batch, batch))
        {
            (_batch, _canvas) = (batch, new GeometryCellCanvas(batch));
        }

        _canvas!.CellSize = cell;
        return _canvas;
    }
}
