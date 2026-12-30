// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Takes away the traps that close a way (ADR-194 D6): from the ladder every place named can be reached without stepping
/// on one. It walks the cheapest way there, over as few solid props and then as few traps as it can, and clears the traps
/// on it.
/// </summary>
internal static class CavernSafeWays
{
    private const int TrapCost = 1;
    private const int SolidCost = 1000;

    public static void Clear(
        CavernFloor floor,
        MineCatalog mines,
        in CaveEntranceSite site,
        float tileSize,
        List<CavernPropEntry> props,
        ReadOnlySpan<(int X, int Y)> places)
    {
        const int Grid = CavernPocketPlan.GridSize;
        int[] onTile = new int[CavernPocketPlan.TileCount];
        int[] weight = new int[CavernPocketPlan.TileCount];
        for (int i = 0; i < props.Count; i++)
        {
            CavernPropEntry entry = props[i];
            int x = TileSpace.TileOf(entry.Prop.WorldPositionX, tileSize) - site.TileX + CavernPocketPlan.HalfExtent;
            int y = TileSpace.TileOf(entry.Prop.WorldPositionY, tileSize) - site.TileY + CavernPocketPlan.HalfExtent;
            if ((uint)x >= Grid || (uint)y >= Grid)
            {
                continue;
            }

            int at = (y * Grid) + x;
            if (entry.Prop.IsSolid)
            {
                weight[at] = SolidCost;
            }
            else if (mines.TryGetTrap(entry.Prop.Type, out _))
            {
                weight[at] = TrapCost;
                onTile[at] = i + 1;
            }
        }

        int[] from = Search(floor, weight);
        HashSet<int> cleared = [];
        foreach ((int x, int y) in places)
        {
            for (int at = (y * Grid) + x; at >= 0 && from[at] != int.MinValue; at = from[at])
            {
                if (onTile[at] > 0)
                {
                    _ = cleared.Add(onTile[at] - 1);
                }
            }
        }

        if (cleared.Count == 0)
        {
            return;
        }

        int kept = 0;
        for (int i = 0; i < props.Count; i++)
        {
            if (!cleared.Contains(i))
            {
                props[kept++] = props[i];
            }
        }

        props.RemoveRange(kept, props.Count - kept);
    }

    // For each tile the one before it on the cheapest way from the ladder: -1 at the start, MinValue where none leads.
    private static int[] Search(CavernFloor floor, int[] weight)
    {
        const int Grid = CavernPocketPlan.GridSize;
        int[] from = new int[CavernPocketPlan.TileCount];
        int[] cost = new int[CavernPocketPlan.TileCount];
        Array.Fill(from, int.MinValue);
        Array.Fill(cost, int.MaxValue);
        int start = ((CavernPocketPlan.HalfExtent + 1) * Grid) + CavernPocketPlan.HalfExtent;
        PriorityQueue<int, int> open = new();
        from[start] = -1;
        cost[start] = 0;
        open.Enqueue(start, 0);
        while (open.TryDequeue(out int at, out int reached))
        {
            if (reached > cost[at])
            {
                continue;
            }

            int x = at % Grid;
            int y = at / Grid;
            Relax(x - 1, y, at, reached);
            Relax(x + 1, y, at, reached);
            Relax(x, y - 1, at, reached);
            Relax(x, y + 1, at, reached);
        }

        return from;

        void Relax(int x, int y, int before, int reached)
        {
            if ((uint)x >= Grid || (uint)y >= Grid || !floor.IsWalkable(x, y))
            {
                return;
            }

            int next = (y * Grid) + x;
            int total = reached + weight[next];
            if (total < cost[next])
            {
                cost[next] = total;
                from[next] = before;
                open.Enqueue(next, total);
            }
        }
    }
}
