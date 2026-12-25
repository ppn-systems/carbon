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
    /// <summary>Gets whether the body can push and give way: it has a shape and is no trigger.</summary>
    public bool IsSolid => this.Kind != ColliderKind.None && !this.IsTrigger;

    /// <summary>Gets whether nothing is solid to the body: its mask holds no layer and no terrain (ADR-078).</summary>
    public bool IsNoClip => this.Mask == 0U;

    /// <summary>Gets whether world geometry stops the body.</summary>
    public bool BlocksOnWorld => this.IsSolid && !this.IsNoClip;

    /// <summary>
    /// Creates a circular collider component.
    /// </summary>
    /// <param name="radius">Circle radius.</param>
    /// <param name="isTrigger">Whether trigger-only.</param>
    /// <returns>A new <see cref="Collider2D"/> component.</returns>
    public static Collider2D CreateCircle(float radius, bool isTrigger = false) =>
        new(ColliderKind.Circle, Radius: radius, IsTrigger: isTrigger);
}
