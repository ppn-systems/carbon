// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Maps.Building.Structures;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Settlements.Buildings;

internal sealed partial class VillageBuildingBuilder
{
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
            foreach ((int dx, int dy) in s_steps)
            {
                int nx = ax + dx;
                int ny = ay + dy;
                if (!this.IsFreeFloor(nx, ny, room) || !this.TryCommit(type, ax, ay, 1, 1, StructureRotation.North))
                {
                    continue;
                }

                this.Npc = (nx, ny);
                _reserved[this.Index(nx, ny)] = true;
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
        for (int y = this.BodyHeight; y + fh <= this.Height; y++)
        {
            for (int x = 0; x + fw <= this.Width; x++)
            {
                if (this.IsFreeApron(x, y, fw, fh))
                {
                    anchors.Add((x, y));
                }
            }
        }

        Shuffle(anchors, ref rng);
        foreach ((int ax, int ay) in anchors)
        {
            (int X, int Y)? npc = null;
            if (withNpc)
            {
                foreach ((int dx, int dy) in s_steps)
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
                    _blocked[this.Index(ax + i, ay + j)] = true;
                }
            }

            // Every free yard tile (and so the smith's spot) must still be reachable from the yard's open edge.
            if (!this.EveryFreeApronReachable())
            {
                for (int j = 0; j < fh; j++)
                {
                    for (int i = 0; i < fw; i++)
                    {
                        _blocked[this.Index(ax + i, ay + j)] = false;
                    }
                }

                continue;
            }

            this.Furniture.Add(new VillageFurniture(type, ax, ay, StructureRotation.North));
            if (npc is (int nx, int ny))
            {
                this.Npc = (nx, ny);
                _reserved[this.Index(nx, ny)] = true;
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
            _reserved[this.Index(nx, ny)] = true;
            return true;
        }

        return false;
    }

    // Apron tiles reachable on foot from outside: the open bottom row and the open sides of the apron.
    private bool EveryFreeApronReachable()
    {
        Array.Clear(_bfsSeen);
        _bfsQueue.Clear();
        for (int y = this.BodyHeight; y < this.Height; y++)
        {
            for (int x = 0; x < this.Width; x++)
            {
                bool edge = y == this.Height - 1 || x == 0 || x == this.Width - 1;
                int k = this.Index(x, y);
                if (edge && this.IsOpenApron(k))
                {
                    _bfsSeen[k] = true;
                    _bfsQueue.Enqueue(k);
                }
            }
        }

        while (_bfsQueue.Count > 0)
        {
            int k = _bfsQueue.Dequeue();
            foreach ((int dx, int dy) in s_steps)
            {
                int nx = (k % this.Width) + dx;
                int ny = (k / this.Width) + dy;
                if (nx < 0 || nx >= this.Width || ny < this.BodyHeight || ny >= this.Height)
                {
                    continue;
                }

                int n = this.Index(nx, ny);
                if (!_bfsSeen[n] && this.IsOpenApron(n))
                {
                    _bfsSeen[n] = true;
                    _bfsQueue.Enqueue(n);
                }
            }
        }

        for (int k = this.BodyHeight * this.Width; k < this.Cells.Length; k++)
        {
            if (this.IsOpenApron(k) && !_bfsSeen[k])
            {
                return false;
            }
        }

        return true;
    }

    private bool IsOpenApron(int k) =>
        this.Cells[k] is VillageBuildingTemplate.YardCell or VillageBuildingTemplate.PorchCell && !_blocked[k];

    private bool IsFreeApron(int x, int y, int fw, int fh)
    {
        for (int j = 0; j < fh; j++)
        {
            for (int i = 0; i < fw; i++)
            {
                int cx = x + i;
                int cy = y + j;
                if (cx < 0 || cx >= this.Width || cy < this.BodyHeight || cy >= this.Height)
                {
                    return false;
                }

                int k = this.Index(cx, cy);
                if (this.Cells[k] != VillageBuildingTemplate.YardCell || _blocked[k] || _reserved[k])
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
        for (int y = 0; y < this.BodyHeight; y++)
        {
            for (int x = 0; x < this.Width; x++)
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

        Shuffle(_anchorScratch, ref rng);
        return CollectionsMarshal.AsSpan(_anchorScratch);
    }

    private bool IsNearDoor(int x, int y)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (this.At(x + dx, y + dy) == VillageBuildingTemplate.DoorCell)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool TouchesWall(int x, int y)
    {
        foreach ((int dx, int dy) in s_steps)
        {
            if (this.At(x + dx, y + dy) == VillageBuildingTemplate.WallCell)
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
                _blocked[this.Index(ax + i, ay + j)] = true;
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
                _blocked[this.Index(ax + i, ay + j)] = false;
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

    private bool Reachable(int x, int y) => this.ReachableSet()[this.Index(x, y)];

    private bool EveryFreeFloorReachable()
    {
        bool[] seen = this.ReachableSet();
        for (int i = 0; i < this.Cells.Length; i++)
        {
            if (this.Cells[i] == VillageBuildingTemplate.FloorCell && !_blocked[i] && !seen[i])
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
        _bfsQueue.Clear();
        int start = this.Index(this.InsideEntrance.X, this.InsideEntrance.Y);
        if (_blocked[start])
        {
            return _bfsSeen;
        }

        _bfsSeen[start] = true;
        _bfsQueue.Enqueue(start);
        while (_bfsQueue.Count > 0)
        {
            int i = _bfsQueue.Dequeue();
            foreach ((int dx, int dy) in s_steps)
            {
                int nx = (i % this.Width) + dx;
                int ny = (i / this.Width) + dy;
                if (nx < 0 || ny < 0 || nx >= this.Width || ny >= this.BodyHeight)
                {
                    continue;
                }

                int n = this.Index(nx, ny);
                char c = this.Cells[n];
                if (_bfsSeen[n] || _blocked[n] || c is not (VillageBuildingTemplate.FloorCell or VillageBuildingTemplate.DoorCell) ||
                    (c == VillageBuildingTemplate.DoorCell && ny == this.BodyHeight - 1))
                {
                    continue;
                }

                _bfsSeen[n] = true;
                _bfsQueue.Enqueue(n);
            }
        }

        return _bfsSeen;
    }

    private bool IsFreeFloor(int x, int y, int room)
    {
        if (x < 0 || y < 0 || x >= this.Width || y >= this.BodyHeight)
        {
            return false;
        }

        int i = this.Index(x, y);
        return this.Cells[i] == VillageBuildingTemplate.FloorCell && !_blocked[i] && !_reserved[i] && _room[i] == room;
    }
}
