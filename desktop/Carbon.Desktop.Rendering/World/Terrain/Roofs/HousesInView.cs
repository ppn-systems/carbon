// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// The houses in view (ADR-025): the rooms, the buildings they form, and what a tile belongs to. <see cref="RoomFinder"/>
/// and <see cref="BuildingGrouper"/> fill it; everything else reads it.
/// </summary>
internal sealed class HousesInView(float tileSize)
{
    private readonly List<RoofRoom> _rooms = new(64);
    private readonly List<(int X, int Y)> _roomTiles = new(1024);
    private readonly HashSet<(int X, int Y)> _floorTiles = new(1024);
    private readonly Dictionary<(int X, int Y), int> _tileToRoom = new(1024);
    private readonly List<int> _buildingOf = new(64);
    private readonly List<Building> _buildings = new(32);

    private readonly record struct Building(TileBounds Bounds, int Rooms, int Tiles, bool IsSnowed, RoofEmblem Trade = RoofEmblem.None);

    public int RoomCount => _rooms.Count;

    public int BuildingCount => _buildings.Count;

    /// <summary>Gets every floor and door tile under some roof, with its room.</summary>
    public IReadOnlyDictionary<(int X, int Y), int> RoofedTiles => _tileToRoom;

    public RoofRoom Room(int room) => _rooms[room];

    public ReadOnlySpan<(int X, int Y)> FloorOf(int room) =>
        CollectionsMarshal.AsSpan(_roomTiles).Slice(_rooms[room].TileStart, _rooms[room].TileCount);

    public int BuildingOf(int room) => _buildingOf[room];

    public TileBounds BoundsOf(int building) => _buildings[building].Bounds;

    public int RoomsIn(int building) => _buildings[building].Rooms;

    public int FloorTilesIn(int building) => _buildings[building].Tiles;

    public bool IsSnowed(int building) => _buildings[building].IsSnowed;

    /// <summary>Gets what the building is by, as <see cref="HouseTrade"/> read it.</summary>
    public RoofEmblem TradeOf(int building) => _buildings[building].Trade;

    public void SetTrade(int building, RoofEmblem trade) => _buildings[building] = _buildings[building] with { Trade = trade };

    public void MoveIn(int room, HouseUses use) => _rooms[room] = _rooms[room] with { Use = use };

    /// <summary>Has a room hang the sign of its building's trade.</summary>
    public void HangSign(int room, RoofEmblem trade) => _rooms[room] = _rooms[room] with { Emblem = trade };

    /// <summary>Gets the building with these bounds, or -1: its place in the list changes with every scan.</summary>
    public int IndexOfBuilding(TileBounds bounds)
    {
        for (int i = 0; i < _buildings.Count; i++)
        {
            if (_buildings[i].Bounds == bounds)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Gets whether the tile is under a detected roof.</summary>
    public bool IsRoofedTile(int tx, int ty) => _tileToRoom.ContainsKey((tx, ty));

    public bool TryGetRoomOfTile(int tx, int ty, out int room) => _tileToRoom.TryGetValue((tx, ty), out room);

    public bool IsFloorTile(int tx, int ty) => _floorTiles.Contains((tx, ty));

    /// <summary>Gets whether a tile belongs to <paramref name="building"/> (floors, rooms, doors, or perimeter walls).</summary>
    public bool IsTileInBuilding(BuildingGrid grid, int tx, int ty, int building)
    {
        ArgumentNullException.ThrowIfNull(grid);
        if ((uint)building >= (uint)_buildings.Count)
        {
            return false;
        }

        if (_tileToRoom.TryGetValue((tx, ty), out int room) && _buildingOf[room] == building)
        {
            return true;
        }

        if (!grid.IsRoomBoundaryAt(tx, ty))
        {
            return false;
        }

        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = tx + dx;
                int ny = ty + dy;
                if ((dx != 0 || dy != 0) && _floorTiles.Contains((nx, ny)) && _tileToRoom.TryGetValue((nx, ny), out int beside) &&
                    _buildingOf[beside] == building)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Gets whether a world position lies within <paramref name="building"/>.</summary>
    public bool IsWorldPositionInBuilding(BuildingGrid grid, Vector2 worldPos, int building) =>
        this.IsTileInBuilding(grid, (int)MathF.Floor(worldPos.X / tileSize), (int)MathF.Floor(worldPos.Y / tileSize), building);

    public void Clear()
    {
        _rooms.Clear();
        _roomTiles.Clear();
        _floorTiles.Clear();
        _tileToRoom.Clear();
        _buildingOf.Clear();
        _buildings.Clear();
    }

    /// <summary>Adds a room with its floor tiles and the doors in its walls; a door belongs to the first room that has it.</summary>
    public void AddRoom(in RoofRoom room, List<(int X, int Y)> floor, List<(int X, int Y)> doors)
    {
        int index = _rooms.Count;
        _rooms.Add(room with { TileStart = _roomTiles.Count, TileCount = floor.Count });
        _buildingOf.Add(-1);
        for (int i = 0; i < floor.Count; i++)
        {
            _roomTiles.Add(floor[i]);
            _ = _floorTiles.Add(floor[i]);
            _tileToRoom[floor[i]] = index;
        }

        for (int i = 0; i < doors.Count; i++)
        {
            _ = _tileToRoom.TryAdd(doors[i], index);
        }
    }

    /// <summary>Makes one building of <paramref name="rooms"/>.</summary>
    public void AddBuilding(List<int> rooms, TileBounds bounds, bool isSnowed)
    {
        int index = _buildings.Count;
        int tiles = 0;
        for (int i = 0; i < rooms.Count; i++)
        {
            _buildingOf[rooms[i]] = index;
            tiles += _rooms[rooms[i]].TileCount;
        }

        _buildings.Add(new Building(bounds, rooms.Count, tiles, isSnowed));
    }
}
