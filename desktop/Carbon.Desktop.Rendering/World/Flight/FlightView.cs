// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>What the still pictures of a flight are painted for: the window's grid, the hour's colours, the moon and the lamps.</summary>
internal readonly record struct FlightView(CellGrid Grid, SkyPalette Palette, MoonPhase Moon, bool LampsLit)
{
    public int Columns => this.Grid.Columns;

    public int Rows => this.Grid.Rows;
}
