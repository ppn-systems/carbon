// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>
/// A canvas that paints only where the sky is open, so what lies far below passes under the island instead of over
/// it. A chamfered tile is open below its slant.
/// </summary>
internal sealed class OpenSkyCanvas(SkyAtlas atlas) : ICellCanvas
{
    // Columns are negative west of the world's origin.
    private const int NoRun = int.MinValue;

    private ICellCanvas? _canvas;
    private ChunkWorld2D? _world;
    private float _cell;
    private float _tileSize;
    private int _left;
    private int _right;
    private int _top;
    private int _bottom;

    /// <summary>Sets what is painted on and the part of the world that shows.</summary>
    public void Begin(ICellCanvas canvas, ChunkWorld2D world, in SkyView view)
    {
        (_canvas, _world, _cell, _tileSize) = (canvas, world, view.Cell, view.TileSize);
        (_left, _top) = (view.CellOf(view.Bounds.X) - 1, view.CellOf(view.Bounds.Y) - 1);
        (_right, _bottom) = (view.CellOf(view.Bounds.X + view.Bounds.Width) + 2, view.CellOf(view.Bounds.Y + view.Bounds.Height) + 2);
    }

    /// <inheritdoc/>
    public void Fill(int x, int y, int width, int height, ColorRgba color)
    {
        int left = Math.Max(x, _left);
        int right = Math.Min(x + width, _right);
        int top = Math.Max(y, _top);
        int bottom = Math.Min(y + height, _bottom);
        while (top < bottom && left < right)
        {
            // One tile row at a time: whole tiles of sky stay whole rectangles.
            int tileY = (int)MathF.Floor((top + 0.5f) * _cell / _tileSize);
            int rowEnd = Math.Min(bottom, this.FirstCellOf((tileY + 1) * _tileSize));
            rowEnd = Math.Max(rowEnd, top + 1);
            this.FillRow(left, right, top, rowEnd, tileY, color);
            top = rowEnd;
        }
    }

    private void FillRow(int left, int right, int top, int bottom, int tileY, ColorRgba color)
    {
        int tileX = (int)MathF.Floor((left + 0.5f) * _cell / _tileSize);
        int run = NoRun;
        for (int column = left; column < right; tileX++)
        {
            int end = Math.Min(right, Math.Max(column + 1, this.FirstCellOf((tileX + 1) * _tileSize)));
            byte tile = atlas.TileAt(_world!, tileX, tileY);
            if (ChunkSkySurvey.BiomeOf(tile) == BiomeKind.SkyAbyss)
            {
                run = run == NoRun ? column : run;
            }
            else
            {
                this.Flush(ref run, column, top, bottom, color);
                RimShape shape = ChunkSkySurvey.ShapeOf(tile);
                if (shape != RimShape.Straight)
                {
                    this.FillBelowSlant(new RimTile(tileX, tileY, shape, default, false, false), column, end, top, bottom, color);
                }
            }

            column = end;
        }

        this.Flush(ref run, right, top, bottom, color);
    }

    private void FillBelowSlant(in RimTile rim, int left, int right, int top, int bottom, ColorRgba color)
    {
        for (int column = left; column < right; column++)
        {
            int lip = (int)MathF.Round(rim.LipAt((column + 0.5f) * _cell, _tileSize) / _cell);
            int from = Math.Max(top, lip);
            if (from < bottom)
            {
                _canvas!.Fill(column, from, 1, bottom - from, color);
            }
        }
    }

    private void Flush(ref int run, int end, int top, int bottom, ColorRgba color)
    {
        if (run != NoRun && end > run)
        {
            _canvas!.Fill(run, top, end - run, bottom - top, color);
        }

        run = NoRun;
    }

    // The first art pixel whose centre lies at or past a world coordinate.
    private int FirstCellOf(float world) => (int)MathF.Ceiling((world / _cell) - 0.5f);
}
