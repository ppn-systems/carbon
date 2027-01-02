// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.App.Rendering.World.Structures.Bakers;

/// <summary>
/// The sign of the people who built the ruins: a drop-shaped flame over three crossing roots, cut as a dark groove into a
/// court's floor and into a standing stone. In cells from its middle.
/// </summary>
internal static class RootFlame
{
    private static readonly (int X, int Y, int Wide, int High)[] s_cells = Cells();

    /// <summary>Gets the cells of the groove.</summary>
    public static ReadOnlySpan<(int X, int Y, int Wide, int High)> Groove => s_cells;

    private static (int X, int Y, int Wide, int High)[] Cells()
    {
        // The flame: its tip, its two flanks, the round foot and the tongue inside.
        (int X, int Y, int Wide, int High)[] flame =
        [
            (1, -15, 2, 3), (0, -12, 2, 2), (-2, -10, 2, 2), (-4, -8, 2, 2), (-6, -6, 2, 6), (-5, 0, 2, 2), (-3, 2, 6, 2),
            (3, 0, 2, 2), (4, -4, 2, 4), (3, -7, 2, 3), (2, -12, 2, 5), (0, -6, 2, 3), (-2, -3, 2, 3), (-1, 4, 2, 11),
        ];

        // Under it two roots that cross the third.
        (int X, int Y, int Wide, int High)[] cells = new (int X, int Y, int Wide, int High)[flame.Length + 16];
        flame.CopyTo(cells, 0);
        for (int step = 0; step < 8; step++)
        {
            cells[flame.Length + (2 * step)] = (-9 + (2 * step), 5 + step, 3, 2);
            cells[flame.Length + (2 * step) + 1] = (6 - (2 * step), 5 + step, 3, 2);
        }

        return cells;
    }
}
