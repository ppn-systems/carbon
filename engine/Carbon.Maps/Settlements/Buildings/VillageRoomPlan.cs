// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Settlements.Buildings;

/// <summary>
/// Divides the body of a shell into rooms with interior walls and doors, then tells which room every floor tile is in.
/// </summary>
internal sealed class VillageRoomPlan
{
    private readonly VillageBuildingShell _shell;

    // Floor cells the room behind the entrance keeps when the building is split (a shop needs room for its counter).
    private readonly int _minEntranceRoom;
    private int[] _room = [];

    /// <summary>Initializes a new instance of the <see cref="VillageRoomPlan"/> class.</summary>
    /// <param name="shell">The building to divide.</param>
    /// <param name="minEntranceRoom">Floor cells the room behind the entrance keeps.</param>
    public VillageRoomPlan(VillageBuildingShell shell, int minEntranceRoom)
    {
        _shell = shell;
        _minEntranceRoom = minEntranceRoom;
    }

    public int RoomCount { get; private set; }

    public int EntranceRoom { get; private set; }

    /// <summary>Gets the room of the floor cell at an index of the grid, or -1. Valid after <see cref="LabelRooms"/>.</summary>
    public int RoomAt(int index) => _room[index];

    // Turns one straight run of floor into an interior wall with a door, if both sides stay proper rooms.
    public bool TrySplit(ref DeterministicRandom rng)
    {
        List<(int X, int Y, bool Vertical, int Length)> runs = [];
        for (int x = 2; x < _shell.Width - 2; x++)
        {
            this.CollectRuns(x, vertical: true, runs);
        }

        for (int y = 2; y < _shell.BodyHeight - 2; y++)
        {
            this.CollectRuns(y, vertical: false, runs);
        }

        SeededShuffle.Apply(runs, ref rng);
        foreach ((int sx, int sy, bool vertical, int length) in runs)
        {
            if (this.TryApplySplit(sx, sy, vertical, length, ref rng))
            {
                return true;
            }
        }

        return false;
    }

    public void LabelRooms()
    {
        _room = new int[_shell.Area];
        Array.Fill(_room, -1);
        Span<int> queue = stackalloc int[_shell.Area];
        int rooms = 0;
        for (int i = 0; i < _shell.Area; i++)
        {
            if (_shell.CellAt(i) == VillageBuildingTemplate.FloorCell && _room[i] < 0)
            {
                this.Flood(i, rooms++, queue);
            }
        }

        this.RoomCount = rooms;
        this.EntranceRoom = _room[_shell.Index(_shell.InsideEntrance.X, _shell.InsideEntrance.Y)];
    }

    public int RoomSize(int room)
    {
        int n = 0;
        foreach (int r in _room)
        {
            n += r == room ? 1 : 0;
        }

        return n;
    }


    private void CollectRuns(int line, bool vertical, List<(int X, int Y, bool Vertical, int Length)> runs)
    {
        int length = vertical ? _shell.BodyHeight : _shell.Width;
        int start = -1;
        for (int i = 0; i <= length; i++)
        {
            (int x, int y) = vertical ? (line, i) : (i, line);
            bool floor = i < length && _shell.At(x, y) == VillageBuildingTemplate.FloorCell;
            if (floor && start < 0)
            {
                start = i;
            }
            else if (!floor && start >= 0)
            {
                (int sx, int sy) = vertical ? (line, start) : (start, line);
                runs.Add((sx, sy, vertical, i - start));
                start = -1;
            }
        }
    }

    private bool TryApplySplit(int sx, int sy, bool vertical, int length, ref DeterministicRandom rng)
    {
        (int dx, int dy) = vertical ? (0, 1) : (1, 0);
        (int px, int py) = vertical ? (1, 0) : (0, 1);
        if (length < 2)
        {
            return false;
        }

        // The run must end on walls at both ends and must not wall off the entrance.
        for (int i = 0; i < length; i++)
        {
            int x = sx + (dx * i);
            int y = sy + (dy * i);
            if ((x, y) == _shell.InsideEntrance || this.IsNextToDoor(x, y))
            {
                return false;
            }
        }

        // The new wall needs two tiles of floor on both sides along its whole length, and three on one side: a room is
        // at least 2 wide (a kitchen or pantry) and the room beside it at least 3 (a bedroom).
        for (int i = 0; i < length; i++)
        {
            int x = sx + (dx * i);
            int y = sy + (dy * i);
            bool wideBefore = _shell.At(x - (3 * px), y - (3 * py)) == VillageBuildingTemplate.FloorCell;
            bool wideAfter = _shell.At(x + (3 * px), y + (3 * py)) == VillageBuildingTemplate.FloorCell;
            if (_shell.At(x - px, y - py) != VillageBuildingTemplate.FloorCell || _shell.At(x + px, y + py) != VillageBuildingTemplate.FloorCell ||
                _shell.At(x - (2 * px), y - (2 * py)) != VillageBuildingTemplate.FloorCell || _shell.At(x + (2 * px), y + (2 * py)) != VillageBuildingTemplate.FloorCell ||
                !(wideBefore || wideAfter))
            {
                return false;
            }
        }

        _shell.DrawWall(sx, sy, dx, dy, length);
        if (this.FloorReachableWithoutDoors() < _minEntranceRoom)
        {
            _shell.RemoveWall(sx, sy, dx, dy, length);

            return false;
        }

        int door = rng.NextInt(0, length);
        _shell.CutDoor(sx + (dx * door), sy + (dy * door));
        return true;
    }

    private int FloorReachableWithoutDoors()
    {
        Span<bool> seen = stackalloc bool[_shell.Area];
        Span<int> queue = stackalloc int[_shell.Area];
        seen.Clear();
        (int x, int y) = _shell.InsideEntrance;
        int start = _shell.Index(x, y);
        seen[start] = true;
        queue[0] = start;
        int count = 1;
        for (int head = 0; head < count; head++)
        {
            int cx = queue[head] % _shell.Width;
            int cy = queue[head] / _shell.Width;
            foreach ((int dx, int dy) in VillageBuildingShell.Neighbours)
            {
                int nx = cx + dx;
                int ny = cy + dy;
                if (_shell.At(nx, ny) == VillageBuildingTemplate.FloorCell)
                {
                    int ni = _shell.Index(nx, ny);
                    if (!seen[ni])
                    {
                        seen[ni] = true;
                        queue[count++] = ni;
                    }
                }
            }
        }

        return count;
    }

    private bool IsNextToDoor(int x, int y)
    {
        foreach ((int dx, int dy) in VillageBuildingShell.Neighbours)
        {
            if (_shell.At(x + dx, y + dy) == VillageBuildingTemplate.DoorCell)
            {
                return true;
            }
        }

        return false;
    }

    private void Flood(int start, int room, Span<int> queue)
    {
        _room[start] = room;
        queue[0] = start;
        int count = 1;
        for (int head = 0; head < count; head++)
        {
            int cx = queue[head] % _shell.Width;
            int cy = queue[head] / _shell.Width;
            foreach ((int dx, int dy) in VillageBuildingShell.Neighbours)
            {
                int nx = cx + dx;
                int ny = cy + dy;
                if (_shell.At(nx, ny) == VillageBuildingTemplate.FloorCell)
                {
                    int ni = _shell.Index(nx, ny);
                    if (_room[ni] < 0)
                    {
                        _room[ni] = room;
                        queue[count++] = ni;
                    }
                }
            }
        }
    }
}
