// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;

namespace Carbon.Combat.Attacks;

/// <summary>Where an aim lands on the ground: a dash carries a body there, a ground cast opens there. Allocation-free.</summary>
public static class AimLanding
{
    /// <summary>
    /// Where a dash along <paramref name="aimDir"/> of up to <paramref name="distance"/> lands: short of whatever stops a
    /// body with <paramref name="terrainMask"/> on the way.
    /// </summary>
    public static Vector2 Dash(IWorldPhysics2D physics, Vector2 from, Vector2 aimDir, float distance, uint terrainMask)
    {
        ArgumentNullException.ThrowIfNull(physics);

        if (distance <= 1f || aimDir.LengthSquared() <= 1e-4f)
        {
            return from;
        }

        Vector2 dir = Vector2.Normalize(aimDir);
        Ray2D ray = new(from, dir, distance + 10f);
        if (physics.RaycastWay(in ray, terrainMask, out RaycastHit2D hit))
        {
            float safeDist = MathF.Max(0f, hit.Distance - 12f);
            return from + (dir * MathF.Min(distance, safeDist));
        }

        return from + (dir * distance);
    }

    /// <summary>Clamps a targeted ground-cast center along <paramref name="aimDir"/> so it cannot land beyond what hides it from the caster.</summary>
    public static Vector2 GroundPoint(IWorldPhysics2D physics, Vector2 from, Vector2 aimDir, float distance)
    {
        ArgumentNullException.ThrowIfNull(physics);

        if (distance <= 1f || aimDir.LengthSquared() <= 1e-4f)
        {
            return from;
        }

        Vector2 dir = Vector2.Normalize(aimDir);
        Ray2D ray = new(from, dir, distance);
        if (physics.RaycastSight(in ray, out RaycastHit2D hit))
        {
            float safeDist = MathF.Max(0f, hit.Distance - 6f);
            return from + (dir * MathF.Min(distance, safeDist));
        }

        return from + (dir * distance);
    }
}
