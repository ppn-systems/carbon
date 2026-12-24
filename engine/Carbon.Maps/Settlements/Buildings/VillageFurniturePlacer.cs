// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Maps.Building.Structures;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Settlements.Buildings;

/// <summary>
/// Places furniture and the building's NPC in a divided shell so that every free tile stays reachable and doorways stay clear.
/// </summary>
internal sealed class VillageFurniturePlacer
{
    private readonly VillageBuildingShell _shell;
    private readonly VillageRoomPlan _plan;
    private readonly StructureCatalog _structures;
    private readonly bool[] _blocked;
    private readonly bool[] _reserved;
    private readonly bool[] _bfsSeen;
    private readonly List<(int X, int Y)> _anchorScratch = [];

    /// <summary>Initializes a new instance of the <see cref="VillageFurniturePlacer"/> class.</summary>
    /// <param name="shell">The finished walls, doors and apron.</param>
    /// <param name="plan">The labelled rooms of <paramref name="shell"/>.</param>
    /// <param name="structures">Building catalog whose footprints size the furniture.</param>
    public VillageFurniturePlacer(VillageBuildingShell shell, VillageRoomPlan plan, StructureCatalog structures)
    {
        _shell = shell;
        _plan = plan;
        _structures = structures;
        _blocked = new bool[shell.Area];
        _reserved = new bool[shell.Area];
        _bfsSeen = new bool[shell.Area];
        this.ReserveDoorways();
    }

    public List<VillageFurniture> Furniture { get; } = [];

    public (int X, int Y)? Npc { get; private set; }

    public bool TryPlaceBed(int room, ref DeterministicRandom rng) =>
        this.TryPlace(StructureKind.WoodBed, room, StructureRotation.North, againstWall: true, ref rng) ||
        this.TryPlace(StructureKind.WoodBed, room, StructureRotation.East, againstWall: true, ref rng);

    public bool TryPlaceChest(int room, ref DeterministicRandom rng) =>
        this.TryPlace(StructureKind.WoodChest, room, StructureRotation.North, againstWall: true, avoidDoors: true, ref rng);

    public bool TryPlace(StructureKind type, int room, StructureRotation rotation, bool againstWall, ref DeterministicRandom rng) =>
        this.TryPlace(type, room, rotation, againstWall, avoidDoors: false, ref rng);

    public bool TryPlace(StructureKind type, int room, StructureRotation rotation, bool againstWall, bool avoidDoors, ref DeterministicRandom rng)
    {
        (int fw, int fh) = this.FootprintOf(type, rotation);
        ReadOnlySpan<(int X, int Y)> anchors = this.CollectShuffledAnchors(room, fw, fh, againstWall, avoidDoors, ref rng);
        foreach ((int ax, int ay) in anchors)
        {
            if (this.TryCommit(type, ax, ay, fw, fh, rotation))
            {
                return true;
            }
        }

        return false;
    }

    // A station with a free tile beside it where the building's NPC stands (the smith at the anvil).
    public bool TryPlaceWithNpc(StructureKind type, int room, ref DeterministicRandom rng)
    {
        ReadOnlySpan<(int X, int Y)> anchors = this.CollectShuffledAnchors(room, 1, 1, againstWall: false, ref rng);
        foreach ((int ax, int ay) in anchors)
        {
            foreach ((int dx, int dy) in VillageBuildingShell.Neighbours)
            {
                int nx = ax + dx;
                int ny = ay + dy;
                if (!this.IsFreeFloor(nx, ny, room) || !this.TryCommit(type, ax, ay, 1, 1, StructureRotation.North))
                {
                    continue;
                }

                this.Npc = (nx, ny);
                _reserved[_shell.Index(nx, ny)] = true;
                return true;
            }
        }

        return false;
    }

