// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Physics.Shapes;

/// <summary>
/// Represents a 2D bounding circle.
/// Zero allocation unmanaged struct.
/// </summary>
/// <param name="Center">Center point in world space.</param>
/// <param name="Radius">Circle radius.</param>
public readonly record struct Circle2D(Vector2 Center, float Radius)
{
}
