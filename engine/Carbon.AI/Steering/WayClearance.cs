// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;
using Carbon.Simulation.World;

namespace Carbon.AI.Steering;

/// <summary>What closes a way for a body: what stops it when it moves (ADR-144).</summary>
internal static class WayClearance
{
    public static bool IsOpen(WorldSimulation world, in SteeredBody body, Vector2 direction, float distance)
    {
        if (!AiSight.IsOpen(world, body.TerrainMask, new Ray2D(body.Position, direction, distance)))
        {
            return false;
        }

        IWorldPhysics2D? physics = world.WorldPhysics;

        return body.GroundReach <= 0f || physics is null || body.TerrainMask == uint.MaxValue ||
            physics.GetMoveSpeedMultiplier(body.Position + (direction * body.GroundReach), body.TerrainMask) > 0f;
    }
}
