// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Sky;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>What the pictures of a flight are painted for: the window's grid and the light of the film.</summary>
internal readonly record struct FlightView(CellGrid Grid, FlightLight Light)
{
    public int Columns => this.Grid.Columns;

    public int Rows => this.Grid.Rows;

    public SkyPalette Palette => this.Light.Palette;

    public float Hour => this.Light.Hour;

    public MoonPhase Moon => this.Light.Moon;

    public bool LampsLit => this.Light.LampsLit;
}
