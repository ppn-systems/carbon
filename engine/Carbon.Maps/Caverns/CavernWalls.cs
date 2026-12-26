// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;

namespace Carbon.Maps.Caverns;

/// <summary>Smooths the walls of a carved floor and closes what the entrance cannot reach.</summary>
internal static class CavernWalls
{
    public static void Finish(CavernFloor floor)
    {
        Span<bool> walkable = floor.Walkable;
        Smooth(walkable);
        CloseUnreachable(walkable);
    }

    private static void Smooth(Span<bool> walkable)
    {
        const int GridSize = CavernPocketPlan.GridSize;
        const int TileCount = CavernPocketPlan.TileCount;
        bool[] scratch = ArrayPool<bool>.Shared.Rent(TileCount);
        try
        {
            for (int pass = 0; pass < 2; pass++)
            {
                walkable.CopyTo(scratch);
                for (int y = 2; y < GridSize - 2; y++)
                {
                    for (int x = 2; x < GridSize - 2; x++)
                    {
                        int idx = (y * GridSize) + x;
                        int solidNeighbors =
                            (scratch[idx - 1] ? 0 : 1) +
                            (scratch[idx + 1] ? 0 : 1) +
                            (scratch[idx - GridSize] ? 0 : 1) +
                            (scratch[idx + GridSize] ? 0 : 1);

                        if (!scratch[idx] && solidNeighbors <= 1)
                        {
                            walkable[idx] = true;
                        }
                        else if (scratch[idx] && solidNeighbors >= 3)
                        {
                            walkable[idx] = false;
                        }
                    }
                }
            }
        }
        finally
        {
            ArrayPool<bool>.Shared.Return(scratch);
        }
    }

    private static void CloseUnreachable(Span<bool> walkable)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        const int TileCount = CavernPocketPlan.TileCount;
        bool[] visited = ArrayPool<bool>.Shared.Rent(TileCount);
        int[] queue = ArrayPool<int>.Shared.Rent(TileCount);
        try
        {
            Array.Clear(visited, 0, TileCount);
            int head = 0;
            int tail = 0;

            int startIdx = (HalfExtent * GridSize) + HalfExtent;
            walkable[startIdx] = true;
            visited[startIdx] = true;
            queue[tail++] = startIdx;

            while (head < tail)
            {
                int cur = queue[head++];
                int x = cur % GridSize;
                int y = cur / GridSize;
                TryVisit(walkable, visited, queue, ref tail, x - 1, y);
                TryVisit(walkable, visited, queue, ref tail, x + 1, y);
                TryVisit(walkable, visited, queue, ref tail, x, y - 1);
                TryVisit(walkable, visited, queue, ref tail, x, y + 1);
            }

            for (int i = 0; i < TileCount; i++)
            {
                if (walkable[i] && !visited[i])
                {
                    walkable[i] = false;
                }
            }
        }
        finally
        {
            ArrayPool<bool>.Shared.Return(visited);
            ArrayPool<int>.Shared.Return(queue);
        }
    }

    private static void TryVisit(ReadOnlySpan<bool> walkable, bool[] visited, int[] queue, ref int tail, int x, int y)
    {
        const int GridSize = CavernPocketPlan.GridSize;
        if ((uint)x >= GridSize || (uint)y >= GridSize)
        {
            return;
        }

        int next = (y * GridSize) + x;
        if (walkable[next] && !visited[next])
        {
            visited[next] = true;
            queue[tail++] = next;
        }
    }
}
