// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>
/// The stage of the smithy as a grid of square art pixels (docs/art/look.md rule 1): everything on it is whole cells,
/// clipped to the stage, and can be nudged by cells for a shake. A value over the frame's batch; nothing is allocated.
/// </summary>
internal readonly struct StageCanvas
{
    /// <summary>Canvas pixels in one art pixel of the stage.</summary>
    public const float Cell = 2f;

    private readonly GeometryBatch _batch;
    private readonly float _left;
    private readonly float _top;
    private readonly int _shiftColumn;
    private readonly int _shiftRow;

    public StageCanvas(GeometryBatch batch, in RectangleF stage, int shiftColumn = 0, int shiftRow = 0)
        : this(batch, MathF.Floor(stage.X), MathF.Floor(stage.Y), (int)(stage.Width / Cell), (int)(stage.Height / Cell), shiftColumn, shiftRow)
    {
    }

    private StageCanvas(GeometryBatch batch, float left, float top, int columns, int rows, int shiftColumn, int shiftRow)
    {
        _batch = batch;
        _left = left;
        _top = top;
        this.Columns = columns;
        this.Rows = rows;
        _shiftColumn = shiftColumn;
        _shiftRow = shiftRow;
    }

    public int Columns { get; }

    public int Rows { get; }

    /// <summary>Returns the same stage nudged by whole cells.</summary>
    public StageCanvas Shifted(int columns, int rows) =>
        new(_batch, _left, _top, this.Columns, this.Rows, _shiftColumn + columns, _shiftRow + rows);

    /// <summary>One art pixel.</summary>
    public void Dot(int column, int row, ColorRgba color) => this.Fill(column, row, 1, 1, color);

    /// <summary>A block of cells, cut to the stage.</summary>
    public void Fill(int column, int row, int columns, int rows, ColorRgba color)
    {
        int left = Math.Max(0, column + _shiftColumn);
        int top = Math.Max(0, row + _shiftRow);
        int right = Math.Min(this.Columns, column + _shiftColumn + columns);
        int bottom = Math.Min(this.Rows, row + _shiftRow + rows);
        if (right <= left || bottom <= top || color.A == 0)
        {
            return;
        }

        _batch.FillRectangle(new RectangleF(_left + (left * Cell), _top + (top * Cell), (right - left) * Cell, (bottom - top) * Cell), color);
    }

    /// <summary>A filled ellipse with a hard edge, row by row.</summary>
    public void Disk(int column, int row, int radiusX, int radiusY, ColorRgba color)
    {
        for (int y = -radiusY; y <= radiusY; y++)
        {
            float t = y / (radiusY + 0.5f);
            int half = (int)MathF.Round(radiusX * MathF.Sqrt(MathF.Max(0f, 1f - (t * t))));
            this.Fill(column - half, row + y, (half * 2) + 1, 1, color);
        }
    }

    /// <summary>The one-cell outline of an ellipse, every <paramref name="step"/>-th cell of it.</summary>
    public void Ring(int column, int row, int radius, ColorRgba color, int step = 1)
    {
        if (radius <= 0)
        {
            this.Dot(column, row, color);
            return;
        }

        int cells = Math.Max(8, (int)(radius * MathF.Tau));
        for (int i = 0; i < cells; i += step)
        {
            float a = i * (MathF.Tau / cells);
            this.Dot(column + (int)MathF.Round(MathF.Cos(a) * radius), row + (int)MathF.Round(MathF.Sin(a) * radius), color);
        }
    }
}
