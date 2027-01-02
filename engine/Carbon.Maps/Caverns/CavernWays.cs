// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Caverns;

/// <summary>How many steps each open tile of a pocket lies from one tile, walking its floor.</summary>
internal sealed class CavernWays
{
    private readonly int[] _steps;

    private CavernWays(int[] steps) => _steps = steps;

    /// <summary>Gets the steps to a tile, or -1 when no way leads there.</summary>
    public int StepsTo((int X, int Y) tile) => _steps[(tile.Y * CavernPocketPlan.GridSize) + tile.X];

    /// <summary>Gets the tiles of the shortest way back from <paramref name="to"/> to the start, <paramref name="to"/> first.</summary>
    public IEnumerable<(int X, int Y)> WayBack((int X, int Y) to)
    {
        const int Grid = CavernPocketPlan.GridSize;
        (int X, int Y) at = to;
        int left = this.StepsTo(at);
        while (left >= 0)
        {
            yield return at;
            (int X, int Y) next = at;
            foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(-1, 0), (1, 0), (0, -1), (0, 1)])
            {
                (int X, int Y) neighbour = (at.X + dx, at.Y + dy);
                if ((uint)neighbour.X < Grid && (uint)neighbour.Y < Grid && this.StepsTo(neighbour) == left - 1)
                {
                    next = neighbour;
                    break;
                }
            }

            left--;
            at = next;
        }
    }

    public static CavernWays From(CavernFloor floor, (int X, int Y) start) => Around(floor, start, solid: null);

    /// <summary>The same, going round the tiles something solid stands on.</summary>
    public static CavernWays Around(CavernFloor floor, (int X, int Y) start, IReadOnlySet<(int X, int Y)>? solid)
    {
        const int Grid = CavernPocketPlan.GridSize;
        int[] steps = new int[CavernPocketPlan.TileCount];
        Array.Fill(steps, -1);
        Queue<int> open = new();
        int first = (start.Y * Grid) + start.X;
        steps[first] = 0;
        open.Enqueue(first);
        while (open.TryDequeue(out int at))
        {
            int x = at % Grid;
            int y = at / Grid;
            Visit(x - 1, y, steps[at]);
            Visit(x + 1, y, steps[at]);
            Visit(x, y - 1, steps[at]);
            Visit(x, y + 1, steps[at]);
        }

        return new CavernWays(steps);

        void Visit(int x, int y, int before)
        {
            if ((uint)x >= Grid || (uint)y >= Grid || !floor.IsWalkable(x, y) || solid?.Contains((x, y)) == true)
            {
                return;
            }

            int next = (y * Grid) + x;
            if (steps[next] < 0)
            {
                steps[next] = before + 1;
                open.Enqueue(next);
            }
        }
    }
}
