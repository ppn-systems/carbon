// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Physics.Shapes;

namespace Carbon.Simulation.ECS.Components;

/// <summary>
/// Pure geometry helpers operating on <see cref="Collider2D"/> components.
/// </summary>
public static class Collider2DMath
{
    /// <summary>
    /// Computes the axis-aligned world-space bounding box enclosing <paramref name="collider"/> at <paramref name="worldPosition"/>.
    /// </summary>
    /// <param name="collider">The collider component.</param>
    /// <param name="worldPosition">Entity world position.</param>
    /// <returns>World-space <see cref="AABB2D"/> bounds.</returns>
    public static AABB2D GetWorldAabb(in Collider2D collider, Vector2 worldPosition) =>
        collider.Kind == ColliderKind.Circle
            ? AABB2D.FromCenterSize(worldPosition, new Vector2(collider.Radius * 2f, collider.Radius * 2f))
            : collider.Box.Offset(worldPosition);
}
