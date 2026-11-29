// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Physics.Shapes;

namespace Carbon.Simulation.ECS.Components;

/// <summary>
/// Represents physical collision bounds and collision filtering properties for an entity.
/// Unmanaged struct component.
/// </summary>
/// <param name="Kind">The collider primitive shape.</param>
/// <param name="Radius">Radius when Kind is Circle.</param>
/// <param name="Box">Bounding box dimensions when Kind is AABB.</param>
/// <param name="IsTrigger">Whether collision triggers events without physical displacement resolution.</param>
/// <param name="Layer">Collision layer bitmask.</param>
/// <param name="Mask">Collision target mask bitmask.</param>
public readonly record struct Collider2D(
    ColliderKind Kind,
    float Radius = 0f,
    Aabb2D Box = default,
    bool IsTrigger = false,
    uint Layer = 1,
    uint Mask = uint.MaxValue)
{
    /// <summary>
    /// Creates a circular collider component.
    /// </summary>
    /// <param name="radius">Circle radius.</param>
    /// <param name="isTrigger">Whether trigger-only.</param>
    /// <returns>A new <see cref="Collider2D"/> component.</returns>
    public static Collider2D CreateCircle(float radius, bool isTrigger = false) =>
        new(ColliderKind.Circle, Radius: radius, IsTrigger: isTrigger);

    /// <summary>
    /// Creates an AABB collider component.
    /// </summary>
    /// <param name="box">AABB bounds.</param>
    /// <param name="isTrigger">Whether trigger-only.</param>
    /// <returns>A new <see cref="Collider2D"/> component.</returns>
    public static Collider2D CreateAabb(in Aabb2D box, bool isTrigger = false) =>
        new(ColliderKind.Aabb, Box: box, IsTrigger: isTrigger);
}
