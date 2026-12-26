// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Physics.Shapes;

/// <summary>
/// Represents a 2D Axis-Aligned Bounding Box (AABB).
/// Zero allocation unmanaged struct.
/// </summary>
/// <param name="Min">The minimum point boundary.</param>
/// <param name="Max">The maximum point boundary.</param>
public readonly record struct Aabb2D(Vector2 Min, Vector2 Max)
{
    /// <summary>
    /// Gets the center point of the bounding box.
    /// </summary>
    public Vector2 Center => (this.Min + this.Max) * 0.5f;

    /// <summary>
    /// Creates an AABB from a center point and full width/height size.
    /// </summary>
    /// <param name="center">World center position.</param>
    /// <param name="size">Width and height.</param>
    /// <returns>A new <see cref="Aabb2D"/> instance.</returns>
    public static Aabb2D FromCenterSize(Vector2 center, Vector2 size)
    {
        Vector2 half = size * 0.5f;
        return new Aabb2D(center - half, center + half);
    }
}
