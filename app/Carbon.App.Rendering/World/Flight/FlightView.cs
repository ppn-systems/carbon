// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.World.Sky;
using Carbon.Contracts.Maps.Environment;

namespace Carbon.App.Rendering.World.Flight;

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
