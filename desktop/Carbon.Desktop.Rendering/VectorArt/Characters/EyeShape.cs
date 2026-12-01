// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.VectorArt.Characters;

/// <summary>One primitive of a hero eye, built by <see cref="ModularCharacterOverlays.BuildEye"/> and then drawn (#266).</summary>
/// <param name="Kind">Primitive kind.</param>
/// <param name="A">First point (see <see cref="EyeShapeKind"/>).</param>
/// <param name="B">Second point or size (see <see cref="EyeShapeKind"/>).</param>
/// <param name="Size">Radius or line thickness.</param>
/// <param name="Color">Fill colour.</param>
internal readonly record struct EyeShape(EyeShapeKind Kind, Vector2 A, Vector2 B, float Size, ColorRgba Color)
{
    /// <summary>Creates a filled rectangle.</summary>
    /// <param name="topLeft">Top-left corner.</param>
    /// <param name="size">Width and height.</param>
    /// <param name="color">Fill colour.</param>
    /// <returns>The shape.</returns>
    public static EyeShape Rect(Vector2 topLeft, Vector2 size, ColorRgba color) => new(EyeShapeKind.Rect, topLeft, size, 0f, color);

    /// <summary>Creates a filled circle.</summary>
    /// <param name="center">Centre.</param>
    /// <param name="radius">Radius.</param>
    /// <param name="color">Fill colour.</param>
    /// <returns>The shape.</returns>
    public static EyeShape Circle(Vector2 center, float radius, ColorRgba color) => new(EyeShapeKind.Circle, center, default, radius, color);

    /// <summary>Creates a line.</summary>
    /// <param name="from">Start.</param>
    /// <param name="to">End.</param>
    /// <param name="thickness">Thickness.</param>
    /// <param name="color">Colour.</param>
    /// <returns>The shape.</returns>
    public static EyeShape Line(Vector2 from, Vector2 to, float thickness, ColorRgba color) => new(EyeShapeKind.Line, from, to, thickness, color);
}
