// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// Draws roofs over enclosed rooms of the building grid, for village houses and player builds alike (ADR-025). Rooms are
/// found from their walls, cached until <see cref="BuildingGrid.Revision"/> changes, and roofed in the style of their
/// walls: timber shingles, swamp thatch, dark slate over stone, or a flat desert roof with a parapet, and snow lies on
/// any of them on cold ground (<see cref="RoofSnow"/>). Rooms that share a wall form one building. Dynamic cutaway (ADR-027 revision 3): the whole roof of the building the local player
/// stands in is lifted off, and the roofs of buildings near the player fade with distance, so interiors show when you are
/// inside or next to them. Stoves get a chimney; a forge or a row of shelves gets a shop sign. Steady-state frames do not
/// allocate.
/// </summary>
internal sealed partial class RoofRenderer
{
    /// <summary>UI: distance in tiles from a building's walls beyond which its roof is fully opaque.</summary>
    internal const float FadeStartTiles = 3.5f;

    /// <summary>UI: opacity of a roof seen from right outside its walls (porch, yard, doorstep).</summary>
    internal const float NearAlpha = 0.3f;

    /// <summary>UI: most quads one visible house may cost.</summary>
    internal const int MaxQuadsPerHouse = 500;

    private const int ScanMargin = 12;
    private const float OpenDoorEntryThresholdPx = 5.5f;

    private static readonly (int X, int Y)[] s_cardinal = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private readonly float _tileSize;
    private readonly ITileSource _ground;
    private readonly List<RoofRoom> _rooms = new(64);
    private readonly List<int> _buildingOf = new(64);
    private readonly List<(int MinX, int MinY, int MaxX, int MaxY)> _buildings = new(32);
    private readonly List<bool> _buildingIsSingleRect = new(32);
    private readonly List<bool> _buildingSnowed = new(32);
    private readonly Queue<int> _roomQueue = new(16);
    private readonly List<(int X, int Y)> _roomTiles = new(1024);
    private readonly List<int> _lightsUsed = new(32);
    private readonly HashSet<(int X, int Y)> _floorTiles = new(1024);
    private readonly List<(int X, int Y)> _scratchDoors = new(8);
    private readonly Dictionary<(int X, int Y), int> _tileToRoom = new(1024);
    private readonly Queue<(int X, int Y)> _queue = new(RoomDetector.DefaultMaxRoomTiles * 2);
    private readonly HashSet<(int X, int Y)> _visited = new(RoomDetector.DefaultMaxRoomTiles * 2);

    // Tiles a flood of this scan proved to lie in no room, so that open ground is walked once.
    private readonly HashSet<(int X, int Y)> _openGround = new(1024);
    private readonly RoofSurfaceRenderer _surface;
    private readonly FacadeRenderer _facade;
    private readonly HouseFrontLayout _layout;
    private readonly List<int> _roomsInBuilding = new(32);
    private readonly List<int> _tilesInBuilding = new(32);
    private int _cachedRevision = -1;

    // The house the player last stood in, by its bounds: its place in the list changes with every scan.
    private (int MinX, int MinY, int MaxX, int MaxY)? _lastActive;
    private int _cutAway = -1;
    private (int MinX, int MinY, int MaxX, int MaxY) _scanned;

    /// <summary>Initializes a new instance of the <see cref="RoofRenderer"/> class.</summary>
    /// <param name="tileSize">Tile edge in world pixels.</param>
    /// <param name="ground">The terrain the houses stand on.</param>
    public RoofRenderer(float tileSize, ITileSource ground)
    {
        _ground = ground ?? throw new ArgumentNullException(nameof(ground));
        _tileSize = tileSize;
        _surface = new RoofSurfaceRenderer(tileSize);
        _layout = new HouseFrontLayout(tileSize);
        _facade = new FacadeRenderer(tileSize, _layout);
    }

    /// <summary>Gets or sets whether motion is reduced: chimney smoke stands still.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Gets the fronts of the rooms of the last <see cref="Refresh"/>.</summary>
    internal HouseFrontLayout Fronts => _layout;

