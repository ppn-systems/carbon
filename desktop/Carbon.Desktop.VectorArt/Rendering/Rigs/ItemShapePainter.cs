// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Rendering.Rigs;

/// <summary>An item's own shapes, turned and recoloured, with the sheen that travels over a forged one.</summary>
internal static class ItemShapePainter
{
    /// <summary>
    /// Draws <paramref name="item"/>'s shapes centred on <paramref name="center"/> (design units times
    /// <paramref name="scale"/>, rotated by <paramref name="rotationRad"/>) recoloured by <paramref name="tint"/>. When
    /// <paramref name="sweep"/> is active, each shape is lifted toward white by how close its anchor lies to the moving
    /// light band, so a sheen visibly travels across the item itself (prompt #19). Allocates nothing.
    /// </summary>
    public static void Draw(
        GeometryBatch batch,
        CompiledItemVectorArt item,
        Vector2 center,
        float scale,
        float rotationRad,
        in ItemArtTint tint,
        in ItemLightSweep sweep = default,
        byte alpha = 255)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(item);

        BonePose rootPose = new() { RotRad = rotationRad, ScaleX = 1f, ScaleY = 1f };
        ShapePlacement at = new(Vector2.Zero, in rootPose, center, scale, scale);
        ShapeColouring colouring = new(0f, alpha) { Tint = tint };
        for (int i = 0; i < item.Shapes.Length; i++)
        {
            ref readonly CompiledVectorShape shape = ref item.Shapes[i];
            ShapeInk ink;
            if (sweep.IsActive)
            {
                ShapeColouring lit = colouring with { Tint = tint.WithBrighten(MathF.Max(tint.Brighten, sweep.LiftAt(AnchorOf(in shape)))) };
                ink = lit.Of(in shape);
            }
            else
            {
                ink = colouring.Of(in shape);
            }

            ShapePainter.Paint(batch, in shape, in at, in ink);
        }
    }

    /// <summary>Gets a representative point of <paramref name="shape"/> in design units (its centre, or its vertex mean).</summary>
    public static Vector2 AnchorOf(in CompiledVectorShape shape)
    {
        if (shape.Kind == VectorShapeKind.Polygon && shape.PolygonPoints is { Length: > 0 } points)
        {
            Vector2 sum = Vector2.Zero;
            for (int i = 0; i < points.Length; i++)
            {
                sum += points[i];
            }

            return sum / points.Length;
        }

        return shape.Kind is VectorShapeKind.Capsule or VectorShapeKind.Line ? (shape.P0 + shape.P1) * 0.5f : shape.P0;
    }
}
