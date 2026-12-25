// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Draws the moored <see cref="Carbon.Maps.Building.Structures.StructureKind.AirshipBalloon"/> landmarks on the top
/// foreground layer (ADR-050): the same cells the flight shows, at the size of the world's art pixel.
/// </summary>
internal sealed class AirshipBalloonRenderer
{
    // The art pixel when the world is not drawn on a pixel grid.
    private const float FallbackCell = 1.5f;

    // The moored balloon's cell is this many art pixels, whole so that it stays on the world's grid: the landmark stands
    // as large as the world needs it, which one art pixel a cell would halve.
    private const int ArtPixelsPerCell = 2;

    // How far above the ground the basket floats, in cells.
    private const int Hover = 3;

    private static readonly ColorRgba s_burnerLight = new(255, 176, 86, 255);

    private GeometryCellCanvas? _canvas;
    private GeometryBatch? _batch;

    public void Draw(
        GeometryBatch batch,
        ReadOnlySpan<(int Tx, int Ty)> balloons,
        List<PointLight> lights,
        float tileSize,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float animTime,
        float night,
        float rain,
        bool still)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(lights);
        if (balloons.IsEmpty)
        {
            return;
        }

        int minTx = (int)MathF.Floor(minX / tileSize) - 2;
        int maxTx = (int)MathF.Ceiling(maxX / tileSize) + 2;
        int minTy = (int)MathF.Floor(minY / tileSize) - 2;
        int maxTy = (int)MathF.Ceiling(maxY / tileSize) + 5;
        for (int i = 0; i < balloons.Length; i++)
        {
            (int tx, int ty) = balloons[i];
            if (tx >= minTx && tx <= maxTx && ty >= minTy && ty <= maxTy)
            {
                this.DrawMoored(batch, lights, new Vector2((tx + 0.5f) * tileSize, (ty + 0.5f) * tileSize), animTime, night, rain, still);
            }
        }
    }

    private void DrawMoored(GeometryBatch batch, List<PointLight> lights, Vector2 anchor, float time, float night, float rain, bool still)
    {
        if (!ReferenceEquals(_batch, batch))
        {
            _batch = batch;
            _canvas = new GeometryCellCanvas(batch);
        }

        float art = batch.MinLineThickness > 0f ? batch.MinLineThickness : FallbackCell;
        float cell = art * ArtPixelsPerCell;
        Vector2 ground = WildPixels.Snap(anchor + new Vector2(0f, 9f), art);
        GeometryCellCanvas canvas = _canvas!;
        canvas.CellSize = cell;
        canvas.Origin = ground;

        DockedBalloonMotion motion = DockedBalloonMotion.At(time, anchor, rain, still);
        int foot = -Hover - motion.Bob;
        bool burning = BurnerRhythm.Burns(time, rising: false, steady: false) && !still;
        BalloonPose pose = new(motion.Lean, burning, still ? 0 : (int)(time * 7f) % 3, night > 0.35f);

        BalloonMooring.PaintShadow(canvas, motion.Bob);
        BalloonMooring.PaintRear(canvas, foot);
        BalloonPainter.PaintBack(canvas, 0, foot, in pose);
        Vector2 mouth = ground + (new Vector2(0.5f, foot + BalloonShape.BurnerRow) * cell);
        BurnerFlame.Draw(batch, mouth, cell, time, burning, still);
        BalloonPainter.PaintFront(canvas, 0, foot, in pose);
        BalloonMooring.PaintFront(canvas, foot);
        lights.Add(new PointLight(mouth, 130f + (60f * night), s_burnerLight, (0.55f + (0.55f * night)) * (burning ? 1f : 0.75f)));
    }
}