    /// <summary>Gets whether the tile (<paramref name="tx"/>, <paramref name="ty"/>) is under a detected roof.</summary>
    public bool IsRoofedTile(int tx, int ty) => _tileToRoom.ContainsKey((tx, ty));

    /// <summary>Gets the building bounds (in world pixels) the position stands in or is stepping into through an open doorway.</summary>
    public bool TryGetRoomAt(BuildingGrid? grid, Vector2 worldPos, out RectangleF room)
    {
        if (this.TryResolvePlayerRoom(grid, worldPos, out int index))
        {
            (int minX, int minY, int maxX, int maxY) = _buildings[_buildingOf[index]];
            room = new RectangleF(minX * _tileSize, minY * _tileSize, (maxX - minX + 1) * _tileSize, (maxY - minY + 1) * _tileSize);
            return true;
        }

        room = default;
        return false;
    }

    /// <summary>Gets the active building index for the player, or the last building while <paramref name="interiorBlend"/> fades out.</summary>
    public int ActiveOrFadingBuilding(BuildingGrid? grid, Vector2 playerWorld, float interiorBlend)
    {
        int current = this.PlayerBuilding(grid, playerWorld);
        if (current >= 0)
        {
            _lastActive = _buildings[current];
            return current;
        }

        if (interiorBlend > 0.005f && _lastActive is { } left)
        {
            return _buildings.IndexOf(left);
        }

        _lastActive = null;
        return -1;
    }

    /// <summary>Gets whether tile (<paramref name="tx"/>, <paramref name="ty"/>) belongs to <paramref name="building"/> (floors, rooms, doors, or perimeter walls).</summary>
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
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                int nx = tx + dx;
                int ny = ty + dy;
                if (_floorTiles.Contains((nx, ny)) && _tileToRoom.TryGetValue((nx, ny), out int adjRoom) && _buildingOf[adjRoom] == building)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Gets whether a world position lies within <paramref name="building"/>.</summary>
    public bool IsWorldPositionInBuilding(BuildingGrid grid, Vector2 worldPos, int building)
    {
        int tx = (int)MathF.Floor(worldPos.X / _tileSize);
        int ty = (int)MathF.Floor(worldPos.Y / _tileSize);
        return this.IsTileInBuilding(grid, tx, ty, building);
    }

    /// <summary>
    /// Gets the opacity of the roof over a tile, as <see cref="Draw"/> draws it, for a player at a position: 0 inside that
    /// building, fading in from <see cref="NearAlpha"/> at its walls to 1 at <see cref="FadeStartTiles"/>. 1 for a tile
    /// under no roof.
    /// </summary>
    /// <param name="tileX">World tile X (inside a room).</param>
    /// <param name="tileY">World tile Y.</param>
    /// <param name="playerWorld">Local player position in world pixels.</param>
    /// <returns>The roof opacity, 0..1.</returns>
    internal float RoofAlphaAt(int tileX, int tileY, Vector2 playerWorld) =>
        _tileToRoom.TryGetValue((tileX, tileY), out int room)
            ? this.BuildingAlpha(_buildingOf[room], playerWorld, this.PlayerBuilding(playerWorld))
            : 1f;

    /// <summary>The roof opacity for a player outside a building at a distance (tiles) from its walls.</summary>
    /// <param name="inside">Whether the player stands in a room of the building.</param>
    /// <param name="distanceTiles">Distance from the player to the building's outline, in tiles.</param>
    /// <returns>0 inside; <see cref="NearAlpha"/> at the walls rising linearly to 1 at <see cref="FadeStartTiles"/>.</returns>
    internal static float FadeFor(bool inside, float distanceTiles) =>
        inside ? 0f : NearAlpha + ((1f - NearAlpha) * Math.Clamp(distanceTiles / FadeStartTiles, 0f, 1f));

