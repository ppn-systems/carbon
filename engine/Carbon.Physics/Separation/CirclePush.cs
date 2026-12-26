// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Carbon.Physics.Separation;

/// <summary>Pushes a circle out of a shape, away from the point of the shape nearest to its centre. Zero allocation.</summary>
public static class CirclePush
{
    // Under this squared distance the centre lies on or in the shape, and the way from the nearest point names no direction.
    private const float CentredSquared = 0.0001f;

    /// <summary>Gets whether a circle overlaps a shape so that its centre has no direction out of it.</summary>
    /// <param name="position">The circle's centre.</param>
    /// <param name="radius">The circle's radius.</param>
    /// <param name="nearest">The point of the shape nearest to the centre.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsCentred(Vector2 position, float radius, Vector2 nearest)
    {
        float distSq = (position - nearest).LengthSquared();
        return distSq < radius * radius && distSq <= CentredSquared;
    }

    /// <summary>Moves a circle that overlaps a shape until it only touches it.</summary>
    /// <param name="position">The circle's centre, moved in place.</param>
    /// <param name="radius">The circle's radius.</param>
    /// <param name="nearest">The point of the shape nearest to the centre.</param>
    /// <param name="centred">The direction for a centre on or in the shape.</param>
    /// <param name="pushNormal">The sum of the directions pushed, added to.</param>
    /// <returns><see langword="true"/> if the circle overlapped and was moved.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Away(ref Vector2 position, float radius, Vector2 nearest, Vector2 centred, ref Vector2 pushNormal)
    {
        Vector2 diff = position - nearest;
        float distSq = diff.LengthSquared();
        if (distSq >= radius * radius)
        {
            return false;
        }

        if (distSq > CentredSquared)
        {
            float dist = MathF.Sqrt(distSq);
            Vector2 normal = diff / dist;
            position += normal * (radius - dist);
            pushNormal += normal;
        }
        else
        {
            position += centred * radius;
            pushNormal += centred;
        }

        return true;
    }
}
