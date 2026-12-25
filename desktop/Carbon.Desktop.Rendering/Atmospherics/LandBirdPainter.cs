// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Draws the flocks of <see cref="AmbientLife"/> in the figures of <see cref="BirdPainter"/>, and their shadows on the
/// ground south-east of them. Reduced motion keeps the sky empty.
/// </summary>
internal sealed class LandBirdPainter
{
    // Vertices of one bird group stay under 96 quads: five birds of at most nine cells, painted in runs.
    private const int MostFlocks = 4;
    private const float TileSize = 32f;

    private static readonly ColorRgba s_shadow = new(0x12, 0x16, 0x28, 70);

    private GeometryBatch? _batch;
    private GeometryCellCanvas? _canvas;

    /// <summary>Draws the birds in the sky.</summary>
    public void Draw(GeometryBatch batch, in SkyFrame sky, in RectangleF view) => this.Paint(batch, in sky, in view, shadow: false);

    /// <summary>Draws their shadows (call with the ground, before anything stands on it).</summary>
    public void DrawShadows(GeometryBatch batch, in SkyFrame sky, in RectangleF view) => this.Paint(batch, in sky, in view, shadow: true);

    private void Paint(GeometryBatch batch, in SkyFrame sky, in RectangleF view, bool shadow)
    {
        float activity = AmbientLife.DayActivity(sky.Night, sky.Rain);
        if (activity <= 0.05f || sky.ReduceMotion || !AmbientLife.Flies(sky.Land))
        {
            return;
        }

        Vector2 offset = shadow ? AmbientLife.ShadowOffset(TileSize) : Vector2.Zero;
        RectangleF reach = new(view.X - offset.X, view.Y - offset.Y, view.Width, view.Height);
        Span<Flock> flocks = stackalloc Flock[MostFlocks];
        int count = AmbientLife.FlocksIn(in reach, sky.Time, flocks);
        if (count == 0)
        {
            return;
        }

        float cell = WildPixels.Of(batch);
        GeometryCellCanvas canvas = this.CanvasOf(batch);
        canvas.CellSize = cell;
        ColorRgba back = shadow ? s_shadow.WithAlphaFactor(activity) : BirdPainter.Back.WithAlphaFactor(activity * 0.95f);
        ColorRgba belly = shadow ? back : BirdPainter.Belly.WithAlphaFactor(activity * 0.95f);
        for (int f = 0; f < count; f++)
        {
            for (int i = 0; i < flocks[f].Birds; i++)
            {
                Vector2 at = AmbientLife.PlaceOf(in flocks[f], i, sky.Time) + offset;
                BirdPainter.Figure(
                    canvas, (int)MathF.Floor(at.X / cell), (int)MathF.Floor(at.Y / cell),
                    BirdFlight.Wing(flocks[f].Number, i, sky.Time), back, belly);
            }
        }
    }

    private GeometryCellCanvas CanvasOf(GeometryBatch batch)
    {
        if (_canvas is null || !ReferenceEquals(_batch, batch))
        {
            _batch = batch;
            _canvas = new GeometryCellCanvas(batch);
        }

        return _canvas;
    }
}
