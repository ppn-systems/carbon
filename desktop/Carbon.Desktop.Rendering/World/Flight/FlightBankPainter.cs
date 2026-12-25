// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight;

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

        // What lies far off takes the colour of the sky behind it, in opaque cells.
        SkyPalette palette = view.Palette;
        int row = Math.Clamp((int)middle.Y, 0, view.Rows - 1);
        ColorRgba sky = palette.Sky(SkyBands.At(0, row, view.Rows));
        Span<ColorRgba> tones =
        [
            Toward(palette.CloudLit, sky, layer.Haze),
            Toward(palette.CloudBody, sky, layer.Haze),
            Toward(palette.CloudUnder, sky, layer.Haze),
        ];
        bank.Paint(canvas, x, y, tones);
    }

    private static ColorRgba Toward(ColorRgba color, ColorRgba sky, float share) => new(
        (byte)(color.R + ((sky.R - color.R) * share)),
        (byte)(color.G + ((sky.G - color.G) * share)),
        (byte)(color.B + ((sky.B - color.B) * share)));
}
