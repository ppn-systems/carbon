// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Physics.Shapes;
using Carbon.Simulation.World;

namespace Carbon.AI.Steering;

/// <summary>
/// The search for a way that is open, so that actors slide along walls instead of freezing against them. No
/// trigonometry: rotations use fixed constants so results are bit-identical across runs.
/// </summary>
public static class OpenDirection
{
    /// <summary>How far ahead a fleeing or wedged actor probes for a free way.</summary>
    internal const float ProbeDistance = 28f;

    // How far along a probe the ground is asked.
    private const float GroundDistance = 12f;
    private const float Cos45 = 0.70710678f;

    /// <summary>
    /// Finds a direction close to <paramref name="preferred"/> whose path of <paramref name="probeDistance"/> is free of
    /// static obstacles, testing the preferred direction, then 45 and 90 degree rotations (the <paramref name="sideSign"/>
    /// side first).
    /// </summary>
    /// <param name="world">World simulation.</param>
    /// <param name="pos">Actor position.</param>
    /// <param name="preferred">Normalized preferred direction.</param>
    /// <param name="probeDistance">Probe length in world units.</param>
    /// <param name="sideSign">Which side to try first (positive = counter-clockwise).</param>
    /// <param name="ground">Ground that also closes a way; the default asks about walls only.</param>
    /// <param name="direction">The first free normalized direction.</param>
    /// <returns><see langword="true"/> when a free direction exists.</returns>
    public static bool TryFind(
        WorldSimulation world,
        Vector2 pos,
        Vector2 preferred,
        float probeDistance,
        float sideSign,
        PassableGround ground,
        out Vector2 direction)
    {
        ArgumentNullException.ThrowIfNull(world);

        direction = Vector2.Zero;
        if (preferred == Vector2.Zero)
        {
            return false;
        }

        float s = sideSign >= 0f ? 1f : -1f;
        Vector2 perp = new(-preferred.Y * s, preferred.X * s);
        Vector2 diag = (preferred * Cos45) + (perp * Cos45);
        Vector2 diagOther = (preferred * Cos45) - (perp * Cos45);

        return Probe(world, pos, preferred, probeDistance, ground, ref direction) ||
            Probe(world, pos, diag, probeDistance, ground, ref direction) ||
            Probe(world, pos, diagOther, probeDistance, ground, ref direction) ||
            Probe(world, pos, perp, probeDistance, ground, ref direction) ||
            Probe(world, pos, -perp, probeDistance, ground, ref direction);
    }

    private static bool Probe(WorldSimulation world, Vector2 pos, Vector2 dir, float distance, PassableGround ground, ref Vector2 result)
    {
        if (world.Raycast(new Ray2D(pos, dir, distance), out _) || !ground.Allows(pos + (dir * GroundDistance)))
        {
            return false;
        }

        result = dir;
        return true;
    }
}