    // Furniture out on the apron (the smithy's yard), optionally with the NPC standing beside it.
    public bool TryPlaceInApron(StructureKind type, bool withNpc, ref DeterministicRandom rng)
    {
        (int fw, int fh) = this.FootprintOf(type, StructureRotation.North);
        List<(int X, int Y)> anchors = [];
        for (int y = _shell.BodyHeight; y + fh <= _shell.Height; y++)
        {
            for (int x = 0; x + fw <= _shell.Width; x++)
            {
                if (this.IsFreeApron(x, y, fw, fh))
                {
                    anchors.Add((x, y));
                }
            }
        }

        SeededShuffle.Apply(anchors, ref rng);
        foreach ((int ax, int ay) in anchors)
        {
            (int X, int Y)? npc = null;
            if (withNpc)
            {
                foreach ((int dx, int dy) in VillageBuildingShell.Neighbours)
                {
                    if (fw == 1 && fh == 1 && this.IsFreeApron(ax + dx, ay + dy, 1, 1))
                    {
                        npc = (ax + dx, ay + dy);
                        break;
                    }
                }

                if (npc is null)
                {
                    continue;
                }
            }

            for (int j = 0; j < fh; j++)
            {
                for (int i = 0; i < fw; i++)
                {
                    _blocked[_shell.Index(ax + i, ay + j)] = true;
                }
            }

            // Every free yard tile (and so the smith's spot) must still be reachable from the yard's open edge.
            if (!this.EveryFreeApronReachable())
            {
                for (int j = 0; j < fh; j++)
                {
                    for (int i = 0; i < fw; i++)
                    {
                        _blocked[_shell.Index(ax + i, ay + j)] = false;
                    }
                }

                continue;
            }

            this.Furniture.Add(new VillageFurniture(type, ax, ay, StructureRotation.North));
            if (npc is (int nx, int ny))
            {
                this.Npc = (nx, ny);
                _reserved[_shell.Index(nx, ny)] = true;
            }

            return true;
        }

        return false;
    }

    // A shop counter (two tables side by side) with the shopkeeper behind it, on the side away from the door.
    public bool TryPlaceCounter(int room, ref DeterministicRandom rng)
    {
        ReadOnlySpan<(int X, int Y)> anchors = this.CollectShuffledAnchors(room, 2, 1, againstWall: false, ref rng);
        foreach ((int ax, int ay) in anchors)
        {
            int ny = ay - 1;
            int nx = ax + (rng.NextBool() ? 0 : 1);
            if (!this.IsFreeFloor(nx, ny, room) || !this.IsFreeFloor(ax, ay + 1, room) || !this.IsFreeFloor(ax + 1, ay + 1, room))
            {
                continue;
            }

            if (!this.TryCommit(StructureKind.WoodTable, ax, ay, 1, 1, StructureRotation.North))
            {
                continue;
            }

            if (!this.TryCommit(StructureKind.WoodTable, ax + 1, ay, 1, 1, StructureRotation.North))
            {
                this.Uncommit(ax, ay, 1, 1);
                continue;
            }

            if (!this.Reachable(nx, ny))
            {
                this.Uncommit(ax, ay, 2, 1);
                continue;
            }

            this.Npc = (nx, ny);
            _reserved[_shell.Index(nx, ny)] = true;
            return true;
        }

        return false;
    }

