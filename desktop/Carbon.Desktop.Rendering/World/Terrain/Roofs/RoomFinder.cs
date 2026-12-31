// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>Finds the rooms of an area of the building grid from their walls, as the engine counts a room.</summary>
internal sealed class RoomFinder
{
    private static readonly (int X, int Y)[] s_cardinal = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private readonly List<(int X, int Y)> _floor = new(RoomDetector.DefaultMaxRoomTiles);
    private readonly List<(int X, int Y)> _doors = new(8);
    private readonly Queue<(int X, int Y)> _queue = new(RoomDetector.DefaultMaxRoomTiles * 2);
    private readonly HashSet<(int X, int Y)> _visited = new(RoomDetector.DefaultMaxRoomTiles * 2);

    // Tiles a flood of this scan proved to lie in no room, so that open ground is walked once.
    private readonly HashSet<(int X, int Y)> _openGround = new(1024);

    /// <summary>
    /// Gets what the last <see cref="Find"/> looked at: the area, and as far beyond it as a search for a room walked.
    /// </summary>
    public TileBounds Walked { get; private set; }

    /// <summary>Adds to <paramref name="houses"/> every room whose walls stand in <paramref name="area"/>.</summary>
    public void Find(BuildingGrid grid, TileBounds area, HousesInView houses)
    {
        _openGround.Clear();
        this.Walked = area;
        for (int by = area.MinY >> 4; by <= area.MaxY >> 4; by++)
        {
            int wyStart = Math.Max(area.MinY, by << 4);
            int wyEnd = Math.Min(area.MaxY, (by << 4) + 15);
            for (int bx = area.MinX >> 4; bx <= area.MaxX >> 4; bx++)
            {
                if (!grid.HasStructuresInCell(bx, by))
                {
                    continue;
                }

                int wxStart = Math.Max(area.MinX, bx << 4);
                int wxEnd = Math.Min(area.MaxX, (bx << 4) + 15);
                for (int wy = wyStart; wy <= wyEnd; wy++)
                {
                    for (int wx = wxStart; wx <= wxEnd; wx++)
                    {
                        if (grid.IsRoomBoundaryAt(wx, wy))
                        {
                            this.FindBeside(grid, wx, wy, houses);
                        }
                    }
                }
            }
        }
    }

    private void FindBeside(BuildingGrid grid, int wx, int wy, HousesInView houses)
    {
        for (int i = 0; i < s_cardinal.Length; i++)
        {
            int nx = wx + s_cardinal[i].X;
            int ny = wy + s_cardinal[i].Y;
            if (!houses.IsRoofedTile(nx, ny) && !_openGround.Contains((nx, ny)) && !grid.IsRoomBoundaryAt(nx, ny))
            {
                this.Flood(grid, nx, ny, houses);
            }
        }
    }

    private void Flood(BuildingGrid grid, int startX, int startY, HousesInView houses)
    {
        _queue.Clear();
        _visited.Clear();
        _floor.Clear();
        _doors.Clear();
        _queue.Enqueue((startX, startY));
        _ = _visited.Add((startX, startY));
        this.Walk(startX, startY);
        int minX = startX;
        int maxX = startX;
        int minY = startY;
        int maxY = startY;
        StructureKind wall = StructureKind.None;
        StructureKind floor = StructureKind.None;
        int shelves = 0;
        bool forge = false;
        int stoveX = int.MinValue;
        int stoveY = int.MinValue;
        int doorX = int.MinValue;
        int doorY = int.MinValue;
        bool hasNoRoof = false;

        while (_queue.Count > 0)
        {
            (int cx, int cy) = _queue.Dequeue();
            if (_floor.Count >= RoomDetector.DefaultMaxRoomTiles || _openGround.Contains((cx, cy)))
            {
                _openGround.UnionWith(_visited);
                return;
            }

            _floor.Add((cx, cy));
            hasNoRoof |= grid.Roofs.IsNoRoofAt(cx, cy);
            minX = Math.Min(minX, cx);
            maxX = Math.Max(maxX, cx);
            minY = Math.Min(minY, cy);
            maxY = Math.Max(maxY, cy);
            if (grid.TryGetStructure(cx, cy, out StructureTile inner) && !inner.IsDestroyed)
            {
                if (inner.Type == StructureKind.WoodShelf)
                {
                    shelves++;
                }
                else if (inner.Type == StructureKind.ForgeAnvil)
                {
                    forge = true;
                }
                else if (inner.Type == StructureKind.Stove)
                {
                    (stoveX, stoveY) = (cx, cy);
                }
                else if (inner.Category == StructureCategory.Floor && floor == StructureKind.None)
                {
                    floor = inner.Type;
                }
            }

            for (int i = 0; i < s_cardinal.Length; i++)
            {
                int nx = cx + s_cardinal[i].X;
                int ny = cy + s_cardinal[i].Y;
                if (!grid.IsRoomBoundaryAt(nx, ny))
                {
                    if (_visited.Add((nx, ny)))
                    {
                        _queue.Enqueue((nx, ny));
                        this.Walk(nx, ny);
                    }

                    continue;
                }

                hasNoRoof |= grid.Roofs.IsNoRoofAt(nx, ny);
                if (!grid.TryGetStructure(nx, ny, out StructureTile w))
                {
                    continue;
                }

                if (wall == StructureKind.None && w.Category == StructureCategory.Wall)
                {
                    wall = w.Type;
                }
                else if (w.Category == StructureCategory.Door)
                {
                    if (doorX == int.MinValue)
                    {
                        (doorX, doorY) = (nx, ny);
                    }

                    if (!_doors.Contains((nx, ny)))
                    {
                        _doors.Add((nx, ny));
                    }
                }
            }
        }

        // The roof spans the interior plus the walls around it.
        RoofEmblem emblem = forge ? RoofEmblem.Anvil : shelves >= 3 ? RoofEmblem.Goods : RoofEmblem.None;
        bool rectangular = !hasNoRoof && _floor.Count == (maxX - minX + 1) * (maxY - minY + 1);
        RoofRoom room = new(
            minX - 1, minY - 1, maxX + 1, maxY + 1, 0, 0, StyleOf(wall, floor), emblem, rectangular, stoveX, stoveY, doorX, doorY);
        houses.AddRoom(in room, _floor, _doors);
    }

    private void Walk(int x, int y)
    {
        TileBounds walked = this.Walked;
        this.Walked = new TileBounds(
            Math.Min(walked.MinX, x), Math.Min(walked.MinY, y), Math.Max(walked.MaxX, x), Math.Max(walked.MaxY, y));
    }

    private static RoofStyle StyleOf(StructureKind wall, StructureKind floor) =>
        wall == StructureKind.SandstoneWall ? RoofStyle.FlatClay :
        wall == StructureKind.StoneWall ? RoofStyle.Slate :
        wall == StructureKind.MetalWall ? RoofStyle.Metal :
        floor == StructureKind.PlankDeck ? RoofStyle.Thatch :
        RoofStyle.Shingle;
}
