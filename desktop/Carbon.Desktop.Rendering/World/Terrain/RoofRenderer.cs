// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// Draws roofs over enclosed rooms of the building grid, for village houses and player builds alike (ADR-025). Rooms are
/// found from their walls, cached until <see cref="BuildingGrid.Revision"/> changes, and roofed in the style of their
/// walls: timber shingles, swamp thatch, tundra slate under snow, or a flat desert roof with a parapet. Rooms that share a
/// wall form one building. Dynamic cutaway (ADR-027 revision 3): the whole roof of the building the local player
/// stands in is lifted off, and the roofs of buildings near the player fade with distance, so interiors show when you are
/// inside or next to them. Stoves get a chimney; a forge or a row of shelves gets a shop sign. Steady-state frames do not
/// allocate.
/// </summary>
internal sealed partial class RoofRenderer
{
    /// <summary>Largest interior (tiles) treated as a room; bigger enclosures are courtyards and stay open.</summary>
    public const int MaxRoomTiles = 120;

    /// <summary>UI: distance in tiles from a building's walls beyond which its roof is fully opaque.</summary>
    internal const float FadeStartTiles = 3.5f;

    /// <summary>UI: opacity of a roof seen from right outside its walls (porch, yard, doorstep).</summary>
    internal const float NearAlpha = 0.3f;

    private const int ScanMargin = 12;

    private static readonly (int X, int Y)[] s_cardinal = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private readonly float _tileSize;
    private readonly List<RoofRoom> _rooms = new(64);
    private readonly List<int> _buildingOf = new(64);
    private readonly List<(int MinX, int MinY, int MaxX, int MaxY)> _buildings = new(32);
    private readonly Queue<int> _roomQueue = new(16);
    private readonly List<(int X, int Y)> _roomTiles = new(1024);
    private readonly Dictionary<(int X, int Y), int> _tileToRoom = new(1024);
    private readonly Queue<(int X, int Y)> _queue = new(MaxRoomTiles * 2);
    private readonly HashSet<(int X, int Y)> _visited = new(MaxRoomTiles * 2);
    private readonly Vector2[] _poly = new Vector2[8];
    private int _cachedRevision = -1;
    private (int MinX, int MinY, int MaxX, int MaxY) _scanned;

    /// <summary>Initializes a new instance of the <see cref="RoofRenderer"/> class.</summary>
    /// <param name="tileSize">Tile edge in world pixels.</param>
    public RoofRenderer(float tileSize) => _tileSize = tileSize;

    /// <summary>Gets whether the tile (<paramref name="tx"/>, <paramref name="ty"/>) is under a detected roof.</summary>
    public bool IsRoofedTile(int tx, int ty) => _tileToRoom.ContainsKey((tx, ty));

    /// <summary>Gets the room (in world pixels) the position stands in, from the last refresh.</summary>
    public bool TryGetRoomAt(Vector2 worldPos, out RectangleF room)
    {
        int tx = (int)MathF.Floor(worldPos.X / _tileSize);
        int ty = (int)MathF.Floor(worldPos.Y / _tileSize);
        if (_tileToRoom.TryGetValue((tx, ty), out int index))
        {
            RoofRoom r = _rooms[index];
            room = new RectangleF(r.MinX * _tileSize, r.MinY * _tileSize, (r.MaxX - r.MinX + 1) * _tileSize, (r.MaxY - r.MinY + 1) * _tileSize);
            return true;
        }

        room = default;
        return false;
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
    public float RoofAlphaAt(int tileX, int tileY, Vector2 playerWorld) =>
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
    /// Adds the night lights of the rooms in view (ADR-041): warm light spilling from each door, a soft window glow
    /// over the room, and the hearth or forge fire at its stove. Uses the rooms of the last <see cref="Refresh"/>.
    /// </summary>
    /// <param name="lights">Light list the frame collects into.</param>
    /// <param name="minX">View left edge.</param>
    /// <param name="minY">View top edge.</param>
    /// <param name="maxX">View right edge.</param>
    /// <param name="maxY">View bottom edge.</param>
    /// <param name="time">Animation time in seconds (fire flicker).</param>
    public void CollectLights(List<PointLight> lights, float minX, float minY, float maxX, float maxY, float time)
    {
        ArgumentNullException.ThrowIfNull(lights);
        ColorRgba warm = new(255, 186, 104);
        ColorRgba fire = new(255, 140, 60);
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
            lights.Add(new PointLight(centre, span * 0.75f, warm, 0.3f));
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

    private int PlayerBuilding(Vector2 playerWorld)
    {
        int ptx = (int)MathF.Floor(playerWorld.X / _tileSize);
        int pty = (int)MathF.Floor(playerWorld.Y / _tileSize);
        return _tileToRoom.TryGetValue((ptx, pty), out int room) ? _buildingOf[room] : -1;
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

    private enum RoofStyle : byte
    {
        Shingle,
        Thatch,
        SnowSlate,
        FlatClay,
        Metal,
    }

    private enum RoofEmblem : byte
    {
        None,
        Anvil,
        Goods,
    }

    private readonly record struct RoofRoom(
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
