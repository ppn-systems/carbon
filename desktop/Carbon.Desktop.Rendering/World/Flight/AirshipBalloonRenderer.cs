// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Flight.Balloon;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// Draws the moored <see cref="Carbon.Contracts.Maps.Building.StructureKind.AirshipBalloon"/> landmarks on the top
/// foreground layer (ADR-050): the same cells the flight shows, on the world's art pixel grid and about as large in the world at every window size.
/// </summary>
internal sealed class AirshipBalloonRenderer
{
    // The art pixel when the world is not drawn on a pixel grid.
    private const float FallbackCell = 1.5f;

    // The world size a cell of the moored balloon aims for, which keeps the landmark as large as the world needs it.
    private const float CellWorldSize = 1.55f;

    // How far above the ground the basket floats, in cells.
    private const int Hover = 3;

    // Cells from the ground to the top of the pennant at the highest bob: how far below the view a balloon still shows.
    private const int RowsAboveGround = Hover + DockedBalloonMotion.Travel + BalloonShape.PennantRows - BalloonShape.CrownRow;

    // Half the width of the envelope in cells.
    private const int HalfSpread = 23;

    // A warm pool on the grass: orange enough that green ground is not turned lime.
    private static readonly ColorRgba s_burnerLight = new(255, 138, 82, 255);

    private GeometryCellCanvas? _canvas;
    private GeometryBatch? _batch;

    /// <summary>Returns the side of a moored cell in world units: the whole number of art pixels nearest its aim.</summary>
    internal static float CellFor(float art) => art * Math.Max(1, (int)MathF.Round(CellWorldSize / art));

    public void Draw(
        GeometryBatch batch, ReadOnlySpan<(int Tx, int Ty)> balloons, List<PointLight> lights, float tileSize, in ViewBounds view,
        in BalloonSky sky, HeroSight sight, ReadOnlySpan<(int Tx, int Ty)> flaring = default)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(lights);
        ArgumentNullException.ThrowIfNull(sight);
        if (balloons.IsEmpty)
        {
            return;
        }

        int minTx = (int)MathF.Floor(view.MinX / tileSize) - 2;
        int maxTx = (int)MathF.Ceiling(view.MaxX / tileSize) + 2;
        int minTy = (int)MathF.Floor(view.MinY / tileSize) - 2;
        float art = batch.MinLineThickness > 0f ? batch.MinLineThickness : FallbackCell;
        int maxTy = (int)MathF.Ceiling((view.MaxY + (RowsAboveGround * CellFor(art))) / tileSize);
        for (int i = 0; i < balloons.Length; i++)
        {
            (int tx, int ty) = balloons[i];
            if (tx >= minTx && tx <= maxTx && ty >= minTy && ty <= maxTy)
            {
                ulong key = (2UL << 62) | ((ulong)(uint)tx << 31) | (uint)ty;
                this.DrawMoored(
                    batch, lights, new Vector2((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize), art, in sky, sight, key, flaring.Contains((tx, ty)));
            }
        }
    }

    private void DrawMoored(
        GeometryBatch batch, List<PointLight> lights, Vector2 anchor, float art, in BalloonSky sky, HeroSight sight, ulong key, bool flare)
    {
        (float time, float night, bool still, bool steady, WindField wind) = sky;
        if (!ReferenceEquals(_batch, batch))
        {
            _batch = batch;
            _canvas = new GeometryCellCanvas(batch);
        }

        float cell = CellFor(art);
        Vector2 ground = WildPixels.Snap(anchor + new Vector2(0f, 9f), art);
        GeometryCellCanvas canvas = _canvas!;
        canvas.CellSize = cell;
        canvas.Origin = ground;

        DockedBalloonMotion motion = DockedBalloonMotion.At(time, anchor, in wind, still);
        int foot = -Hover - motion.Bob;
        // Someone about to board: the burner stands high and stays lit (ADR-187 D5).
        bool burning = flare || (BurnerRhythm.Burns(time, rising: false, steady) && !still);
        BalloonPose pose = new(motion.Lean, burning, still ? 0 : (int)(time * 7f) % 3, LampRule.Lit(night));

        RectangleF drawn = new(ground.X - (HalfSpread * cell), ground.Y + ((foot + BalloonShape.CrownRow) * cell), 2 * HalfSpread * cell, -BalloonShape.CrownRow * cell);
        byte opacity = sight.Over(key, in drawn);
        canvas.Opacity = 1f;
        BalloonMooring.PaintShadow(canvas, motion.Bob);
        canvas.Opacity = opacity / 255f;
        BalloonMooring.PaintRear(canvas, foot);
        BalloonPainter.PaintBack(canvas, 0, foot, in pose);
        Vector2 mouth = ground + (new Vector2(0.5f, foot + BalloonShape.BurnerRow) * cell);
        // The flame stands out of sight while the envelope is see-through.
        if (opacity == byte.MaxValue)
        {
            BurnerFlame.Draw(batch, mouth, flare ? cell * 1.5f : cell, time, burning, still);
        }

        BalloonPainter.PaintFront(canvas, 0, foot, in pose);
        BalloonMooring.PaintFront(canvas, foot);
        float reach = flare ? 1.35f : 1f;
        lights.Add(new PointLight(mouth, (105f + (15f * night)) * reach, s_burnerLight, (0.42f + (0.16f * night)) * reach * (burning ? 1f : 0.72f)));
    }
}