    /// <summary>
    /// Adds the night lights of the rooms in view (ADR-041): warm light spilling from each door, light from the lit
    /// windows (at most <see cref="FacadeRenderer.MaxLightsPerHouse"/> a house), or a soft glow over the room where no
    /// window can carry it (by day, in the cut-away house, on a house without windows), and the hearth or forge fire at
    /// its stove. Uses the rooms of the last <see cref="Refresh"/>.
    /// </summary>
    /// <param name="lights">Light list the frame collects into.</param>
    /// <param name="minX">View left edge.</param>
    /// <param name="minY">View top edge.</param>
    /// <param name="maxX">View right edge.</param>
    /// <param name="maxY">View bottom edge.</param>
    /// <param name="time">Animation time in seconds (fire flicker).</param>
    /// <param name="night">Night strength, 0..1.</param>
    public void CollectLights(List<PointLight> lights, float minX, float minY, float maxX, float maxY, float time, float night)
    {
        ArgumentNullException.ThrowIfNull(lights);
        ColorRgba warm = new(255, 186, 104);
        ColorRgba fire = new(255, 140, 60);
        _lightsUsed.Clear();
        for (int i = 0; i < _buildings.Count; i++)
        {
            _lightsUsed.Add(0);
        }

        for (int i = 0; i < _rooms.Count; i++)
        {
            RoofRoom room = _rooms[i];
            float rx0 = room.MinX * _tileSize;
            float ry0 = room.MinY * _tileSize;
            float rx1 = (room.MaxX + 1) * _tileSize;
            float ry1 = (room.MaxY + 1) * _tileSize;
            const float LightCullMargin = 160f; // a room just off screen still lights its edge
            if (rx1 + LightCullMargin < minX || rx0 - LightCullMargin > maxX || ry1 + LightCullMargin < minY || ry0 - LightCullMargin > maxY)
            {
                continue;
            }

            Vector2 centre = new((rx0 + rx1) * 0.5f, (ry0 + ry1) * 0.5f);
            float span = MathF.Max(rx1 - rx0, ry1 - ry0);
            int building = _buildingOf[i];
            int atWindows = night > FacadeRenderer.LitAt && building != _cutAway
                ? _facade.AddLights(lights, i, FacadeRenderer.MaxLightsPerHouse - _lightsUsed[building])
                : 0;
            _lightsUsed[building] += atWindows;
            if (atWindows == 0)
            {
                lights.Add(new PointLight(centre, span * 0.75f, warm, 0.3f));
            }

            if (room.DoorX != int.MinValue)
            {
                Vector2 door = new((room.DoorX + 0.5f) * _tileSize, (room.DoorY + 0.5f) * _tileSize);
                lights.Add(new PointLight(door + (Vector2.Normalize(door - centre + new Vector2(0f, 0.01f)) * _tileSize * 0.8f), 72f, warm, 0.75f));
            }

            if (room.StoveX != int.MinValue)
            {
                Vector2 stove = new((room.StoveX + 0.5f) * _tileSize, (room.StoveY + 0.5f) * _tileSize);
                float flicker = 0.82f + (0.12f * MathF.Sin((time * 9f) + stove.X)) + (0.06f * MathF.Sin((time * 23f) + stove.Y));
                bool forge = room.Emblem == RoofEmblem.Anvil;
                lights.Add(new PointLight(stove, forge ? 130f : 84f, forge ? fire : warm, (forge ? 0.95f : 0.7f) * flicker));
            }
        }
    }

    private void LayOutFronts(BuildingGrid grid)
    {
        _layout.Clear();
        _surface.Clear();
        _roomsInBuilding.Clear();
        _tilesInBuilding.Clear();
        for (int i = 0; i < _buildings.Count; i++)
        {
            _roomsInBuilding.Add(0);
            _tilesInBuilding.Add(0);
        }

        for (int i = 0; i < _rooms.Count; i++)
        {
            RoofRoom room = _rooms[i];
            _roomsInBuilding[_buildingOf[i]]++;
            _tilesInBuilding[_buildingOf[i]] += room.TileCount;
            _layout.AddRoom(grid, in room, CollectionsMarshal.AsSpan(_roomTiles).Slice(room.TileStart, room.TileCount), _tileToRoom);
        }

        // Every front first: an irregular roof must leave a neighbour's front open too.
        for (int i = 0; i < _rooms.Count; i++)
        {
            RoofRoom room = _rooms[i];
            _surface.AddRoom(grid, in room, CollectionsMarshal.AsSpan(_roomTiles).Slice(room.TileStart, room.TileCount), _layout.AllSpans);
        }
    }

