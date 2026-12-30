// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Painters;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>Splits a run of an irregular roof where its edges change, so that a notch in the house ends the snow there and nowhere else.</summary>
internal static class RoofSpans
{
    /// <summary>The span of <paramref name="run"/> that starts at tile column <paramref name="from"/>.</summary>
    public static RoofSpan At(ReadOnlySpan<RoofRun> runs, in RoofRun run, int from)
    {
        SnowEdge across = Across(runs, in run, from);
        int to = from + 1;
        while (to < run.X1 && Across(runs, in run, to) == across)
        {
            to++;
        }

        SnowEdge open = across;
        open |= from == run.X0 && !Roofed(runs, from - 1, run.Row) ? SnowEdge.Left : SnowEdge.None;
        open |= to == run.X1 && !Roofed(runs, to, run.Row) ? SnowEdge.Right : SnowEdge.None;
        return new RoofSpan(from, to, open);
    }

    // Whether the roof ends above a column of the run, and under it.
    private static SnowEdge Across(ReadOnlySpan<RoofRun> runs, in RoofRun run, int column) =>
        (Roofed(runs, column, run.Row - 1) ? SnowEdge.None : SnowEdge.Top) |
        (Roofed(runs, column, run.Row + run.Rows) ? SnowEdge.None : SnowEdge.Bottom);

    /// <summary>Gets whether a run of the roof covers the tile.</summary>
    public static bool Roofed(ReadOnlySpan<RoofRun> runs, int column, int row)
    {
        foreach (ref readonly RoofRun run in runs)
        {
            if (column >= run.X0 && column < run.X1 && row >= run.Row && row < run.Row + run.Rows)
            {
                return true;
            }
        }

        return false;
    }
}
