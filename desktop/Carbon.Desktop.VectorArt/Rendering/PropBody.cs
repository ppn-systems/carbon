// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>One body of a prop's art in one palette, with what is measured of it when the art is made.</summary>
/// <param name="Shapes">Its shapes.</param>
/// <param name="Foot">How far below the prop's middle it meets the ground, in design units.</param>
/// <param name="HasContactShadow">Whether it starts with its contact shadow, a faint ellipse.</param>
internal readonly record struct PropBody(CompiledVectorShape[] Shapes, float Foot, bool HasContactShadow)
{
    /// <summary>Gets the first shape that is not the contact shadow.</summary>
    public int FirstSolid => this.HasContactShadow ? 1 : 0;

    /// <summary>Measures <paramref name="shapes"/>.</summary>
    public static PropBody Measure(CompiledVectorShape[] shapes)
    {
        bool shadow = shapes.Length > 0 && shapes[0].Kind == VectorShapeKind.Ellipse && shapes[0].Color.A < 64;
        float lowest = 0f;
        for (int i = shadow ? 1 : 0; i < shapes.Length; i++)
        {
            ref readonly CompiledVectorShape shape = ref shapes[i];
            if (shape.PolygonPoints is { } points)
            {
                foreach (Vector2 point in points)
                {
                    lowest = MathF.Max(lowest, point.Y);
                }
            }
            else
            {
                lowest = MathF.Max(lowest, shape.Kind == VectorShapeKind.Capsule ? MathF.Max(shape.P0.Y, shape.P1.Y) : shape.P0.Y + (shape.Kind == VectorShapeKind.Ellipse ? shape.P1.Y : shape.P1.Y * 0.5f));
            }
        }

        return new PropBody(shapes, lowest, shadow);
    }
}
