// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Physics.Obstacles;

namespace Carbon.AI.Steering;

/// <summary>
/// The ground one collider can stand on. The default value refuses nowhere: walls are then all that closes a way.
/// </summary>
/// <param name="Physics">The world's surface, or <see langword="null"/> where there is none.</param>
/// <param name="TerrainMask">The collider's mask; a mask of everything asks nothing of the ground.</param>
public readonly record struct PassableGround(IWorldPhysics2D? Physics, uint TerrainMask)
{
    /// <summary>Whether the collider can stand at <paramref name="position"/>.</summary>
    public bool Allows(Vector2 position) =>
        this.Physics is null || this.TerrainMask == uint.MaxValue || this.Physics.GetMoveSpeedMultiplier(position, this.TerrainMask) > 0f;
}
