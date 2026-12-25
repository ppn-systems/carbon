// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>
/// The sky a town floats over, in the order it lies: the air, the land far below, the stars, the clouds, the birds, then
/// the rock and the water of the islands; and, over the figures, the small life above the ground.
/// </summary>
internal sealed class TownSky
{
    // The rock and the falls hang this many tiles below their rim.
    private const int HangTiles = 7;

    private readonly SkyAtlas _atlas = new();
    private readonly OpenSkyCanvas _open;
    private readonly CloudPainter _clouds = new();
    private readonly FarLandPainter _farLand = new();
    private readonly RockBaker _rockBaker = new();
    private readonly RockPainter _rock = new();
    private readonly FallPainter _falls = new();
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

        this.DrawIslands(canvas, world, in view, tones.NearCloud);
    }

    /// <summary>Draws the petals, motes, fireflies and sparks over canopies and roofs, with their lights.</summary>
    public void DrawAbove(GeometryBatch batch, ChunkWorld2D world, List<PointLight> lights)
    {
        if (_view.Cell <= 0f)
        {
            return;
        }

        StarPainter.Light(lights, _atlas, world, in _view);
        GeometryCellCanvas canvas = this.CanvasOn(batch, _view.Cell);
        _petals.Paint(canvas, world, in _view, _petalDrift);
        _motes.Paint(canvas, world, lights, in _view);
        CrystalMotePainter.Paint(canvas, world, lights, in _view);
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

    // The rock and the falls of every chunk whose rim can hang into the view.
    private void DrawIslands(GeometryCellCanvas canvas, ChunkWorld2D world, in SkyView view, in CloudTones cloud)
    {
        float chunk = Chunk2D.Size * view.TileSize;
        float side = 2f * view.TileSize;
        int firstX = (int)MathF.Floor((view.Bounds.X - side) / chunk);
        int lastX = (int)MathF.Floor((view.Bounds.X + view.Bounds.Width + side) / chunk);
        int firstY = (int)MathF.Floor((view.Bounds.Y - (HangTiles * view.TileSize)) / chunk);
        int lastY = (int)MathF.Floor((view.Bounds.Y + view.Bounds.Height + view.TileSize) / chunk);
        _rock.Tint(view.Hour, view.Night);
        for (int cy = firstY; cy <= lastY; cy++)
        {
            for (int cx = firstX; cx <= lastX; cx++)
            {
                _rock.Paint(canvas, in view, this.Shaped(world, cx, cy, view.Cell, view.TileSize));
            }
        }

        // Every fall lies over all the rock, so no chunk's rock cuts its neighbour's water.
        for (int cy = firstY; cy <= lastY; cy++)
        {
            for (int cx = firstX; cx <= lastX; cx++)
            {
                _falls.Paint(canvas, in view, this.Shaped(world, cx, cy, view.Cell, view.TileSize), in cloud);
            }
        }
    }

    private ChunkSky Shaped(ChunkWorld2D world, int chunkX, int chunkY, float cell, float tileSize)
    {
        ChunkSky sky = _atlas.At(world, chunkX, chunkY);
        if (sky.BakedCell != cell)
        {
            _rockBaker.Bake(sky, world, cell, tileSize);
            FallBaker.Bake(sky, world, cell, tileSize);
            sky.BakedCell = cell;
        }

        return sky;
    }
}
