// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Building;
using Carbon.Physics.Separation;

namespace Carbon.Maps.Streaming;

/// <summary>Stops a body at what was built: walls, closed doors, pillars and furniture.</summary>
internal sealed class BuildingCollision
{
    private readonly BuildingGrid _buildings;
    private readonly float _tileSize;

    public BuildingCollision(BuildingGrid buildings, float tileSize)
    {
        _buildings = buildings;
        _tileSize = tileSize;
    }

    /// <summary>Pushes a circle out of the solid structures around it.</summary>
    /// <param name="position">The circle's centre, moved in place.</param>
    /// <param name="radius">The circle's radius.</param>
    /// <param name="pushNormal">The direction out of the structures, of length one, or zero.</param>
    public bool Push(ref Vector2 position, float radius, out Vector2 pushNormal)
    {
        pushNormal = Vector2.Zero;
        if (_buildings.StructureCount == 0)
        {
            return false;
        }

        bool collided = false;
        int minTx = (int)MathF.Floor((position.X - radius) / _tileSize);
        int maxTx = (int)MathF.Floor((position.X + radius) / _tileSize);
        int minTy = (int)MathF.Floor((position.Y - radius) / _tileSize);
        int maxTy = (int)MathF.Floor((position.Y + radius) / _tileSize);

        for (int ty = minTy; ty <= maxTy; ty++)
        {
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                if (!_buildings.IsSolidAt(tx, ty))
                {
                    continue;
                }

                float minX = tx * _tileSize;
                float minY = ty * _tileSize;
                float maxX = minX + _tileSize;
                float maxY = minY + _tileSize;
                Vector2 nearest = new(Math.Clamp(position.X, minX, maxX), Math.Clamp(position.Y, minY, maxY));
                if (CirclePush.IsCentred(position, radius, nearest))
                {
                    LeaveByNearestFace(ref position, radius, new Vector2(minX, minY), new Vector2(maxX, maxY), ref pushNormal);
                    collided = true;
                }
                else
                {
                    collided |= CirclePush.Away(ref position, radius, nearest, default, ref pushNormal);
                }
            }
        }

        if (collided && pushNormal.LengthSquared() > 0.0001f)
        {
            pushNormal = Vector2.Normalize(pushNormal);
        }

        return collided;
    }

    // A centre inside a tile leaves by the nearest face, so a door that shuts never shoves anybody inward.
    private static void LeaveByNearestFace(ref Vector2 position, float radius, Vector2 min, Vector2 max, ref Vector2 pushNormal)
    {
        float left = position.X - min.X;
        float right = max.X - position.X;
        float top = position.Y - min.Y;
        float bottom = max.Y - position.Y;
        float nearest = MathF.Min(MathF.Min(left, right), MathF.Min(top, bottom));
        if (nearest == left)
        {
            position.X = min.X - radius;
            pushNormal += new Vector2(-1f, 0f);
        }
        else if (nearest == right)
        {
            position.X = max.X + radius;
            pushNormal += new Vector2(1f, 0f);
        }
        else if (nearest == top)
        {
            position.Y = min.Y - radius;
            pushNormal += new Vector2(0f, -1f);
        }
        else
        {
            position.Y = max.Y + radius;
            pushNormal += new Vector2(0f, 1f);
        }
    }
}
