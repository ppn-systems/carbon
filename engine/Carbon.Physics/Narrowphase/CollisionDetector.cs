// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Physics.Contacts;
using Carbon.Physics.Shapes;

namespace Carbon.Physics.Narrowphase;

/// <summary>
/// High-performance narrowphase geometric collision detection algorithms.
/// Zero heap allocation.
/// </summary>
public static class CollisionDetector
{
    /// <summary>
    /// Tests collision between two 2D circles.
    /// </summary>
    /// <param name="a">First circle.</param>
    /// <param name="b">Second circle.</param>
    /// <param name="contact">Output contact information.</param>
    /// <returns><see langword="true"/> if colliding; otherwise, <see langword="false"/>.</returns>
    public static bool TestCircleCircle(in Circle2D a, in Circle2D b, out CollisionContact contact)
    {
        Vector2 delta = b.Center - a.Center;
        float distSq = delta.LengthSquared();
        float radiusSum = a.Radius + b.Radius;

        if (distSq > radiusSum * radiusSum)
        {
            contact = CollisionContact.None;
            return false;
        }

        float dist = MathF.Sqrt(distSq);
        Vector2 normal = dist > 0.0001f ? delta / dist : Vector2.UnitX;
        float depth = radiusSum - dist;

        contact = new CollisionContact(true, normal, depth);
        return true;
    }
}