    // The rooms of one house share its quad budget: half of it evenly, so a closet keeps the rows of its roof, and half
    // by floor, so a hall beside closets keeps its own.
    private int QuadShare(int room)
    {
        int building = _buildingOf[room];
        int rooms = _roomsInBuilding[building];
        int evenly = MaxQuadsPerHouse / (2 * rooms);
        return evenly + ((MaxQuadsPerHouse - (evenly * rooms)) * _rooms[room].TileCount / _tilesInBuilding[building]);
    }

    private int PlayerBuilding(Vector2 playerWorld) => this.PlayerBuilding(grid: null, playerWorld);

    private int PlayerBuilding(BuildingGrid? grid, Vector2 playerWorld) =>
        this.TryResolvePlayerRoom(grid, playerWorld, out int room) ? _buildingOf[room] : -1;

    private bool TryResolvePlayerRoom(BuildingGrid? grid, Vector2 playerWorld, out int roomIndex)
    {
        int ptx = (int)MathF.Floor(playerWorld.X / _tileSize);
        int pty = (int)MathF.Floor(playerWorld.Y / _tileSize);
        if (_tileToRoom.TryGetValue((ptx, pty), out roomIndex))
        {
            return true;
        }

        if (grid is not null)
        {
            for (int i = 0; i < s_cardinal.Length; i++)
            {
                int nx = ptx + s_cardinal[i].X;
                int ny = pty + s_cardinal[i].Y;
                if (_floorTiles.Contains((nx, ny)) ||
                    !_tileToRoom.TryGetValue((nx, ny), out int adjRoom) ||
                    !grid.TryGetStructure(nx, ny, out StructureTile doorSt) ||
                    doorSt.IsDestroyed ||
                    doorSt.Category != StructureCategory.Door ||
                    doorSt.DoorState == DoorState.Closed)
                {
                    continue;
                }

                float dx0 = nx * _tileSize;
                float dy0 = ny * _tileSize;
                float dx1 = (nx + 1) * _tileSize;
                float dy1 = (ny + 1) * _tileSize;
                bool aligned = s_cardinal[i].X != 0
                    ? playerWorld.Y >= dy0 + 3f && playerWorld.Y <= dy1 - 3f
                    : playerWorld.X >= dx0 + 3f && playerWorld.X <= dx1 - 3f;
                if (!aligned)
                {
                    continue;
                }

                float distToDoor = s_cardinal[i].X != 0
                    ? MathF.Max(MathF.Max(dx0 - playerWorld.X, playerWorld.X - dx1), 0f)
                    : MathF.Max(MathF.Max(dy0 - playerWorld.Y, playerWorld.Y - dy1), 0f);
                if (distToDoor <= OpenDoorEntryThresholdPx)
                {
                    roomIndex = adjRoom;
                    return true;
                }
            }
        }

        roomIndex = -1;
        return false;
    }

    private float BuildingAlpha(int building, Vector2 playerWorld, int playerBuilding)
    {
        (int minX, int minY, int maxX, int maxY) = _buildings[building];
        float px = playerWorld.X / _tileSize;
        float py = playerWorld.Y / _tileSize;
        float dx = MathF.Max(MathF.Max(minX - px, px - (maxX + 1)), 0f);
        float dy = MathF.Max(MathF.Max(minY - py, py - (maxY + 1)), 0f);
        return FadeFor(building == playerBuilding, MathF.Sqrt((dx * dx) + (dy * dy)));
    }

    internal enum RoofStyle : byte
    {
        Shingle,
        Thatch,
        Slate,
        FlatClay,
        Metal,
    }

    internal enum RoofEmblem : byte
    {
        None,
        Anvil,
        Goods,
    }

    internal readonly record struct RoofRoom(
        int MinX,
        int MinY,
        int MaxX,
        int MaxY,
        int TileStart,
        int TileCount,
        RoofStyle Style,
        RoofEmblem Emblem,
        bool IsRectangular,
        int StoveX,
        int StoveY,
        int DoorX,
        int DoorY);
}
