// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Physics.Separation;

namespace Carbon.Maps.Streaming;

/// <summary>Stops a body at the trunks of natural props. Under a canopy it passes freely.</summary>
internal sealed class TrunkCollision
{
    private readonly ChunkStreamer _chunks;
    private readonly float _tileSize;

    public TrunkCollision(ChunkStreamer chunks, float tileSize)
    {
        _chunks = chunks;
        _tileSize = tileSize;
    }

    /// <summary>Pushes a circle out of the trunks around it.</summary>
    public bool Push(ref Vector2 position, float radius, ref Vector2 pushNormal)
    {
        bool collided = false;
        Vector2 reach = new(radius + NearbyTrunks.Margin);
        NearbyTrunks near = new(_chunks, _tileSize, position - reach, position + reach);
        while (near.TryNext(out ReadOnlySpan<PropCircle> trunks))
        {
            for (int i = 0; i < trunks.Length; i++)
            {
                PropCircle trunk = trunks[i];
                float minDist = trunk.Radius + radius;
                Vector2 diff = position - trunk.Center;
                if (MathF.Abs(diff.X) >= minDist || MathF.Abs(diff.Y) >= minDist)
                {
                    continue;
                }

                collided |= CirclePush.Away(ref position, minDist, trunk.Center, Vector2.UnitX, ref pushNormal);
            }
        }

        return collided;
    }
}
