// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Flight.Backdrop;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Desktop.Rendering.World.Sky.Clouds;
using Carbon.Desktop.Rendering.World.Sky.Islands;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Moments;

/// <summary>Paints one layer of a flight's cloud banks, the town's shapes (<see cref="CloudBankShapes"/>).</summary>
internal sealed class FlightBankPainter
{
    private readonly CloudBankShapes _shapes = new();

    /// <summary>Paints <paramref name="layer"/> where <paramref name="travel"/> seconds of way at <paramref name="pace"/> have carried it.</summary>
    public void Paint(ICellCanvas canvas, in FlightView view, FlightBankLayer layer, FlightBankLayer pace, float travel, bool ascending)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(layer);
        ArgumentNullException.ThrowIfNull(pace);
        CloudLayer grid = layer.Grid;
        int reach = _shapes.At(grid.Depth, 0).Width;
        for (int lane = 0; lane < layer.Lanes.Length; lane++)
        {
            Vector2 offset = FlightBankDrift.Offset(layer, pace, lane, view.Rows, travel, ascending);
            (int first, int last) = CloudPlacement.Grid(0f, view.Columns, offset.X, grid.Width, reach);
            for (int column = first; column <= last; column++)
            {
                if (CloudPlacement.TryPlace(in grid, column, lane, offset, out Vector2 middle, out int variant))
                {
                    this.Bank(canvas, in view, layer, variant, middle);
                }
            }
        }
    }

    private void Bank(ICellCanvas canvas, in FlightView view, FlightBankLayer layer, int variant, Vector2 middle)
    {
        CellSprite bank = _shapes.At(layer.Grid.Depth, variant);
        int x = (int)MathF.Floor(middle.X) - (bank.Width / 2);
        int y = (int)MathF.Floor(middle.Y) - (bank.Height / 2);
        if (x >= view.Columns || x + bank.Width <= 0 || y >= view.Rows || y + bank.Height <= 0)
        {
            return;
        }

        SkyPalette palette = view.Palette;
        int row = (int)middle.Y;
        Span<ColorRgba> tones =
        [
            SkyHaze.At(in view, palette.CloudLit, row, layer.Haze),
            SkyHaze.At(in view, palette.CloudBody, row, layer.Haze),
            SkyHaze.At(in view, palette.CloudUnder, row, layer.Haze),
        ];
        bank.Paint(canvas, x, y, tones);
    }
}
