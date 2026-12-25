// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Graphics.OpenGL.Buffers;
using Silk.NET.OpenGL;

namespace Carbon.Graphics.Batching.Vertices;

/// <summary>
/// Represents an unmanaged vertex for non-textured colored geometry and procedural shapes.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct VertexColor : IEquatable<VertexColor>
{
    /// <summary>
    /// The position in world units.
    /// </summary>
    public readonly Vector2 Position;

    /// <summary>
    /// The 32-bit packed color (RGBA in little-endian order).
    /// </summary>
    public readonly uint Color;

    /// <summary>
    /// Initializes a new instance of the <see cref="VertexColor"/> struct.
    /// </summary>
    /// <param name="position">The vertex position.</param>
    /// <param name="color">The packed 32-bit color.</param>
    public VertexColor(in Vector2 position, uint color)
    {
        Position = position;
        Color = color;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="VertexColor"/> struct.
    /// </summary>
    /// <param name="x">The X position.</param>
    /// <param name="y">The Y position.</param>
    /// <param name="color">The packed 32-bit color.</param>
    public VertexColor(float x, float y, uint color)
    {
        Position = new Vector2(x, y);
        Color = color;
    }

    /// <summary>
    /// Gets the standard vertex layout definition for <see cref="VertexColor"/>.
    /// </summary>
    public static VertexLayout Layout { get; } = new(
        (uint)sizeof(VertexColor),
        [
            new VertexElement(0, 2, VertexAttribPointerType.Float, false, 0),
            new VertexElement(1, 4, VertexAttribPointerType.UnsignedByte, true, 8)
        ]);

    /// <inheritdoc/>
    public bool Equals(VertexColor other) =>
        Position.Equals(other.Position)
        && Color == other.Color;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is VertexColor other && this.Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Position, Color);

    /// <summary>
    /// Compares two <see cref="VertexColor"/> instances for equality.
    /// </summary>
    public static bool operator ==(VertexColor left, VertexColor right) => left.Equals(right);

    /// <summary>
    /// Compares two <see cref="VertexColor"/> instances for inequality.
    /// </summary>
    public static bool operator !=(VertexColor left, VertexColor right) => !left.Equals(right);
}
