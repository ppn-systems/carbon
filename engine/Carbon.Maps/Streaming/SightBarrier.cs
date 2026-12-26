// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Physics.Shapes;

namespace Carbon.Maps.Streaming;

/// <summary>
/// What hides (ADR-144): rock and the void, a building, a solid prop and a step in height. Water never does, nor the
/// ground under a deck, and beside a deck a step counts as little as it does for the movement. The tiles a ray starts
/// and ends on stand as high as the surface under those two points, so a corner cut from a ledge is low ground and sight
/// is the same from either side.
/// </summary>
internal readonly struct SightBarrier : IRayBarrier
{
    private readonly RayTerrain _terrain;
    private readonly (int X, int Y) _start;
    private readonly (int X, int Y) _end;
    private readonly byte _startHeight;
    private readonly byte _endHeight;

    public SightBarrier(RayTerrain terrain, in Ray2D ray)
    {
        _terrain = terrain;
        Vector2 end = float.IsFinite(ray.MaxDistance) ? ray.GetPoint(MathF.Max(0f, ray.MaxDistance)) : ray.Origin;
        _start = TileAt(ray.Origin, terrain.Ground.TileSize);
        _end = TileAt(end, terrain.Ground.TileSize);
        _startHeight = terrain.Surface.HeightLevelAt(ray.Origin);
        _endHeight = terrain.Surface.HeightLevelAt(end);
    }

    public bool Closes(int fromX, int fromY, int x, int y)
    {
        if (_terrain.Buildings.IsSolidAt(x, y))
        {
            return true;
        }

        bool deck = _terrain.Buildings.Bridges.IsBridgeAt(x, y);
        MapTile tile = _terrain.Ground.PeekTile(x, y);
        if (!deck && tile.IsRock)
        {
            return true;
        }

        if (x == fromX && y == fromY)
        {
            // Both ends on one tile with a cut corner: the slant between them is a step like any other.
            return (x, y) == _start && (x, y) == _end && _startHeight != _endHeight && !deck;
        }

        return _terrain.Props.HasSolidPropAt(x, y) ||
            (this.HeightOf(x, y, tile.HeightLevel) != this.HeightOf(fromX, fromY, _terrain.Ground.PeekTile(fromX, fromY).HeightLevel) &&
                !DeckRule.CrossesADeck(_terrain.Buildings.Bridges, fromX, fromY, x, y));
    }

    private static (int X, int Y) TileAt(Vector2 point, float tileSize) =>
        ((int)MathF.Floor(point.X / tileSize), (int)MathF.Floor(point.Y / tileSize));

    private byte HeightOf(int x, int y, byte tileHeight) =>
        (x, y) == _start ? _startHeight : (x, y) == _end ? _endHeight : tileHeight;
}
