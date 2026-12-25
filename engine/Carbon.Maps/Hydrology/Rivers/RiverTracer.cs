// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// Traces a river downhill from every spring and writes the network into the cells: where each river runs on, how many
/// springs feed it, what runs in and where it widens into the sea.
/// </summary>
internal static class RiverTracer
{
    private const int EstuaryCells = 3;

    /// <summary>Traces the rivers of <paramref name="springs"/>, in their order, over the filled relief.</summary>
    /// <returns>The cells where a river ends inland.</returns>
    public static List<int> Trace(in RoutingCells cells, List<Spring> springs)
    {
        int cellCount = cells.Grid.CellCount;
        Array.Clear(cells.Flow, 0, cellCount);
        Array.Fill(cells.Next, -1, 0, cellCount);
        Array.Fill(cells.Mouth, 1f, 0, cellCount);
        Array.Fill(cells.Prev, -1, 0, cellCount);

        int g = cells.Grid.Side;
        List<int> ends = new(32);
        HashSet<int> springCells = new(springs.Count);
        List<int> path = new(64);
        for (int si = 0; si < springs.Count; si++)
        {
            (_, int cx, int cy) = springs[si];
            int start = (cy * g) + cx;
            if (cells.Flow[start] > 0 || !springCells.Add(start))
            {
                continue;
            }

            path.Clear();
            RiverNetworkRouting.TracePureDownhill(cells.Filled, cells.Flow, g, cx, cy, path, out bool endsInLake);
            if (path.Count >= 2)
            {
                Join(in cells, path, endsInLake, ends);
            }
        }

        LinkUpstream(in cells);
        return ends;
    }

    // Adds one traced path to the network: its links, its end and one more spring on everything downstream.
    private static void Join(in RoutingCells cells, List<int> path, bool endsInLake, List<int> ends)
    {
        int[] next = cells.Next;
        for (int i = 0; i + 1 < path.Count; i++)
        {
            next[path[i]] = path[i + 1];
        }

        if (endsInLake)
        {
            ends.Add(path[^1]);
        }
        else if (cells.Filled[path[^1]] < RiverNetwork.SeaRelief)
        {
            for (int k = 0; k < Math.Min(EstuaryCells, path.Count); k++)
            {
                int c = path[path.Count - 1 - k];
                cells.Mouth[c] = MathF.Max(cells.Mouth[c], 1f + (0.45f * (EstuaryCells - k)));
            }
        }

        int guard = 0;
        for (int c = path[0]; c >= 0 && guard < 4 * cells.Grid.Side; c = next[c], guard++)
        {
            cells.Flow[c]++;
        }
    }

    private static void LinkUpstream(in RoutingCells cells)
    {
        int[] flow = cells.Flow;
        int[] prev = cells.Prev;
        int cellCount = cells.Grid.CellCount;
        for (int c = 0; c < cellCount; c++)
        {
            int n = cells.Next[c];
            if (n >= 0 && (prev[n] < 0 || flow[c] > flow[prev[n]] || (flow[c] == flow[prev[n]] && c < prev[n])))
            {
                prev[n] = c;
            }
        }
    }
}
