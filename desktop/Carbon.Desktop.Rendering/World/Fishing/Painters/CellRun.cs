// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Fishing.Painters;

/// <summary>Gathers the cells of a thin path into straight runs, so that each run is one quad.</summary>
internal struct CellRun
{
    private int _x;
    private int _y;
    private int _columns;
    private int _rows;

    /// <summary>Takes the next point of the path.</summary>
    public void Add(GeometryBatch batch, float px, Vector2 at, ColorRgba color)
    {
        int x = (int)MathF.Floor(at.X / px);
        int y = (int)MathF.Floor(at.Y / px);
        if (_columns > 0)
        {
            if (x >= _x && x < _x + _columns && y >= _y && y < _y + _rows)
            {
                return;
            }

            if (_rows == 1 && y == _y && (x == _x - 1 || x == _x + _columns))
            {
                _x = Math.Min(_x, x);
                _columns++;
                return;
            }

            if (_columns == 1 && x == _x && (y == _y - 1 || y == _y + _rows))
            {
                _y = Math.Min(_y, y);
                _rows++;
                return;
            }

            this.Flush(batch, px, color);
        }

        (_x, _y, _columns, _rows) = (x, y, 1, 1);
    }

    /// <summary>Draws the run in hand.</summary>
    public void Flush(GeometryBatch batch, float px, ColorRgba color)
    {
        if (_columns > 0)
        {
            PixelGround.Block(batch, px, _x, _y, _columns, _rows, color);
            _columns = 0;
        }
    }
}
