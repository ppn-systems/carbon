// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.World.Underground;
using Carbon.Contracts.Maps.Travel;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Hud.Composition;

/// <summary>
/// The climb down the shaft and up the ascent: when a change between the caverns and the underworld starts its film, and how
/// much of it is left. With the HUD hidden there is none.
/// </summary>
internal sealed class DeepClimb
{
    // A frame that builds a world takes long; the film must not jump over what it was to show meanwhile.
    private const float LongestStep = 1f / 15f;

    // However slow the frames, the film does not cover the world longer than this.
    private const float LongestFilm = 3f;

    private GeometryCellCanvas? _canvas;
    private GeometryBatch? _batch;
    private string? _lastWorldId;
    private float _shown;

    /// <summary>Gets the seconds of the film that have run.</summary>
    public float Elapsed { get; private set; }

    /// <summary>Gets whether a film is running.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>Gets whether the running film goes down.</summary>
    public bool Down { get; private set; }

    /// <summary>Notices a climb, once a frame. One made while the HUD is hidden passes without a film.</summary>
    /// <param name="terrain">The land the hero is in.</param>
    /// <param name="shown">Whether the HUD is drawn; hiding it ends a running film.</param>
    public void Watch(IWorldTerrainView terrain, bool shown)
    {
        if (!terrain.IsReady)
        {
            return;
        }

        string world = terrain.WorldId;
        if (!string.Equals(_lastWorldId, world, StringComparison.Ordinal))
        {
            bool down = Is(_lastWorldId, WorldPortalTargets.Caverns) && Is(world, WorldPortalTargets.Underworld);
            bool up = Is(_lastWorldId, WorldPortalTargets.Underworld) && Is(world, WorldPortalTargets.Caverns);
            this.IsRunning = down || up;
            this.Down = down;
            this.Elapsed = 0f;
            _shown = 0f;
            _lastWorldId = world;
        }

        if (!shown)
        {
            this.IsRunning = false;
        }
    }

    /// <summary>Draws this frame of a running film over the whole window, then moves it on; no batch may be open.</summary>
    public void Draw(GeometryBatch batch, int windowWidth, int windowHeight, float frameDt, bool reduceMotion)
    {
        if (!this.IsRunning)
        {
            return;
        }

        CellGrid grid = CellGrid.For(windowWidth, windowHeight);
        if (!ReferenceEquals(_batch, batch))
        {
            _batch = batch;
            _canvas = new GeometryCellCanvas(batch);
        }

        _canvas!.CellSize = grid.Cell;
        batch.Begin(ScreenProjection.TopLeft(windowWidth, windowHeight));
        DeepClimbFilm.Paint(_canvas, in grid, this.Elapsed, this.Down, reduceMotion);
        batch.End();
        this.Step(frameDt, reduceMotion);
    }

    /// <summary>Moves the film on: by a short step at most, and to its end once it has been shown too long.</summary>
    public void Step(float frameDt, bool reduceMotion)
    {
        // The time of the first frame passed before the film was on the screen.
        _shown += this.Elapsed > 0f ? frameDt : 0f;
        this.Elapsed += MathF.Min(frameDt, LongestStep);
        if (_shown >= LongestFilm || this.Elapsed >= (reduceMotion ? DeepClimbFilm.StillDuration : DeepClimbFilm.Duration))
        {
            this.IsRunning = false;
        }
    }

    private static bool Is(string? world, string id) => string.Equals(world, id, StringComparison.Ordinal);
}
