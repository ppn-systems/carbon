// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Flight.Moments;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>Where <see cref="FlightScene"/> composes a frame, from the back to the front.</summary>
internal interface IFlightStage
{
    /// <summary>Gets the film's cells, for what is painted anew each frame.</summary>
    ICellCanvas Cells { get; }

    /// <summary>Gets the cells drawn over the film and over what it lets through.</summary>
    ICellCanvas Cover { get; }

    /// <summary>Adds a still picture in <paramref name="box"/>; it may not be painted yet.</summary>
    void Still(IFlightPainting painting, in StillBox box);

    /// <summary>Draws the burner's flame standing on cell (x, row).</summary>
    void Flame(int x, int row, float time, bool burning, bool still);

    /// <summary>
    /// Draws the hero standing in the basket with the feet on cell (x, row), looking to the side <paramref name="look"/>,
    /// lit from below while <paramref name="burning"/>.
    /// </summary>
    void Passenger(int x, int row, float time, int look, bool burning);

    /// <summary>Says which rows of the film show, at which opacity; the world lies behind the others.</summary>
    void Show(int fromRow, int toRow, float opacity);
}
