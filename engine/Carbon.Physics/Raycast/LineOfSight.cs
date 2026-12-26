// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;

namespace Carbon.Physics.Raycast;

/// <summary>Whether one point sees another (ADR-144): the one rule of who may strike, shoot, take or cast at what.</summary>
public static class LineOfSight
{
    // Whoever stands this near is seen, whatever a corner between says.
    private const float AlwaysSeen = 6f;

    // The ray ends short of what is looked at, so what stands against a wall is not hidden by it.
    private const float StopShort = 4f;

    /// <summary>Gets whether nothing hides <paramref name="to"/> from <paramref name="from"/>. Allocation-free.</summary>
    /// <param name="physics">The world looked through.</param>
    /// <param name="from">Where one looks from.</param>
    /// <param name="to">What one looks at.</param>
    public static bool IsClear(IWorldPhysics2D physics, Vector2 from, Vector2 to)
    {
        ArgumentNullException.ThrowIfNull(physics);

        Vector2 delta = to - from;
        float distance = delta.Length();
        if (distance <= AlwaysSeen)
        {
            return true;
        }

        Ray2D ray = new(from, delta / distance, distance - StopShort);
        return !physics.RaycastSight(in ray, out _);
    }
}
