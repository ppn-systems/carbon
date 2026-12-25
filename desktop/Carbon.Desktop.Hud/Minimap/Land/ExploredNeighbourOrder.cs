// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Minimap.Land;

/// <summary>Which <see cref="ExploredNeighbours"/> flag stands for which side.</summary>
internal static class ExploredNeighbourOrder
{
    /// <summary>
    /// Gets the flag of the neighbour at <c>(dx, dy)</c>, each -1, 0 or 1; <see cref="ExploredNeighbours.None"/> for the
    /// chunk itself. The flags run row by row from the north west.
    /// </summary>
    public static ExploredNeighbours At(int dx, int dy)
    {
        int cell = ((dy + 1) * 3) + dx + 1;
        return cell == 4 ? ExploredNeighbours.None : (ExploredNeighbours)(1 << (cell < 4 ? cell : cell - 1));
    }
}
