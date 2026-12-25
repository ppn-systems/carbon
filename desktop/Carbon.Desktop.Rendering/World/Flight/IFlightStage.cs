// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>Where <see cref="FlightScene"/> composes a frame, from the back to the front.</summary>
internal interface IFlightStage
{
    /// <summary>Gets the film's cells, for what is painted anew each frame.</summary>
    ICellCanvas Cells { get; }

    /// <summary>Gets the cells drawn over the film and over what it lets through.</summary>
    ICellCanvas Cover { get; }

    /// <summary>Adds a still picture, <paramref name="row"/> cells down from its place; it may not be painted yet.</summary>
    void Still(IFlightPainting painting, int row);

    /// <summary>Draws the burner's flame standing on cell (x, row).</summary>
    void Flame(int x, int row, float time, bool burning, bool still);

    /// <summary>Draws the hero standing in the basket with the feet on cell (x, row).</summary>
    void Passenger(int x, int row, float time);

    /// <summary>Says which rows of the film show, at which opacity; the world lies behind the others.</summary>
    void Show(int fromRow, int toRow, float opacity);
}
