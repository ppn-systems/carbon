// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Rendering.Shapes;

/// <summary>A list of shapes drawn at one place: a prop, a structure, its icon, a decoration.</summary>
internal static class ShapeListPainter
{
    /// <summary>Draws <paramref name="shapes"/> as authored at <paramref name="origin"/>.</summary>
    public static void Draw(
        GeometryBatch batch,
        ReadOnlySpan<CompiledVectorShape> shapes,
        Vector2 origin,
        float sx,
        float sy,
        float hitFlash = 0f,
        byte alpha = 255)
    {
        ShapePlacement at = new(origin, sx, sy);
        ShapeColouring colouring = new(hitFlash, alpha);
        Draw(batch, shapes, in at, in colouring);
    }

    /// <summary>Draws <paramref name="shapes"/> where <paramref name="at"/> says, in one colouring.</summary>
    public static void Draw(
        GeometryBatch batch,
        ReadOnlySpan<CompiledVectorShape> shapes,
        in ShapePlacement at,
        in ShapeColouring colouring)
    {
        for (int i = 0; i < shapes.Length; i++)
        {
            ref readonly CompiledVectorShape shape = ref shapes[i];
            ShapeInk ink = colouring.Of(in shape);
            ShapePainter.Paint(batch, in shape, in at, in ink);
        }
    }
}
