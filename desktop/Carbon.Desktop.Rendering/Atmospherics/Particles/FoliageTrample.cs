// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>
/// Low vegetation that bends away from anything walking through it: a player or monster pushes grass, bushes and reeds
/// sideways with a quadratic falloff over <c>radius</c> world units. Purely cosmetic; never affects simulation.
/// </summary>
public static class FoliageTrample
{
    /// <summary>World units from an actor's feet within which low vegetation starts to bend.</summary>
    public const float DefaultRadius = 18f;

    /// <summary>Largest horizontal bend in world units, reached when several actors crowd one plant.</summary>
    public const float DefaultMaxBend = 5f;

    /// <summary>
    /// Gets the signed horizontal bend for a plant at <paramref name="propPos"/>: positive pushes it east (away from an
    /// actor standing to its west), negative pushes it west. Each actor contributes <c>(1 - d / radius)^2</c>, weighted by
    /// the horizontal share of its offset, and the sum is clamped to ±<paramref name="maxBend"/>.
    /// </summary>
    /// <param name="propPos">The plant's world position (its base).</param>
    /// <param name="actorFeet">Actor ground positions; an empty span yields zero.</param>
    /// <param name="radius">Distance in world units beyond which an actor no longer bends the plant.</param>
    /// <param name="maxBend">Clamp for the returned bend in world units.</param>
    /// <returns>The horizontal bend in world units.</returns>
    public static float Bend(Vector2 propPos, ReadOnlySpan<Vector2> actorFeet, float radius = DefaultRadius, float maxBend = DefaultMaxBend)
    {
        if (radius <= 0f || maxBend <= 0f || actorFeet.IsEmpty)
        {
            return 0f;
        }

        float invRadius = 1f / radius;
        float radiusSq = radius * radius;
        float sum = 0f;
        for (int i = 0; i < actorFeet.Length; i++)
        {
            Vector2 offset = propPos - actorFeet[i];
            if (MathF.Abs(offset.X) >= radius || MathF.Abs(offset.Y) >= radius)
            {
                continue;
            }

            float distSq = offset.LengthSquared();
            if (distSq >= radiusSq || distSq <= 1e-8f)
            {
                continue;
            }

            float dist = MathF.Sqrt(distSq);
            float falloff = 1f - (dist * invRadius);
            float horizontalShare = offset.X / dist;
            sum += horizontalShare * falloff * falloff;
        }

        return Math.Clamp(sum * maxBend, -maxBend, maxBend);
    }

    /// <summary>
    /// Gets whether a prop type is low vegetation that bends (grass, bushes, dune grass). Trees, rocks, structures and
    /// everything else stay rigid.
    /// </summary>
    /// <param name="type">The prop type to test.</param>
    /// <returns><see langword="true"/> for trampleable low vegetation; otherwise <see langword="false"/>.</returns>
    public static bool IsTrampleable(MapPropKind type) =>
        type is MapPropKind.Bush or MapPropKind.DryBush or MapPropKind.DuneGrass;
}
