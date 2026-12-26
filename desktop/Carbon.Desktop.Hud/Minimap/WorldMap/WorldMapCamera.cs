// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// The view of the World Map: the centre and radius it is meant to have, and those it shows on the way there. What is
/// shown is a function of the time and of the last movement alone. A step of zoom eases with the tile under the cursor
/// held in place; a move within a plot glides. A still map is always where it is meant to be.
/// </summary>
public sealed class WorldMapCamera
{
    /// <summary>Default view radius in world tiles.</summary>
    public const float DefaultRadiusTiles = 72f;

    /// <summary>Closest allowed zoom radius in world tiles.</summary>
    public const float MinRadiusTiles = 24f;

    /// <summary>Farthest allowed zoom radius in world tiles.</summary>
    public const float MaxRadiusTiles = 640f;

    /// <summary>What one step of the wheel or of a zoom button multiplies the radius by, on the way in.</summary>
    public const float ZoomStep = 0.84f;

    internal const double ZoomSeconds = 0.16;
    internal const double GlideSeconds = 0.2;

    // The movement under way: from here, begun then, for so long.
    private Vector2 _fromCentre;
    private float _fromRadius = DefaultRadiusTiles;
    private double _start;
    private double _duration;

    // While a zoom is under way: the tile held, and where on the plot it is held, in half plot heights from its middle.
    private Vector2 _heldTile;
    private Vector2 _heldAt;
    private bool _holds;

    /// <summary>Gets the centre the view is meant to have, in world tiles.</summary>
    public Vector2 Centre { get; private set; }

    /// <summary>Gets the radius the view is meant to have, in world tiles.</summary>
    public float Radius { get; private set; } = DefaultRadiusTiles;

    /// <summary>Gets whether the view has been put somewhere since the map was bound.</summary>
    public bool IsPlaced { get; private set; }

    /// <summary>Gets or sets whether the map holds still, so every movement is over at once.</summary>
    internal bool Still { get; set; }

    /// <summary>Puts the view on <paramref name="tile"/> at once, at the radius it has.</summary>
    public void Place(Vector2 tile)
    {
        this.Centre = tile;
        this.IsPlaced = true;
        this.Rest();
    }

    /// <summary>Gives the view <paramref name="radius"/> at once.</summary>
    public void SetRadius(float radius)
    {
        this.Radius = Math.Clamp(radius, MinRadiusTiles, MaxRadiusTiles);
        this.Rest();
    }

    /// <summary>Gets the view shown in <paramref name="layout"/> at <paramref name="now"/>.</summary>
    internal WorldMapView View(in WorldMapLayout layout, double now)
    {
        // The kept radius stays within what this window may show, so the next step in answers at once.
        this.Radius = Math.Min(this.Radius, WorldMapZoomLimit.MaxRadius(in layout.MapViewport));
        (Vector2 centre, float radius) = this.At(now);
        return new(centre.X, centre.Y, radius, layout.MapViewport);
    }

    /// <summary>
    /// Takes <paramref name="steps"/> of zoom (positive in) on top of what is wanted, holding the tile now under
    /// <paramref name="cursor"/> where it is. With no cursor nothing is held, and the wanted centre stays.
    /// </summary>
    internal void Zoom(int steps, Vector2? cursor, in WorldMapLayout layout, double now)
    {
        if (steps == 0)
        {
            return;
        }

        RectangleF map = layout.MapViewport;
        (Vector2 centre, float radius) = this.At(now);
        this.Start(centre, radius, now, ZoomSeconds);
        float farthest = WorldMapZoomLimit.MaxRadius(in map);
        this.Radius = Math.Clamp(Math.Min(this.Radius, farthest) * MathF.Pow(ZoomStep, steps), MinRadiusTiles, farthest);
        _holds = cursor is not null;
        if (cursor is { } held)
        {
            (float x, float y) = new WorldMapView(centre.X, centre.Y, radius, map).ScreenToTile(held);
            _heldTile = new Vector2(x, y);
            _heldAt = (_heldTile - centre) / radius;
            this.Centre = _heldTile - (_heldAt * this.Radius);
        }
    }

    /// <summary>Moves to <paramref name="tile"/>: a glide when it is less than one plot away, else a jump.</summary>
    internal void GlideTo(Vector2 tile, in WorldMapLayout layout, double now)
    {
        (Vector2 centre, float radius) = this.At(now);
        WorldMapView shown = new(centre.X, centre.Y, radius, layout.MapViewport);
        bool near = MathF.Abs(tile.X - centre.X) < shown.HalfTilesX * 2f && MathF.Abs(tile.Y - centre.Y) < radius * 2f;
        this.Start(near ? centre : tile, radius, now, GlideSeconds);
        _holds = false;
        this.Centre = tile;
        this.IsPlaced = true;
    }

    /// <summary>Stops the movement where it is.</summary>
    internal void Stop(double now)
    {
        (Vector2 centre, float radius) = this.At(now);
        this.Centre = centre;
        this.Radius = radius;
        this.Rest();
    }

    /// <summary>Gets the centre and radius shown at <paramref name="now"/>.</summary>
    internal (Vector2 Centre, float Radius) At(double now)
    {
        if (this.Still || _duration <= 0.0 || now >= _start + _duration)
        {
            return (this.Centre, this.Radius);
        }

        float eased = UiMotion.EaseOutCubic((float)((now - _start) / _duration));
        float radius = _fromRadius + ((this.Radius - _fromRadius) * eased);
        return (_holds ? _heldTile - (_heldAt * radius) : Vector2.Lerp(_fromCentre, this.Centre, eased), radius);
    }

    private void Start(Vector2 centre, float radius, double now, double duration)
    {
        _fromCentre = centre;
        _fromRadius = radius;
        _start = now;
        _duration = duration;
    }

    private void Rest()
    {
        _duration = 0.0;
        _holds = false;
    }
}
