// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Terrain;

internal sealed partial class RoofRenderer
{
    /// <summary>Re-detects rooms when the grid changed or the view left the scanned area.</summary>
    public void Refresh(BuildingGrid grid, float minX, float minY, float maxX, float maxY)
    {
        ArgumentNullException.ThrowIfNull(grid);
        int vMinX = (int)MathF.Floor(minX / _tileSize);
        int vMinY = (int)MathF.Floor(minY / _tileSize);
        int vMaxX = (int)MathF.Floor(maxX / _tileSize);
        int vMaxY = (int)MathF.Floor(maxY / _tileSize);
        bool inside = vMinX >= _scanned.MinX && vMinY >= _scanned.MinY && vMaxX <= _scanned.MaxX && vMaxY <= _scanned.MaxY;
        if (grid.Revision == _cachedRevision && inside)
        {
            return;
        }

        _cachedRevision = grid.Revision;
        _scanned = (vMinX - ScanMargin, vMinY - ScanMargin, vMaxX + ScanMargin, vMaxY + ScanMargin);
        _rooms.Clear();
        _roomTiles.Clear();
        _floorTiles.Clear();
        _tileToRoom.Clear();
        _openGround.Clear();

        int minCellX = _scanned.MinX >> 4;
        int maxCellX = _scanned.MaxX >> 4;
        int minCellY = _scanned.MinY >> 4;
        int maxCellY = _scanned.MaxY >> 4;
        for (int by = minCellY; by <= maxCellY; by++)
        {
            int cellStartY = by << 4;
            int wyStart = Math.Max(_scanned.MinY, cellStartY);
            int wyEnd = Math.Min(_scanned.MaxY, cellStartY + 15);
            for (int bx = minCellX; bx <= maxCellX; bx++)
            {
                if (!grid.HasStructuresInCell(bx, by))
                {
                    continue;
                }

                int cellStartX = bx << 4;
                int wxStart = Math.Max(_scanned.MinX, cellStartX);
                int wxEnd = Math.Min(_scanned.MaxX, cellStartX + 15);
                for (int wy = wyStart; wy <= wyEnd; wy++)
                {
                    for (int wx = wxStart; wx <= wxEnd; wx++)
                    {
                        if (!grid.TryGetStructure(wx, wy, out StructureTile st) ||
                            st.IsDestroyed ||
                            st.Category is not (StructureCategory.Wall or StructureCategory.Door))
                        {
                            continue;
                        }

                        for (int i = 0; i < s_cardinal.Length; i++)
                        {
                            int nx = wx + s_cardinal[i].X;
                            int ny = wy + s_cardinal[i].Y;
                            if (!_tileToRoom.ContainsKey((nx, ny)) && !_openGround.Contains((nx, ny)) && !grid.IsRoomBoundaryAt(nx, ny))
                            {
                                this.TryDetectRoom(grid, nx, ny);
                            }
                        }
                    }
                }
            }
        }

        this.GroupBuildings();
        this.LayOutFronts(grid);
    }

