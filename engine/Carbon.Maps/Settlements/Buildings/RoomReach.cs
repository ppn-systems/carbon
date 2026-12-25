// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Settlements.Buildings;

/// <summary>
/// What can be reached on foot round the furniture: the floor from the tile inside the entrance, and the apron from its open
/// edges.
/// </summary>
internal sealed class RoomReach
{
    private readonly VillageBuildingShell _shell;
    private readonly FloorOccupancy _occupancy;
    private readonly bool[] _seen;

    public RoomReach(VillageBuildingShell shell, FloorOccupancy occupancy)
    {
        _shell = shell;
        _occupancy = occupancy;
        _seen = new bool[shell.Area];
    }

    /// <summary>Gets whether the floor or door tile can be walked to from inside the entrance.</summary>
    public bool IsReachable(int x, int y)
    {
        this.WalkFloor();
        return _seen[_shell.Index(x, y)];
    }

    public bool EveryFreeFloorReachable()
    {
        this.WalkFloor();
        for (int i = 0; i < _shell.Area; i++)
        {
            if (_shell.CellAt(i) == VillageBuildingTemplate.FloorCell && !_occupancy.IsBlocked(i) && !_seen[i])
            {
                return false;
            }
        }

        return true;
    }

    // Apron tiles reachable on foot from outside: the open bottom row and the open sides of the apron.
    public bool EveryFreeApronReachable()
    {
        Array.Clear(_seen);
        Span<int> queue = stackalloc int[_shell.Area];
        int count = 0;
        for (int y = _shell.BodyHeight; y < _shell.Height; y++)
        {
            for (int x = 0; x < _shell.Width; x++)
            {
                bool edge = y == _shell.Height - 1 || x == 0 || x == _shell.Width - 1;
                int k = _shell.Index(x, y);
                if (edge && this.IsOpenApron(k))
                {
                    _seen[k] = true;
                    queue[count++] = k;
                }
            }
        }

        for (int head = 0; head < count; head++)
        {
            int k = queue[head];
            foreach ((int dx, int dy) in VillageBuildingShell.Neighbours)
            {
                int nx = (k % _shell.Width) + dx;
                int ny = (k / _shell.Width) + dy;
                if (nx < 0 || nx >= _shell.Width || ny < _shell.BodyHeight || ny >= _shell.Height)
                {
                    continue;
                }

                int n = _shell.Index(nx, ny);
                if (!_seen[n] && this.IsOpenApron(n))
                {
                    _seen[n] = true;
                    queue[count++] = n;
                }
            }
        }

        for (int k = _shell.BodyHeight * _shell.Width; k < _shell.Area; k++)
        {
            if (this.IsOpenApron(k) && !_seen[k])
            {
                return false;
            }
        }

        return true;
    }

    private bool IsOpenApron(int k) =>
        _shell.CellAt(k) is VillageBuildingTemplate.YardCell or VillageBuildingTemplate.PorchCell && !_occupancy.IsBlocked(k);

    // Floor and doors reachable on foot from the tile inside the entrance; the entrance itself leads out.
    private void WalkFloor()
    {
        Array.Clear(_seen);
        Span<int> queue = stackalloc int[_shell.Area];
        int start = _shell.Index(_shell.InsideEntrance.X, _shell.InsideEntrance.Y);
        if (_occupancy.IsBlocked(start))
        {
            return;
        }

        _seen[start] = true;
        queue[0] = start;
        int count = 1;
        for (int head = 0; head < count; head++)
        {
            int i = queue[head];
            foreach ((int dx, int dy) in VillageBuildingShell.Neighbours)
            {
                int nx = (i % _shell.Width) + dx;
                int ny = (i / _shell.Width) + dy;
                if (nx < 0 || ny < 0 || nx >= _shell.Width || ny >= _shell.BodyHeight)
                {
                    continue;
                }

                int n = _shell.Index(nx, ny);
                char c = _shell.CellAt(n);
                if (_seen[n] || _occupancy.IsBlocked(n) || c is not (VillageBuildingTemplate.FloorCell or VillageBuildingTemplate.DoorCell) ||
                    (c == VillageBuildingTemplate.DoorCell && ny == _shell.BodyHeight - 1))
                {
                    continue;
                }

                _seen[n] = true;
                queue[count++] = n;
            }
        }
    }
}
