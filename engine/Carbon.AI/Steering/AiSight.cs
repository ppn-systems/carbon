// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Systems;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Simulation.World;

namespace Carbon.AI.Steering;

/// <summary>
/// What an actor sees from where it stands, and whether its body has a way there (ADR-144). Who strikes needs the first,
/// who walks the second.
/// </summary>
internal static class AiSight
{
    public static bool HasLineOfSight(WorldSimulation world, Vector2 from, Vector2 to) =>
        world.WorldPhysics is not { } physics || LineOfSight.IsClear(physics, from, to);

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

    /// <summary>
    /// Gets whether nothing stops a body along <paramref name="way"/>. A way is planned on foot: a body that happens to be
    /// mid-jump as it looks does not take a step for open ground.
    /// </summary>
    public static bool IsOpen(WorldSimulation world, uint terrainMask, Ray2D way) =>
        world.WorldPhysics?.RaycastWay(in way, terrainMask | TerrainMask.Grounded, out _) != true;
}
