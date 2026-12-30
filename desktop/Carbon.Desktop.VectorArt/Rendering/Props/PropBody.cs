// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.VectorArt.Rendering.Props;

/// <summary>One body of a prop's art in one palette, with what is measured of it when the art is made.</summary>
/// <param name="Shapes">Its shapes.</param>
/// <param name="Foot">How far below the prop's middle it meets the ground, in design units.</param>
/// <param name="HasContactShadow">Whether it starts with its contact shadow, an ellipse one can see through.</param>
internal readonly record struct PropBody(CompiledVectorShape[] Shapes, float Foot, bool HasContactShadow)
{
    /// <summary>Gets the first shape that is not the contact shadow.</summary>
    public int FirstSolid => this.HasContactShadow ? 1 : 0;

    /// <summary>Measures <paramref name="shapes"/>.</summary>
    public static PropBody Measure(CompiledVectorShape[] shapes)
    {
        bool shadow = shapes.Length > 0 && shapes[0].Kind == VectorShapeKind.Ellipse && shapes[0].Color.A < byte.MaxValue;
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        for (int i = shadow ? 1 : 0; i < shapes.Length; i++)
        {
            shapes[i].Grow(ref min, ref max);
        }

        // A body that stops above its middle stands on the middle.
        return new PropBody(shapes, MathF.Max(0f, max.Y), shadow);
    }
}
