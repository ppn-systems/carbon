// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Primitives.Math;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Combat.Hitboxes;

/// <summary>
/// Zero-allocation geometric combat hitbox queries (melee cones, arcs) built atop <see cref="WorldSimulation"/>.
/// </summary>
public static class HitboxQuery
{
    /// <summary>The most entities one query looks at; a result buffer of this size holds all it can answer.</summary>
    public const int MaxResults = 256;

    /// <summary>
    /// Queries entities within a circular sector (arc/cone) oriented along <paramref name="forwardDir"/>.
    /// </summary>
    /// <param name="world">Target world simulation.</param>
    /// <param name="origin">Sector apex in world coordinates.</param>
    /// <param name="forwardDir">Forward facing vector (normalized internally).</param>
    /// <param name="radius">Maximum reach radius.</param>
    /// <param name="halfAngleRadians">Half-angle of the cone in radians (e.g. <c>Pi / 4</c> for a 90° cleave).</param>
    /// <param name="results">Caller-supplied span receiving matching entity handles.</param>
    /// <param name="count">Output number of entities written.</param>
    /// <param name="layerMask">Collider layer bitmask filter.</param>
    /// <param name="ignoreEntity">Optional entity handle to exclude (typically the attacker).</param>
    public static void QueryArc(
        WorldSimulation world,
        Vector2 origin,
        Vector2 forwardDir,
        float radius,
        float halfAngleRadians,
        Span<Entity> results,
        out int count,
        uint layerMask = uint.MaxValue,
        Entity ignoreEntity = default)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentOutOfRangeException.ThrowIfNegative(radius);

        count = 0;
        if (results.IsEmpty)
        {
            return;
        }

        float dirLenSq = forwardDir.LengthSquared();
        Vector2 forward = dirLenSq > 1e-6f ? Vector2.Normalize(forwardDir) : Vector2.UnitX;
        float minCos = DeterministicMath.Cos(Math.Clamp(halfAngleRadians, 0f, 3.14159265f));

        Span<Entity> candidates = stackalloc Entity[MaxResults];
        world.Overlaps.Circle(origin, radius, candidates, out int candidateCount, layerMask);

        for (int i = 0; i < candidateCount && count < results.Length; i++)
        {
            Entity candidate = candidates[i];
            if (candidate == ignoreEntity || !world.Entities.HasTransform(candidate))
            {
                continue;
            }

            Vector2 toTarget = world.Entities.GetTransform(candidate).Position - origin;
            float distSq = toTarget.LengthSquared();
            float targetRadius = world.Entities.HasCollider(candidate) ? world.Entities.GetCollider(candidate).Radius : 0f;
            if (distSq <= MathF.Max(1e-6f, (targetRadius + 2f) * (targetRadius + 2f)))
            {
                results[count++] = candidate;
                continue;
            }

            float dist = MathF.Sqrt(distSq);
            float dot = Vector2.Dot(toTarget / dist, forward);
            if (dot >= minCos)
            {
                results[count++] = candidate;
                continue;
            }

            // Expand the cone check by the target's collider angular radius so grazing hits connect.
            if (targetRadius > 0f && halfAngleRadians < MathF.PI)
            {
                float sinAngular = MathF.Min(1f, targetRadius / dist);
                float cosAngular = MathF.Sqrt(MathF.Max(0f, 1f - (sinAngular * sinAngular)));
                float sinHalf = MathF.Sqrt(MathF.Max(0f, 1f - (minCos * minCos)));
                float expandedMinCos = (minCos * cosAngular) - (sinHalf * sinAngular);
                if (dot >= expandedMinCos)
                {
                    results[count++] = candidate;
                }
            }
        }
    }
}
