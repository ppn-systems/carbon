// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Maps.Streaming;

/// <summary>
/// The steps in height along a line, for what looks and for what reaches (ADR-144, ADR-174): the tiles the line starts
/// and ends on stand as high as the surface under those two points, so a corner cut from a ledge is low ground, and
/// beside a deck a step counts as little as it does for the movement.
/// </summary>
internal readonly struct RayLevels
{
    private readonly RayTerrain _terrain;
    private readonly (int X, int Y) _start;
    private readonly (int X, int Y) _end;
    private readonly byte _startHeight;
    private readonly byte _endHeight;
    private readonly int _jumped;

    /// <param name="terrain">What is read.</param>
    /// <param name="from">Where the line starts.</param>
    /// <param name="to">The point whose level the line ends on.</param>
    /// <param name="jumped">How many levels a step may span and still not count.</param>
    public RayLevels(RayTerrain terrain, Vector2 from, Vector2 to, int jumped = 0)
    {
        _jumped = jumped;
        _terrain = terrain;
        _start = TileAt(from, terrain.Ground.TileSize);
        _end = TileAt(to, terrain.Ground.TileSize);
        _startHeight = terrain.Surface.HeightLevelAt(from);
        _endHeight = terrain.Surface.HeightLevelAt(to);
    }

    /// <summary>Gets whether the line starts and ends on this tile on two levels: the slant of its cut corner.</summary>
    public bool Slants(int x, int y) => (x, y) == _start && (x, y) == _end && _startHeight != _endHeight;

    /// <summary>Gets whether a step in height lies between two tiles next to each other.</summary>
    public bool Steps(int fromX, int fromY, int x, int y) =>
        Math.Abs(this.HeightOf(x, y) - this.HeightOf(fromX, fromY)) > _jumped && !DeckRule.CrossesADeck(_terrain.Decks, fromX, fromY, x, y);

    private static (int X, int Y) TileAt(Vector2 point, float tileSize) =>
        ((int)MathF.Floor(point.X / tileSize), (int)MathF.Floor(point.Y / tileSize));

    private byte HeightOf(int x, int y) =>
        (x, y) == _start ? _startHeight : (x, y) == _end ? _endHeight : _terrain.Ground.PeekTile(x, y).HeightLevel;
}
