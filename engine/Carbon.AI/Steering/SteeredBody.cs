// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Simulation.ECS;

namespace Carbon.AI.Steering;

/// <summary>A body that looks for a way: where it stands and what terrain it may enter.</summary>
/// <param name="Position">Where it stands.</param>
/// <param name="TerrainMask">Its collider's mask; see <see cref="Carbon.Physics.Obstacles.TerrainMask"/>.</param>
public readonly record struct SteeredBody(Vector2 Position, uint TerrainMask)
{
    /// <summary>
    /// Gets how far ahead the ground must take the body for a way to be open. Zero, the default, asks only what stops it:
    /// walls for a walker, everything but its own water for a swimmer.
    /// </summary>
    public float GroundReach { get; init; }

    /// <summary>The body of <paramref name="entity"/> as it stands at <paramref name="position"/>.</summary>
    public static SteeredBody Of(EntityRegistry entities, Entity entity, Vector2 position)
    {
        ArgumentNullException.ThrowIfNull(entities);

        return new SteeredBody(position, entities.HasCollider(entity) ? entities.GetCollider(entity).Mask : uint.MaxValue);
    }
}
