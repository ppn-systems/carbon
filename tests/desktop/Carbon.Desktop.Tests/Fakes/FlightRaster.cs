// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>A picture of cells in memory: the last colour painted on each, and whether an opaque one ever was.</summary>
internal sealed class CellPicture(int columns, int rows) : ICellCanvas
{
    private readonly uint[] _color = new uint[columns * rows];
    private readonly bool[] _opaque = new bool[columns * rows];

    public int Columns { get; } = columns;

    public int Rows { get; } = rows;

    public int Offset { get; set; }

    public void Fill(int x, int y, int width, int height, ColorRgba color)
    {
        for (int row = Math.Max(0, y); row < Math.Min(this.Rows, y + height); row++)
        {
            for (int column = Math.Max(0, x + this.Offset); column < Math.Min(this.Columns, x + this.Offset + width); column++)
            {
                int i = (row * this.Columns) + column;
                if (color.A > 0)
                {
                    _color[i] = color.PackedValue;
                    _opaque[i] |= color.A == 255;
                }
            }
        }
    }

    public uint Color(int x, int y) => _color[(y * this.Columns) + x];

    public bool IsOpaque(int x, int y) => _opaque[(y * this.Columns) + x];

    /// <summary>Lays <paramref name="layer"/> over this picture with its upper left corner at (x, y).</summary>
    public void Lay(CellPicture layer, int x, int y)
    {
        for (int row = 0; row < layer.Rows; row++)
        {
            for (int column = 0; column < layer.Columns; column++)
            {
                if (layer._color[(row * layer.Columns) + column] != 0 &&
                    column + x >= 0 && column + x < this.Columns && row + y >= 0 && row + y < this.Rows)
                {
                    int i = ((row + y) * this.Columns) + column + x;
                    _color[i] = layer._color[(row * layer.Columns) + column];
                    _opaque[i] |= layer._opaque[(row * layer.Columns) + column];
                }
            }
        }
    }
}

/// <summary>A <see cref="IFlightStage"/> in memory, which paints at most one still picture a frame as the real one does.</summary>
internal sealed class FlightRaster(FlightView view) : IFlightStage
{
    private readonly FlightStillLedger _ledger = new();
    private readonly Dictionary<IFlightPainting, CellPicture> _stills = [];

    public CellPicture Film { get; private set; } = new(view.Columns, view.Rows);

    public (int From, int To, float Opacity) Shown { get; private set; }

    public int Painted => _stills.Count;

    public ICellCanvas Cells => this.Film;

    public ICellCanvas Cover { get; private set; } = new CellPicture(view.Columns, view.Rows);

    public void BeginFrame()
    {
        _ledger.BeginFrame();
        this.Film = new CellPicture(view.Columns, view.Rows);
        this.Cover = new CellPicture(view.Columns, view.Rows);
        this.Shown = default;
    }

    public void Still(IFlightPainting painting, int row)
    {
        if (!_ledger.IsPainted(painting))
        {
            if (!_ledger.TryPaint(painting))
            {
                return;
            }

            CellPicture picture = new(view.Grid.LayerColumns, view.Rows) { Offset = CellGrid.Margin };
            painting.Paint(picture, in view);
            _stills[painting] = picture;
        }

        this.Film.Lay(_stills[painting], -CellGrid.Margin, row);
    }

    public void Flame(int x, int row, float time, bool burning, bool still)
    {
    }

    public void Passenger(int x, int row, float time)
    {
    }

    public void Show(int fromRow, int toRow, float opacity) => this.Shown = (fromRow, toRow, opacity);
}
