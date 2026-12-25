// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Navigation;

/// <summary>
/// Reusable, zero-allocation 8-directional A* pathfinder operating over <see cref="ITileWalkabilityGrid"/>.
/// Respects terrain traversal costs, diagonal corner-cutting guards, cliff transitions, ramps, and doors.
/// </summary>
public sealed class GridPathfinder
{
    private const float DiagonalCost = 1.41421356f;

    private readonly PathNodeTable _nodes;
    private readonly PathOpenHeap _open;

    /// <summary>
    /// Gets the maximum number of nodes this pathfinder instance can allocate per search.
    /// </summary>
    public int MaxNodes { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="GridPathfinder"/> class with pre-allocated reusable buffers.
    /// </summary>
    /// <param name="maxNodes">Maximum node pool capacity per search (default 2048).</param>
    public GridPathfinder(int maxNodes = 2048)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxNodes);

        this.MaxNodes = maxNodes;
        _nodes = new PathNodeTable(maxNodes);
        _open = new PathOpenHeap(maxNodes);
    }

    /// <summary>
    /// Finds a lowest-cost tile path from <paramref name="start"/> to <paramref name="goal"/> on <paramref name="grid"/>,
    /// writing the tile coordinates in forward order into <paramref name="pathBuffer"/> with zero heap allocations.
    /// </summary>
    /// <param name="grid">Spatial navigation grid supplying walkability, traversal rules, and move costs.</param>
    /// <param name="start">Starting world tile coordinate.</param>
    /// <param name="goal">Target world tile coordinate.</param>
    /// <param name="pathBuffer">Caller-owned buffer receiving the resulting tile coordinates (inclusive of start and goal).</param>
    /// <param name="pathLength">Output number of tile coordinates written to <paramref name="pathBuffer"/>.</param>
    /// <param name="maxExpandedNodes">Optional cap on expanded nodes for this search; defaults to <see cref="MaxNodes"/>.</param>
    /// <returns>The <see cref="PathSearchStatus"/> describing the outcome.</returns>
    public PathSearchStatus FindPath(
        ITileWalkabilityGrid grid,
        (int X, int Y) start,
        (int X, int Y) goal,
        Span<(int X, int Y)> pathBuffer,
        out int pathLength,
        int? maxExpandedNodes = null)
    {
        ArgumentNullException.ThrowIfNull(grid);

        pathLength = 0;

        if (!grid.IsWalkable(start.X, start.Y) || !grid.IsWalkable(goal.X, goal.Y))
        {
            return PathSearchStatus.StartOrGoalBlocked;
        }

        if (start == goal)
        {
            if (pathBuffer.Length < 1)
            {
                return PathSearchStatus.BufferTooSmall;
            }

            pathBuffer[0] = start;
            pathLength = 1;
            return PathSearchStatus.Found;
        }

        _nodes.Reset();
        _open.Clear();

        int expandBudget = maxExpandedNodes.HasValue
            ? Math.Clamp(maxExpandedNodes.Value, 1, this.MaxNodes)
            : this.MaxNodes;

        if (!_nodes.TryGetOrCreate(start.X, start.Y, out int startIdx))
        {
            return PathSearchStatus.SearchLimitReached;
        }

        ref PathNode first = ref _nodes[startIdx];
        first.G = 0f;
        first.H = OctileDistance(start.X, start.Y, goal.X, goal.Y);
        _open.PushOrRaise(startIdx, first.F, first.H);

        return this.Search(grid, goal, expandBudget, pathBuffer, out pathLength);
    }

    // Takes the most promising open node until it is the goal, the budget is spent or nothing is open.
    private PathSearchStatus Search(
        ITileWalkabilityGrid grid,
        (int X, int Y) goal,
        int expandBudget,
        Span<(int X, int Y)> pathBuffer,
        out int pathLength)
    {
        pathLength = 0;
        int expanded = 0;

        while (_open.TryPop(out int currentIdx))
        {
            ref PathNode current = ref _nodes[currentIdx];

            if (current.X == goal.X && current.Y == goal.Y)
            {
                return this.ReconstructPath(currentIdx, pathBuffer, out pathLength);
            }

            if (expanded >= expandBudget)
            {
                return PathSearchStatus.SearchLimitReached;
            }

            current.Closed = true;
            expanded++;

            if (!this.TryExpand(grid, currentIdx, goal))
            {
                return PathSearchStatus.SearchLimitReached;
            }
        }

        return PathSearchStatus.Unreachable;
    }

    // Offers each of the eight neighbours a way through this node; false when the node pool is full.
    private bool TryExpand(ITileWalkabilityGrid grid, int currentIdx, (int X, int Y) goal)
    {
        int cx = _nodes[currentIdx].X;
        int cy = _nodes[currentIdx].Y;
        float currentG = _nodes[currentIdx].G;

        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                int nx = cx + dx;
                int ny = cy + dy;

                if (!grid.CanTraverse(cx, cy, nx, ny))
                {
                    continue;
                }

                float moveCost = grid.GetMoveCost(nx, ny);
                if (float.IsPositiveInfinity(moveCost) || moveCost <= 0f)
                {
                    continue;
                }

                if (!_nodes.TryGetOrCreate(nx, ny, out int neighborIdx))
                {
                    return false;
                }

                ref PathNode neighbor = ref _nodes[neighborIdx];
                if (neighbor.Closed)
                {
                    continue;
                }

                float stepScale = (dx != 0 && dy != 0) ? DiagonalCost : 1f;
                float tentativeG = currentG + (stepScale * moveCost);

                if (tentativeG < neighbor.G)
                {
                    neighbor.G = tentativeG;
                    neighbor.H = OctileDistance(nx, ny, goal.X, goal.Y);
                    neighbor.ParentIndex = currentIdx;
                    _open.PushOrRaise(neighborIdx, neighbor.F, neighbor.H);
                }
            }
        }

        return true;
    }

    private PathSearchStatus ReconstructPath(int goalIdx, Span<(int X, int Y)> pathBuffer, out int pathLength)
    {
        int length = 0;
        int cursor = goalIdx;
        while (cursor >= 0)
        {
            length++;
            cursor = _nodes[cursor].ParentIndex;
        }

        if (length > pathBuffer.Length)
        {
            pathLength = 0;
            return PathSearchStatus.BufferTooSmall;
        }

        cursor = goalIdx;
        for (int i = length - 1; i >= 0; i--)
        {
            pathBuffer[i] = (_nodes[cursor].X, _nodes[cursor].Y);
            cursor = _nodes[cursor].ParentIndex;
        }

        pathLength = length;
        return PathSearchStatus.Found;
    }

    private static float OctileDistance(int x1, int y1, int x2, int y2)
    {
        int dx = Math.Abs(x2 - x1);
        int dy = Math.Abs(y2 - y1);
        return dx + dy + ((DiagonalCost - 2f) * Math.Min(dx, dy));
    }
}
