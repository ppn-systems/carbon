// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Needs;

/// <summary>What the room around an eater adds to a meal: a kitchen restores more. Call under the world lock.</summary>
internal sealed class KitchenBonus(ChunkWorld2D chunkWorld, WorldSimulation simulation, float tileSize)
{
    private const float KitchenRestoreScale = 1.15f;

    public float ScaleFor(Entity eater)
    {
        if (!simulation.Entities.HasTransform(eater))
        {
            return 1f;
        }

        Vector2 pos = simulation.Entities.GetTransform(eater).Position;
        int tx = (int)MathF.Floor(pos.X / tileSize);
        int ty = (int)MathF.Floor(pos.Y / tileSize);
        return RoomRoleClassifier.Classify(chunkWorld.Buildings, tx, ty).Role == RoomRole.Kitchen ? KitchenRestoreScale : 1f;
    }
}
