// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>A broken edge of stone: level for two to four cells, then a step, so no side of a hollow is ruler-straight.</summary>
internal static class RaggedEdge
{
    /// <summary>Fills each place along an edge with where the edge lies there, from <paramref name="low"/> to <paramref name="high"/>.</summary>
    public static void Fill(Span<int> edge, int salt, int low, int high)
    {
        int at = 0;
        int before = low - 1;
        while (at < edge.Length)
        {
            int length = Math.Min(Draw(at, salt, 2, 4), edge.Length - at);
            int drawn = Draw(at, salt + 53, low, high);
            before = drawn != before ? drawn : drawn < high ? drawn + 1 : low;
            edge.Slice(at, length).Fill(before);
            at += length;
        }
    }

    /// <summary>Gets the whole number from <paramref name="low"/> to <paramref name="high"/> drawn for a place.</summary>
    public static int Draw(int at, int salt, int low, int high) => low + (int)(CellHash.Of(at, 0, (uint)salt) % (uint)(high - low + 1));
}
