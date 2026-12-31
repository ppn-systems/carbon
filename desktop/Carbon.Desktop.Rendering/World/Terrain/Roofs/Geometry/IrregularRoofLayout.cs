// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>
/// Lays out the roof of each irregular room as rectangles of tiles, once per grid change: runs of one row, joined with
/// the equal runs below. Only a row over a front is shorter than its tiles, so it joins nothing.
/// </summary>
internal sealed class IrregularRoofLayout(float tileSize)
{
    private readonly List<RoofRun> _runs = [];
    private readonly List<IrregularRoof> _rooms = [];
    private readonly List<(int Y, int X)> _cells = [];
    private readonly HashSet<(int X, int Y)> _seen = [];

    public IrregularRoof RoofOf(int room) => _rooms[room];

    public ReadOnlySpan<RoofRun> RunsOf(int room) => CollectionsMarshal.AsSpan(_runs).Slice(_rooms[room].Start, _rooms[room].Count);

    /// <summary>Gets the height of a run in world pixels.</summary>
    public float HeightOf(in RoofRun run) =>
        run.Front ? tileSize + RoofGeometry.Lift - 1f - HouseFrontLayout.Height : run.Rows * tileSize;

    public void Clear()
    {
        _runs.Clear();
        _rooms.Clear();
    }

    /// <summary>Lays out the next room, in room order: each tile under its roof once, its south front left open.</summary>
    /// <param name="grid">The building grid.</param>
    /// <param name="room">The room.</param>
    /// <param name="floor">The room's floor tiles.</param>
    /// <param name="fronts">The south walls that show a front.</param>
    public void AddRoom(BuildingGrid grid, in RoofRoom room, ReadOnlySpan<(int X, int Y)> floor, ReadOnlySpan<HouseFrontLayout.Span> fronts)
    {
        int start = _runs.Count;
        if (!room.IsRectangular)
        {
            this.CollectCells(grid, floor);
            for (int i = 0; i < _cells.Count; i++)
            {
                (int y, int x) = _cells[i];
                bool front = IsFront(fronts, x, y);
                if (_runs.Count > start && _runs[^1].Row == y && _runs[^1].X1 == x && _runs[^1].Front == front)
                {
                    _runs[^1] = _runs[^1] with { X1 = x + 1 };
                }
                else
                {
                    _runs.Add(new RoofRun(x, x + 1, y, 1, front));
                }
            }

            this.JoinRows(start);
        }

        float area = 0f;
        float height = 0f;
        int bottomRow = int.MinValue;
        for (int i = start; i < _runs.Count; i++)
        {
            RoofRun run = _runs[i];
            float tall = this.HeightOf(in run);
            bottomRow = Math.Max(bottomRow, run.Row + run.Rows);
            area += (run.X1 - run.X0) * tileSize * tall;
            height += tall;
        }

        bool ridgeX = room.MaxX - room.MinX >= room.MaxY - room.MinY;
        float mid = ridgeX
            ? ((room.MinY + room.MaxY + 1) * tileSize * 0.5f) - RoofGeometry.Lift
            : (room.MinX + room.MaxX + 1) * tileSize * 0.5f;
        _rooms.Add(new IrregularRoof(start, _runs.Count - start, ridgeX, mid, area, height, bottomRow));
    }

    // The tiles under the roof, row by row: the floor and the walls around it that take a roof.
    private void CollectCells(BuildingGrid grid, ReadOnlySpan<(int X, int Y)> floor)
    {
        _cells.Clear();
        _seen.Clear();
        for (int i = 0; i < floor.Length; i++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = floor[i].X + dx;
                    int y = floor[i].Y + dy;
                    if (((dx == 0 && dy == 0) || grid.IsRoomBoundaryAt(x, y)) && !grid.Roofs.IsNoRoofAt(x, y) && _seen.Add((x, y)))
                    {
                        _cells.Add((y, x));
                    }
                }
            }
        }

        _cells.Sort();
    }

    // Joins the runs of a room that lie under one another: fewer, larger rectangles spend the budget on shingles.
    private void JoinRows(int start)
    {
        int kept = start;
        for (int i = start; i < _runs.Count; i++)
        {
            RoofRun run = _runs[i];
            int above = kept - 1;
            while (above >= start && !(_runs[above].X0 == run.X0 && _runs[above].X1 == run.X1 && _runs[above].Row + _runs[above].Rows == run.Row))
            {
                above--;
            }

            if (above >= start && !run.Front && !_runs[above].Front)
            {
                _runs[above] = _runs[above] with { Rows = _runs[above].Rows + run.Rows };
            }
            else
            {
                _runs[kept++] = run;
            }
        }

        _runs.RemoveRange(kept, _runs.Count - kept);
    }

    private static bool IsFront(ReadOnlySpan<HouseFrontLayout.Span> fronts, int x, int y)
    {
        for (int i = 0; i < fronts.Length; i++)
        {
            if (fronts[i].Row == y && x >= fronts[i].X0 && x < fronts[i].X1)
            {
                return true;
            }
        }

        return false;
    }
}
