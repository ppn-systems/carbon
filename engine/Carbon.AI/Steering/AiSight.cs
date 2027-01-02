// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Physics.Raycast;
using Carbon.Simulation.World;

namespace Carbon.AI.Steering;

/// <summary>What an actor sees from where it stands (ADR-144). Who walks asks <see cref="WayClearance"/>.</summary>
public static class AiSight
{
    /// <summary>Returns whether the line between the two points is clear.</summary>
    public static bool HasLineOfSight(WorldSimulation world, Vector2 from, Vector2 to)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.WorldPhysics is not { } physics || LineOfSight.IsClear(physics, from, to);
    }
}
