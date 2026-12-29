// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>
/// Where the water of a thin fall runs, in cells of its landmark from the top left: three threads of uneven width that spread
/// as they drop. The baked picture and the drops that run down it follow the same lines.
/// </summary>
internal static class ThinFallShape
{
    /// <summary>The row the threads land on.</summary>
    public const int Foot = 23;

    private static readonly (int AtLip, int AtFoot, int LipWidth, int FootWidth, int Top)[] s_threads =
        [(37, 34, 2, 4, 3), (43, 43, 4, 7, 4), (49, 52, 1, 3, 3)];

    /// <summary>Gets how many threads the fall has.</summary>
    public static int Threads => s_threads.Length;

    /// <summary>Gets the row a thread leaves the lip in.</summary>
    public static int Top(int thread) => s_threads[thread].Top;

    /// <summary>Gets the first column and the width of a thread in a row.</summary>
    public static (int Left, int Width) Span(int thread, int row)
    {
        (int atLip, int atFoot, int lipWidth, int footWidth, int top) = s_threads[thread];
        float fallen = (row - top) / (float)(Foot - top);
        int width = (int)MathF.Round(lipWidth + ((footWidth - lipWidth) * fallen));
        float middle = atLip + ((atFoot - atLip) * fallen);

        // Once clear of the lip the water wavers, a few rows at a time.
        if (fallen > 0.2f)
        {
            middle += CellHash.Range(thread, 411 + (row / 4), -1, 1) * 0.5f;
        }

        return ((int)MathF.Round(middle - (width * 0.5f)), width);
    }
}