    // Apron tiles reachable on foot from outside: the open bottom row and the open sides of the apron.
    private bool EveryFreeApronReachable()
    {
        Array.Clear(_bfsSeen);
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
                    _bfsSeen[k] = true;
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
                if (!_bfsSeen[n] && this.IsOpenApron(n))
                {
                    _bfsSeen[n] = true;
                    queue[count++] = n;
                }
            }
        }

        for (int k = _shell.BodyHeight * _shell.Width; k < _shell.Area; k++)
        {
            if (this.IsOpenApron(k) && !_bfsSeen[k])
            {
                return false;
            }
        }

        return true;
    }

    private bool IsOpenApron(int k) =>
        _shell.CellAt(k) is VillageBuildingTemplate.YardCell or VillageBuildingTemplate.PorchCell && !_blocked[k];

    private bool IsFreeApron(int x, int y, int fw, int fh)
    {
        for (int j = 0; j < fh; j++)
        {
            for (int i = 0; i < fw; i++)
            {
                int cx = x + i;
                int cy = y + j;
                if (cx < 0 || cx >= _shell.Width || cy < _shell.BodyHeight || cy >= _shell.Height)
                {
                    return false;
                }

                int k = _shell.Index(cx, cy);
                if (_shell.CellAt(k) != VillageBuildingTemplate.YardCell || _blocked[k] || _reserved[k])
                {
                    return false;
                }
            }
        }

        return true;
    }

    private ReadOnlySpan<(int X, int Y)> CollectShuffledAnchors(int room, int fw, int fh, bool againstWall, ref DeterministicRandom rng) =>
        this.CollectShuffledAnchors(room, fw, fh, againstWall, avoidDoors: false, ref rng);

    private ReadOnlySpan<(int X, int Y)> CollectShuffledAnchors(int room, int fw, int fh, bool againstWall, bool avoidDoors, ref DeterministicRandom rng)
    {
        _anchorScratch.Clear();
        for (int y = 0; y < _shell.BodyHeight; y++)
        {
            for (int x = 0; x < _shell.Width; x++)
            {
                bool fits = true;
                bool touchesWall = false;
                for (int j = 0; j < fh && fits; j++)
                {
                    for (int i = 0; i < fw; i++)
                    {
                        if (!this.IsFreeFloor(x + i, y + j, room) || (avoidDoors && this.IsNearDoor(x + i, y + j)))
                        {
                            fits = false;
                            break;
                        }

                        touchesWall |= this.TouchesWall(x + i, y + j);
                    }
                }

                if (fits && (!againstWall || touchesWall))
                {
                    _anchorScratch.Add((x, y));
                }
            }
        }

        SeededShuffle.Apply(_anchorScratch, ref rng);
        return CollectionsMarshal.AsSpan(_anchorScratch);
    }

    private bool IsNearDoor(int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (_shell.At(x + dx, y + dy) == VillageBuildingTemplate.DoorCell)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool TouchesWall(int x, int y)
    {
        foreach ((int dx, int dy) in VillageBuildingShell.Neighbours)
        {
            if (_shell.At(x + dx, y + dy) == VillageBuildingTemplate.WallCell)
            {
                return true;
            }
        }

        return false;
    }

    private bool TryCommit(StructureKind type, int ax, int ay, int fw, int fh, StructureRotation rotation)
    {
        for (int j = 0; j < fh; j++)
        {
            for (int i = 0; i < fw; i++)
            {
                _blocked[_shell.Index(ax + i, ay + j)] = true;
            }
        }

        if (!this.EveryFreeFloorReachable())
        {
            this.Uncommit(ax, ay, fw, fh);
            return false;
        }

        this.Furniture.Add(new VillageFurniture(type, ax, ay, rotation));
        return true;
    }

    private void Uncommit(int ax, int ay, int fw, int fh)
    {
        for (int j = 0; j < fh; j++)
        {
            for (int i = 0; i < fw; i++)
            {
                _blocked[_shell.Index(ax + i, ay + j)] = false;
            }
        }

        for (int k = this.Furniture.Count - 1; k >= 0; k--)
        {
            VillageFurniture f = this.Furniture[k];
            if (f.X >= ax && f.X < ax + fw && f.Y >= ay && f.Y < ay + fh)
            {
                this.Furniture.RemoveAt(k);
            }
        }
    }

    private bool Reachable(int x, int y) => this.ReachableSet()[_shell.Index(x, y)];

    private bool EveryFreeFloorReachable()
    {
        bool[] seen = this.ReachableSet();
        for (int i = 0; i < _shell.Area; i++)
        {
            if (_shell.CellAt(i) == VillageBuildingTemplate.FloorCell && !_blocked[i] && !seen[i])
            {
                return false;
            }
        }

        return true;
    }

    // Floor and doors reachable on foot from the tile inside the entrance.
    private bool[] ReachableSet()
    {
        Array.Clear(_bfsSeen);
        Span<int> queue = stackalloc int[_shell.Area];
        int start = _shell.Index(_shell.InsideEntrance.X, _shell.InsideEntrance.Y);
        if (_blocked[start])
        {
            return _bfsSeen;
        }

        _bfsSeen[start] = true;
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
                if (_bfsSeen[n] || _blocked[n] || c is not (VillageBuildingTemplate.FloorCell or VillageBuildingTemplate.DoorCell) ||
                    (c == VillageBuildingTemplate.DoorCell && ny == _shell.BodyHeight - 1))
                {
                    continue;
                }

                _bfsSeen[n] = true;
                queue[count++] = n;
            }
        }

        return _bfsSeen;
    }

    private bool IsFreeFloor(int x, int y, int room)
    {
        if (x < 0 || y < 0 || x >= _shell.Width || y >= _shell.BodyHeight)
        {
            return false;
        }

        int i = _shell.Index(x, y);
        return _shell.CellAt(i) == VillageBuildingTemplate.FloorCell && !_blocked[i] && !_reserved[i] && _plan.RoomAt(i) == room;
    }

    // Nothing is placed on the floor beside a door, nor on the apron in front of the entrance: the ways stay clear.
    private void ReserveDoorways()
    {
        for (int y = _shell.BodyHeight; y < _shell.Height; y++)
        {
            _reserved[_shell.Index(_shell.EntranceX, y)] = true;
        }

        for (int i = 0; i < _shell.Area; i++)
        {
            if (_shell.CellAt(i) != VillageBuildingTemplate.DoorCell)
            {
                continue;
            }

            foreach ((int dx, int dy) in VillageBuildingShell.Neighbours)
            {
                int nx = (i % _shell.Width) + dx;
                int ny = (i / _shell.Width) + dy;
                if (_shell.At(nx, ny) == VillageBuildingTemplate.FloorCell)
                {
                    _reserved[_shell.Index(nx, ny)] = true;
                }
            }
        }
    }

    private (int W, int H) FootprintOf(StructureKind type, StructureRotation rotation) =>
        _structures.TryGet(type, out StructureDefinition def) ? def.GetFootprint(rotation) : (1, 1);
}
