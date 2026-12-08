// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Settlements.Buildings;

internal sealed partial class VillageBuildingBuilder
{
    // Turns one straight run of floor into an interior wall with a door, if both sides stay proper rooms.
    public bool TrySplit(ref DeterministicRandom rng)
    {
        List<(int X, int Y, bool Vertical, int Length)> runs = [];
        for (int x = 2; x < this.Width - 2; x++)
        {
            this.CollectRuns(x, vertical: true, runs);
        }

        for (int y = 2; y < this.BodyHeight - 2; y++)
        {
            this.CollectRuns(y, vertical: false, runs);
        }

        Shuffle(runs, ref rng);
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
        _room = new int[this.Cells.Length];
        Array.Fill(_room, -1);
        int rooms = 0;
        for (int i = 0; i < this.Cells.Length; i++)
        {
            if (this.Cells[i] == VillageBuildingTemplate.FloorCell && _room[i] < 0)
            {
                this.Flood(i % this.Width, i / this.Width, rooms++);
            }
        }

        this.RoomCount = rooms;
        this.EntranceRoom = _room[this.Index(this.InsideEntrance.X, this.InsideEntrance.Y)];

        // Keep every doorway clear: the floor on both sides of each door is reserved.
        for (int i = 0; i < this.Cells.Length; i++)
        {
            if (this.Cells[i] != VillageBuildingTemplate.DoorCell)
            {
                continue;
            }

            foreach ((int dx, int dy) in s_steps)
            {
                int nx = (i % this.Width) + dx;
                int ny = (i / this.Width) + dy;
                if (this.At(nx, ny) == VillageBuildingTemplate.FloorCell)
                {
                    _reserved[this.Index(nx, ny)] = true;
                }
            }
        }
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
        int length = vertical ? this.BodyHeight : this.Width;
        int start = -1;
        for (int i = 0; i <= length; i++)
        {
            (int x, int y) = vertical ? (line, i) : (i, line);
            bool floor = i < length && this.At(x, y) == VillageBuildingTemplate.FloorCell;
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
            if ((x, y) == this.InsideEntrance || this.IsNextToDoor(x, y))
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
            bool wideBefore = this.At(x - (3 * px), y - (3 * py)) == VillageBuildingTemplate.FloorCell;
            bool wideAfter = this.At(x + (3 * px), y + (3 * py)) == VillageBuildingTemplate.FloorCell;
            if (this.At(x - px, y - py) != VillageBuildingTemplate.FloorCell || this.At(x + px, y + py) != VillageBuildingTemplate.FloorCell ||
                this.At(x - (2 * px), y - (2 * py)) != VillageBuildingTemplate.FloorCell || this.At(x + (2 * px), y + (2 * py)) != VillageBuildingTemplate.FloorCell ||
                !(wideBefore || wideAfter))
            {
                return false;
            }
        }

        for (int i = 0; i < length; i++)
        {
            this.Set(sx + (dx * i), sy + (dy * i), VillageBuildingTemplate.WallCell);
        }

        if (this.FloorReachableWithoutDoors(this.InsideEntrance.X, this.InsideEntrance.Y) < this.MinEntranceRoom)
        {
            for (int i = 0; i < length; i++)
            {
                this.Set(sx + (dx * i), sy + (dy * i), VillageBuildingTemplate.FloorCell);
            }

            return false;
        }

        int door = rng.NextInt(0, length);
        this.Set(sx + (dx * door), sy + (dy * door), VillageBuildingTemplate.DoorCell);
        return true;
    }

    private int FloorReachableWithoutDoors(int x, int y)
    {
        Array.Clear(_bfsSeen);
        _bfsQueue.Clear();
        int start = this.Index(x, y);
        _bfsSeen[start] = true;
        _bfsQueue.Enqueue(start);
        int count = 0;
        while (_bfsQueue.Count > 0)
        {
            int cur = _bfsQueue.Dequeue();
            int cx = cur % this.Width;
            int cy = cur / this.Width;
            count++;
            foreach ((int ddx, int ddy) in s_steps)
            {
                int nx = cx + ddx;
                int ny = cy + ddy;
                if (this.At(nx, ny) == VillageBuildingTemplate.FloorCell)
                {
                    int ni = this.Index(nx, ny);
                    if (!_bfsSeen[ni])
                    {
                        _bfsSeen[ni] = true;
                        _bfsQueue.Enqueue(ni);
                    }
                }
            }
        }

        return count;
    }

    private bool IsNextToDoor(int x, int y)
    {
        foreach ((int dx, int dy) in s_steps)
        {
            if (this.At(x + dx, y + dy) == VillageBuildingTemplate.DoorCell)
            {
                return true;
            }
        }

        return false;
    }

    private void Flood(int x, int y, int room)
    {
        _bfsQueue.Clear();
        int start = this.Index(x, y);
        _room[start] = room;
        _bfsQueue.Enqueue(start);
        while (_bfsQueue.Count > 0)
        {
            int cur = _bfsQueue.Dequeue();
            int cx = cur % this.Width;
            int cy = cur / this.Width;
            foreach ((int dx, int dy) in s_steps)
            {
                int nx = cx + dx;
                int ny = cy + dy;
                if (this.At(nx, ny) == VillageBuildingTemplate.FloorCell)
                {
                    int ni = this.Index(nx, ny);
                    if (_room[ni] < 0)
                    {
                        _room[ni] = room;
                        _bfsQueue.Enqueue(ni);
                    }
                }
            }
        }
    }
}
