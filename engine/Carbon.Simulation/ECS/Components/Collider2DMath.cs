// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Runtime.CompilerServices;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;

namespace Carbon.Simulation.ECS.Components;

/// <summary>
/// The questions about <see cref="Collider2D"/> components that take an argument, and their geometry.
/// </summary>
public static class Collider2DMath
{
    /// <summary>
    /// Computes the axis-aligned world-space bounding box enclosing <paramref name="collider"/> at <paramref name="worldPosition"/>.
    /// </summary>
    /// <param name="collider">The collider component.</param>
    /// <param name="worldPosition">Entity world position.</param>
    /// <returns>World-space <see cref="Aabb2D"/> bounds.</returns>
    public static Aabb2D GetWorldAabb(in Collider2D collider, Vector2 worldPosition) =>
        collider.Kind == ColliderKind.Circle
            ? Aabb2D.FromCenterSize(worldPosition, new Vector2(collider.Radius * 2f, collider.Radius * 2f))
            : collider.Box.Offset(worldPosition);

    /// <summary>Gets whether two bodies push each other apart: both solid, and each one's mask holds the other's layer.</summary>
    public static bool Collide(in Collider2D first, in Collider2D second) =>
        first.IsSolid && second.IsSolid && (first.Mask & second.Layer) != 0U && (second.Mask & first.Layer) != 0U;

    /// <summary>Gets whether a query for the layers of <paramref name="layerMask"/> finds the body.</summary>
    /// <param name="collider">The collider component.</param>
    /// <param name="layerMask">The layers asked for.</param>
    /// <param name="includeTriggers">Whether triggers are asked for too.</param>
    public static bool IsSeenBy(in Collider2D collider, uint layerMask, bool includeTriggers) =>
        collider.Kind != ColliderKind.None && (includeTriggers || !collider.IsTrigger) && (collider.Layer & layerMask) != 0U;

    /// <summary>Moves a body out of world geometry by its shape: a circle as its terrain mask sees it, a box by its extent.</summary>
    /// <param name="collider">The collider component.</param>
    /// <param name="worldPhysics">The world geometry.</param>
    /// <param name="position">The body's position, moved in place.</param>
    /// <param name="pushNormal">The direction it was pushed, or zero.</param>
    /// <returns><see langword="true"/> if it was pushed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool ResolveAgainst(in Collider2D collider, IWorldPhysics2D worldPhysics, ref Vector2 position, out Vector2 pushNormal)
    {
        if (collider.Kind == ColliderKind.Circle)
        {
            return worldPhysics.ResolveCircleCollision(ref position, collider.Radius, collider.Mask, out pushNormal);
        }

        Aabb2D box = collider.Box;
        return worldPhysics.ResolveAabbCollision(ref position, in box, out pushNormal);
    }
}
