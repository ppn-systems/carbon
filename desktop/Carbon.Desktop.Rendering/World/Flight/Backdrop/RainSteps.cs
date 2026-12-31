// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>Rain as short steps of cells, falling a little to the left.</summary>
internal static class RainSteps
{
    /// <summary>The colour of a drop, over its fainter tail.</summary>
    internal static readonly ColorRgba Drop = new(0xC4, 0xD8, 0xF4, 150);

    private static readonly ColorRgba s_tail = new(0xA8, 0xC0, 0xE4, 80);

    public static void Paint(ICellCanvas canvas, in FlightView view, float seconds)
    {
        // Gusts of drops with dry air between them.
        for (int gust = 0; gust < view.Columns / 14; gust++)
        {
            int gx = CellHash.Range(gust, 111, 0, view.Columns + 40);
            int gy = CellHash.Range(gust, 112, 0, view.Rows);
            for (int i = 0; i < 4; i++)
            {
                int key = (gust * 8) + i;
                int fall = (int)(seconds * (150 + CellHash.Range(key, 113, 0, 50)));
                int y = (gy + CellHash.Range(key, 114, -20, 20) + fall) % view.Rows;
                int x = gx + CellHash.Range(key, 115, -9, 9) - (fall / 4 % 40);
                canvas.Fill(x + 2, y - 3, 1, 2, s_tail);
                canvas.Fill(x + 1, y - 1, 1, 3, Drop);
                canvas.Fill(x, y + 2, 1, 3, Drop);
            }
        }
    }
}
