// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>Three birds that cross the day sky, flapping.</summary>
internal static class BirdFlock
{
    private static readonly ColorRgba s_bird = new(0x26, 0x2A, 0x4C);
    private static readonly (int X, int Y)[] s_places = [(0, 0), (13, 7), (-10, 9)];

    public static void Paint(ICellCanvas canvas, in FlightView view, float seconds)
    {
        int left = (view.Columns * 25 / 100) + (int)(seconds * 14f);
        int top = view.Rows * 34 / 100;
        for (int i = 0; i < s_places.Length; i++)
        {
            (int x, int y) = s_places[i];
            x += left;
            y += top - (int)(seconds * 3f);
            bool up = ((int)(seconds * 7f) + i) % 2 == 0;
            canvas.Fill(x, y, 2, 1, s_bird);
            if (up)
            {
                canvas.Fill(x - 2, y - 1, 2, 1, s_bird);
                canvas.Fill(x + 2, y - 1, 2, 1, s_bird);
                canvas.Fill(x - 3, y - 2, 1, 1, s_bird);
                canvas.Fill(x + 4, y - 2, 1, 1, s_bird);
            }
            else
            {
                canvas.Fill(x - 3, y, 3, 1, s_bird);
                canvas.Fill(x + 2, y, 3, 1, s_bird);
                canvas.Fill(x - 4, y + 1, 1, 1, s_bird);
                canvas.Fill(x + 5, y + 1, 1, 1, s_bird);
            }
        }
    }
}
