// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Settlements.Buildings;

/// <summary>Where a piece may stand: the free tiles of a room and of the apron, offered in the building's random order.</summary>
internal sealed class FurnitureSpots
{
    private readonly VillageBuildingShell _shell;
    private readonly VillageRoomPlan _plan;
    private readonly FloorOccupancy _occupancy;
    private readonly List<(int X, int Y)> _anchorScratch = [];

    public FurnitureSpots(VillageBuildingShell shell, VillageRoomPlan plan, FloorOccupancy occupancy)
    {
        _shell = shell;
        _plan = plan;
        _occupancy = occupancy;
    }

    /// <summary>Gets whether the tile is floor of <paramref name="room"/> with nothing on it and not kept free.</summary>
    public bool IsFreeFloor(int x, int y, int room)
    {
        if (x < 0 || y < 0 || x >= _shell.Width || y >= _shell.BodyHeight)
        {
            return false;
        }

        int i = _shell.Index(x, y);
        return _shell.CellAt(i) == VillageBuildingTemplate.FloorCell && !_occupancy.IsBlocked(i) && !_occupancy.IsReserved(i) &&
            _plan.RoomAt(i) == room;
    }

    /// <summary>Gets whether the whole rectangle is free yard of the apron.</summary>
    public bool IsFreeApron(int x, int y, int width, int height)
    {
        for (int j = 0; j < height; j++)
        {
            for (int i = 0; i < width; i++)
            {
                int cx = x + i;
                int cy = y + j;
                if (cx < 0 || cx >= _shell.Width || cy < _shell.BodyHeight || cy >= _shell.Height)
                {
                    return false;
                }

                int k = _shell.Index(cx, cy);
                if (_shell.CellAt(k) != VillageBuildingTemplate.YardCell || _occupancy.IsBlocked(k) || _occupancy.IsReserved(k))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Gets the corners where a piece of this size fits into <paramref name="room"/>, shuffled. The span is valid until the
    /// next call.
    /// </summary>
    public ReadOnlySpan<(int X, int Y)> InRoom(
        int room, int width, int height, bool againstWall, bool avoidDoors, ref DeterministicRandom rng)
    {
        _anchorScratch.Clear();
        for (int y = 0; y < _shell.BodyHeight; y++)
        {
            for (int x = 0; x < _shell.Width; x++)
            {
                bool fits = true;
                bool touchesWall = false;
                for (int j = 0; j < height && fits; j++)
                {
                    for (int i = 0; i < width; i++)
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

    /// <summary>Gets the corners where a piece of this size fits into the yard, shuffled.</summary>
    public List<(int X, int Y)> InApron(int width, int height, ref DeterministicRandom rng)
    {
        List<(int X, int Y)> anchors = [];
        for (int y = _shell.BodyHeight; y + height <= _shell.Height; y++)
        {
            for (int x = 0; x + width <= _shell.Width; x++)
            {
                if (this.IsFreeApron(x, y, width, height))
                {
                    anchors.Add((x, y));
                }
            }
        }

        SeededShuffle.Apply(anchors, ref rng);
        return anchors;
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
}
