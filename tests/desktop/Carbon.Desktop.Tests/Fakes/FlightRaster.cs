// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Flight;
using Carbon.Desktop.Rendering.World.Flight.Moments;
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

    /// <summary>Lays <paramref name="layer"/> over this picture, stretched to the box by the nearest cell.</summary>
    public void Lay(CellPicture layer, int x, int y, int width, int height)
    {
        for (int row = Math.Max(0, y); row < Math.Min(this.Rows, y + height); row++)
        {
            int from = (int)((row - y + 0.5f) * layer.Rows / height);
            for (int column = Math.Max(0, x); column < Math.Min(this.Columns, x + width); column++)
            {
                int source = (from * layer.Columns) + (int)((column - x + 0.5f) * layer.Columns / width);
                if (layer._color[source] != 0)
                {
                    int i = (row * this.Columns) + column;
                    _color[i] = layer._color[source];
                    _opaque[i] |= layer._opaque[source];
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

    public void Still(IFlightPainting painting, in StillBox box)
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

        this.Film.Lay(_stills[painting], box.X, box.Y, box.Width, box.Height);
    }

    public void Flame(int x, int row, float time, bool burning, bool still)
    {
    }

    public void Passenger(int x, int row, float time, int look, bool burning)
    {
    }

    public void Show(int fromRow, int toRow, float opacity) => this.Shown = (fromRow, toRow, opacity);
}
