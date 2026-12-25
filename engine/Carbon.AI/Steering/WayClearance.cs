// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;
using Carbon.Simulation.World;

namespace Carbon.AI.Steering;

/// <summary>
/// What closes a way for a body. A walker is stopped by what stops the terrain ray. To that ray deep water is solid, so
/// a water creature asks the world's collision instead: land, water it does not live in, cliffs, props and structures
/// push its body back.
/// </summary>
internal static class WayClearance
{
    // A swimmer is tried at places no farther apart than this, which no obstacle slips between.
    private const float SampleSpacing = 8f;

    // A body resting against a shore is not stopped by it on its way along it.
    private const float Skin = 0.25f;

    public static bool IsOpen(WorldSimulation world, in SteeredBody body, Vector2 direction, float distance)
    {
        IWorldPhysics2D? physics = world.WorldPhysics;
        bool walled = TerrainMask.IsWaterBound(body.TerrainMask)
            ? physics is not null && IsPushedBack(physics, in body, direction, distance)
            : physics?.Raycast(new Ray2D(body.Position, direction, distance), out _) == true;
        if (walled)
        {
            return false;
        }

        return body.GroundReach <= 0f || physics is null || body.TerrainMask == uint.MaxValue ||
            physics.GetMoveSpeedMultiplier(body.Position + (direction * body.GroundReach), body.TerrainMask) > 0f;
    }

    private static bool IsPushedBack(IWorldPhysics2D physics, in SteeredBody body, Vector2 direction, float distance)
    {
        int steps = Math.Max(1, (int)MathF.Ceiling(distance / SampleSpacing));
        for (int step = 1; step <= steps; step++)
        {
            Vector2 at = body.Position + (direction * (distance * step / steps));
            if (physics.ResolveCircleCollision(ref at, body.Radius - Skin, body.TerrainMask, out _))
            {
                return true;
            }
        }

        return false;
    }
}
