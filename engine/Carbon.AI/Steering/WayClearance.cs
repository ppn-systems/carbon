// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Systems;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;
using Carbon.Simulation.World;

namespace Carbon.AI.Steering;

/// <summary>What closes a way for a body: what stops it when it moves (ADR-144).</summary>
internal static class WayClearance
{
    public static bool IsOpen(WorldSimulation world, in SteeredBody body, Vector2 direction, float distance)
    {
        if (!IsOpen(world, body.TerrainMask, new Ray2D(body.Position, direction, distance)))
        {
            return false;
        }

        IWorldPhysics2D? physics = world.WorldPhysics;

        return body.GroundReach <= 0f || physics is null || body.TerrainMask == uint.MaxValue ||
            physics.GetMoveSpeedMultiplier(body.Position + (direction * body.GroundReach), body.TerrainMask) > 0f;
    }

    /// <summary>Gets whether nothing stops a body with <paramref name="terrainMask"/> on the straight line between.</summary>
    public static bool HasStraightWay(WorldSimulation world, uint terrainMask, Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float dist = delta.Length();
        if (dist <= 1e-3f)
        {
            return true;
        }

        return IsOpen(world, terrainMask, new Ray2D(from, delta / dist, dist));
    }

    /// <summary>Gets whether the straight way is wide enough for the body: its middle and both shoulders.</summary>
    public static bool HasNavigationClearance(WorldSimulation world, in AiActorTerrain terrain, Vector2 from, Vector2 to, float entityRadius)
    {
        Vector2 delta = to - from;
        float dist = delta.Length();
        if (dist <= 1e-3f)
        {
            return true;
        }

        Vector2 dir = delta / dist;
        float shoulder = MathF.Min(MathF.Max(entityRadius * 0.85f, 3f), 9f);
        Vector2 perp = new(-dir.Y * shoulder, dir.X * shoulder);
        return IsOpen(world, terrain.Mask, new Ray2D(from, dir, dist)) &&
            IsOpen(world, terrain.Mask, new Ray2D(from + perp, dir, dist)) &&
            IsOpen(world, terrain.Mask, new Ray2D(from - perp, dir, dist));
    }

    // A way is planned on foot: a body that happens to be mid-jump as it looks does not take a step for open ground.
    private static bool IsOpen(WorldSimulation world, uint terrainMask, Ray2D way) =>
        world.WorldPhysics?.RaycastWay(in way, terrainMask | TerrainMask.Grounded, out _) != true;
}
