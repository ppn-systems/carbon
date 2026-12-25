// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>Which band of sky a cell takes: six bands, each joined to the next by ordered dither.</summary>
internal static class SkyBands
{
    // The share of a band on each side of a join where both bands stand mixed.
    private const float Reach = 0.22f;

    /// <summary>Returns the band of cell (x, y) of a sky <paramref name="rows"/> high.</summary>
    public static int At(int x, int y, int rows)
    {
        float place = (y + 0.5f) / rows * FlightPalette.Bands;
        int band = Math.Clamp((int)place, 0, FlightPalette.Bands - 1);
        float into = place - band;
        if (into > 1f - Reach && band < FlightPalette.Bands - 1)
        {
            return CellCanvasShapes.Dither(x, y, (into - (1f - Reach)) / Reach * 0.5f) ? band + 1 : band;
        }

        if (into < Reach && band > 0)
        {
            return CellCanvasShapes.Dither(x, y, (Reach - into) / Reach * 0.5f) ? band - 1 : band;
        }

        return band;
    }
}
