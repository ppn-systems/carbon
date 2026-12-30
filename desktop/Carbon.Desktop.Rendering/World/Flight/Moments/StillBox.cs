// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Flight.Moments;

/// <summary>Where a still picture is laid in the film, in whole cells; larger than the picture, it shows it larger.</summary>
internal readonly record struct StillBox(int X, int Y, int Width, int Height)
{
    /// <summary>Returns the picture at its own size, <paramref name="row"/> cells down from its place.</summary>
    public static StillBox At(in FlightView view, int row) => new(-CellGrid.Margin, row, view.Grid.LayerColumns, view.Rows);
}