    // Rooms whose outlines (interior plus walls) touch share a wall or a door: they are one building and fade together.
    private void GroupBuildings()
    {
        _buildingOf.Clear();
        _buildings.Clear();
        _buildingIsSingleRect.Clear();
        _buildingSnowed.Clear();
        for (int i = 0; i < _rooms.Count; i++)
        {
            _buildingOf.Add(-1);
        }

        for (int i = 0; i < _rooms.Count; i++)
        {
            if (_buildingOf[i] >= 0)
            {
                continue;
            }

            int building = _buildings.Count;
            (int MinX, int MinY, int MaxX, int MaxY) box = (_rooms[i].MinX, _rooms[i].MinY, _rooms[i].MaxX, _rooms[i].MaxY);
            _buildingOf[i] = building;
            int roomCount = 1;
            bool firstIsRect = _rooms[i].IsRectangular;
            _roomQueue.Clear();
            _roomQueue.Enqueue(i);
            while (_roomQueue.Count > 0)
            {
                RoofRoom a = _rooms[_roomQueue.Dequeue()];
                for (int j = 0; j < _rooms.Count; j++)
                {
                    RoofRoom b = _rooms[j];
                    if (_buildingOf[j] < 0 && a.MinX <= b.MaxX && a.MaxX >= b.MinX && a.MinY <= b.MaxY && a.MaxY >= b.MinY)
                    {
                        _buildingOf[j] = building;
                        roomCount++;
                        box = (Math.Min(box.MinX, b.MinX), Math.Min(box.MinY, b.MinY), Math.Max(box.MaxX, b.MaxX), Math.Max(box.MaxY, b.MaxY));
                        _roomQueue.Enqueue(j);
                    }
                }
            }

            _buildings.Add(box);
            _buildingIsSingleRect.Add(roomCount == 1 && firstIsRect);
            _buildingSnowed.Add(RoofSnow.LiesOn(_ground.SampleTile((box.MinX + box.MaxX) >> 1, (box.MinY + box.MaxY) >> 1).Biome));
        }
    }

    private void TryDetectRoom(BuildingGrid grid, int startX, int startY)
    {
        _queue.Clear();
        _visited.Clear();
        _queue.Enqueue((startX, startY));
        _ = _visited.Add((startX, startY));
        int tileStart = _roomTiles.Count;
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
        _scratchDoors.Clear();

        while (_queue.Count > 0)
        {
            (int cx, int cy) = _queue.Dequeue();
            if (_roomTiles.Count - tileStart >= RoomDetector.DefaultMaxRoomTiles || _openGround.Contains((cx, cy)))
            {
                _openGround.UnionWith(_visited);
                _roomTiles.RemoveRange(tileStart, _roomTiles.Count - tileStart);
                return;
            }

            _roomTiles.Add((cx, cy));
            if (grid.IsNoRoofAt(cx, cy))
            {
                hasNoRoof = true;
            }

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
                if (grid.IsRoomBoundaryAt(nx, ny))
                {
                    if (grid.IsNoRoofAt(nx, ny))
                    {
                        hasNoRoof = true;
                    }

                    if (grid.TryGetStructure(nx, ny, out StructureTile w))
                    {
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

                            if (!_scratchDoors.Contains((nx, ny)))
                            {
                                _scratchDoors.Add((nx, ny));
                            }
                        }
                    }

                    continue;
                }

                if (_visited.Add((nx, ny)))
                {
                    _queue.Enqueue((nx, ny));
                }
            }
        }

        int count = _roomTiles.Count - tileStart;
        int index = _rooms.Count;
        for (int i = tileStart; i < _roomTiles.Count; i++)
        {
            (int X, int Y) floorTile = _roomTiles[i];
            _ = _floorTiles.Add(floorTile);
            _tileToRoom[floorTile] = index;
        }

        for (int i = 0; i < _scratchDoors.Count; i++)
        {
            _ = _tileToRoom.TryAdd(_scratchDoors[i], index);
        }

        // The roof spans the interior plus the walls around it.
        RoofStyle style = ResolveStyle(wall, floor);
        RoofEmblem emblem = forge ? RoofEmblem.Anvil : shelves >= 3 ? RoofEmblem.Goods : RoofEmblem.None;
        bool rectangular = !hasNoRoof && count == (maxX - minX + 1) * (maxY - minY + 1);
        _rooms.Add(new RoofRoom(minX - 1, minY - 1, maxX + 1, maxY + 1, tileStart, count, style, emblem, rectangular, stoveX, stoveY, doorX, doorY));
    }

    private static RoofStyle ResolveStyle(StructureKind wall, StructureKind floor) =>
        wall == StructureKind.SandstoneWall ? RoofStyle.FlatClay :
        wall == StructureKind.StoneWall ? RoofStyle.Slate :
        wall == StructureKind.MetalWall ? RoofStyle.Metal :
        floor == StructureKind.PlankDeck ? RoofStyle.Thatch :
        RoofStyle.Shingle;
}
