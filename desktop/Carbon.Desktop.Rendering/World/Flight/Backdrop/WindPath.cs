// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>Where the wind lines are: a few groups of them that stream along the way and come round again.</summary>
internal static class WindPath
{
    public const int Groups = 4;
    public const int InGroup = 3;

    // Cells the wind runs in a second of travel, and how far past the window it goes before it comes round.
    private const float Sideways = 235f;
    private const int Run = 260;

    /// <summary>Returns line <paramref name="line"/> of group <paramref name="group"/> after <paramref name="travel"/> seconds.</summary>
    public static WindLine Place(in FlightView view, int group, int line, float travel, bool ascending)
    {
        int key = (group * InGroup) + line;
        int wrap = view.Columns + Run;
        int stream = FlightHeading.Stream(ascending);
        float start = CellHash.Range(group, 141, 0, wrap) + CellHash.Range(key, 142, 0, 26);
        float along = (((start + (stream * Sideways * travel)) % wrap) + wrap) % wrap;
        int row = (view.Rows * (12 + (group * 21)) / 100) + CellHash.Range(group, 143, -9, 9) + (line * 5) + CellHash.Range(key, 144, -1, 1);
        row += (int)MathF.Round(FlightHeading.Climb(ascending) * 24f * travel);
        return new WindLine((int)along - (Run / 2), row, CellHash.Range(key, 145, 4, 10));
    }
}
