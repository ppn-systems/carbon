// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Cells;

namespace Carbon.App.Rendering.World.Flight;

/// <summary>
/// A still picture of a flight, as large as the window in cells and a margin past both sides, painted once per flight and
/// window size.
/// </summary>
internal interface IFlightPainting
{
    void Paint(ICellCanvas canvas, in FlightView view);
}
