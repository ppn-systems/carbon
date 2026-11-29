// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Simulation.ECS.Components;

/// <summary>
/// Specifies the geometric primitive shape used for entity collision.
/// </summary>
public enum ColliderKind : byte
{
    /// <summary>
    /// No collision shape.
    /// </summary>
    None = 0,

    /// <summary>
    /// Circular boundary collider.
    /// </summary>
    Circle = 1,

    /// <summary>
    /// Axis-Aligned Bounding Box (AABB) collider.
    /// </summary>
    Aabb = 2
}
