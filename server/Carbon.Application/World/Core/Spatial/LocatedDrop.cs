// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Economy.Loot;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Core.Spatial;

/// <summary>A stack on the ground with the entity that stands for it and where that is.</summary>
internal readonly record struct LocatedDrop(ulong NetworkId, Entity Entity, GroundDrop Drop, Vector2 Position)
{
    /// <summary>Gets the squared distance from <paramref name="point"/>.</summary>
    public float DistanceSq(Vector2 point) => Vector2.DistanceSquared(point, this.Position);
}
