// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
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
    private readonly RayLevels _levels;

    public SightBarrier(RayTerrain terrain, in Ray2D ray)
    {
        _terrain = terrain;
        Vector2 end = float.IsFinite(ray.MaxDistance) ? ray.GetPoint(MathF.Max(0f, ray.MaxDistance)) : ray.Origin;
        _levels = new RayLevels(terrain, ray.Origin, end);
    }

    public static bool PassesCorners => false;

    public bool Closes(int fromX, int fromY, int x, int y)
    {
        if (_terrain.Pieces.IsSolidAt(x, y))
        {
            return true;
        }

        bool deck = _terrain.Decks.IsBridgeAt(x, y);
        if (!deck && _terrain.Ground.PeekTile(x, y).IsRock)
        {
            return true;
        }

        if (x == fromX && y == fromY)
        {
            // Both ends on one tile with a cut corner: the slant between them is a step like any other.
            return _levels.Slants(x, y) && !deck;
        }

        return _terrain.Props.HasSolidPropAt(x, y) || _levels.Steps(fromX, fromY, x, y);
    }
}
