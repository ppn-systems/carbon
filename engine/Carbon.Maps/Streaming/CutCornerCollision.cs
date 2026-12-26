// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Physics.Separation;
using Carbon.Physics.Shapes;

namespace Carbon.Maps.Streaming;

/// <summary>Stops a body at the diagonal face of a cut corner: the raised triangle that is left of the tile.</summary>
internal sealed class CutCornerCollision
{
    private const float InvSqrt2 = 0.70710678f;

    private readonly float _tileSize;

    public CutCornerCollision(float tileSize) => _tileSize = tileSize;

    /// <summary>Pushes a circle out of what is left of a tile whose corner is cut.</summary>
    public bool Push(ref Vector2 position, float radius, int tx, int ty, ChamferSide side, ref Vector2 pushNormal)
    {
        float x = tx * _tileSize;
        float y = ty * _tileSize;
        float s = _tileSize;
        if (position.X + radius < x || position.X - radius > x + s ||
            position.Y + radius < y || position.Y - radius > y + s)
        {
            return false;
        }

        bool southwest = side == ChamferSide.Southwest;
        ReadOnlySpan<Vector2> corners =
        [
            new(x, y),
            new(x + s, y),
            southwest ? new Vector2(x + s, y + s) : new Vector2(x, y + s),
        ];
        Vector2 diagOrigin = southwest ? corners[0] : corners[1];
        Vector2 diagNormal = southwest ? new Vector2(-InvSqrt2, InvSqrt2) : new Vector2(InvSqrt2, InvSqrt2);

        // A centre behind the diagonal face leaves through it, however deep it is.
        float dDiag = Vector2.Dot(position - diagOrigin, diagNormal);
        bool inUpperBounds = southwest
            ? position.Y >= y && position.X <= x + s
            : position.Y >= y && position.X >= x;
        if (dDiag <= 0f && inUpperBounds)
        {
            position += diagNormal * (radius - dDiag);
            pushNormal += diagNormal;
            return true;
        }

        return CirclePush.Away(ref position, radius, Outline2D.Nearest(position, corners), diagNormal, ref pushNormal);
    }
}
