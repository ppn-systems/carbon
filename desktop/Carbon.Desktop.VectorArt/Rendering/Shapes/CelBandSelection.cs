// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.VectorArt.Rendering.Shapes;

/// <summary>
/// Chooses which shapes of a rig or item get cel-shading bands. Only shapes whose bounding area is at least
/// <see cref="MinAreaFraction"/> of the largest opaque bandable shape keep their shade (torso, head, limbs, big plates);
/// smaller shapes (eyes, studs, trim) are drawn flat. Translucent fills (ground shadows, auras, glows) are never banded
/// and do not count as the largest shape, so a wide aura cannot push the body below the threshold.
/// </summary>
/// <remarks>
/// Each banded shape costs up to eight extra vertices (the two cut lines add points to both neighbouring bands), so
/// banding every shape added 35-67% to a rig. Vertex totals (body fills + outlines, south facing, rest pose, upper bound),
/// flat → band every shape → this filter: rock_golem 594 → 906 (+52.5%) → 730 (+22.9%); base_hero 512 → 696 (+35.9%) →
/// 600 (+17.2%); wild_slime 436 → 700 (+60.6%) → 476 (+9.2%). Budget: at most +40% on every monster rig.
/// </remarks>
internal static class CelBandSelection
{
    /// <summary>Smallest bounding area, relative to the largest bandable shape, that still gets bands.</summary>
    public const float MinAreaFraction = 0.10f;

    /// <summary>Sets <see cref="CompiledVectorShape.Shade"/> to zero on every translucent shape and every shape too small to band.</summary>
    /// <param name="shapes">Compiled shapes of one rig or item; updated in place.</param>
    public static void FlattenSmallShapes(CompiledVectorShape[] shapes)
    {
        float largest = 0f;
        for (int i = 0; i < shapes.Length; i++)
        {
            if (IsOpaque(in shapes[i]))
            {
                largest = MathF.Max(largest, BoundingArea(in shapes[i]));
            }
        }

        float minArea = largest * MinAreaFraction;
        for (int i = 0; i < shapes.Length; i++)
        {
            if (shapes[i].Shade > 0f && (!IsOpaque(in shapes[i]) || BoundingArea(in shapes[i]) < minArea))
            {
                shapes[i] = shapes[i].WithShade(0f);
            }
        }
    }

    /// <summary>Whether the authored fill is fully opaque; only opaque fills are banded.</summary>
    /// <param name="shape">Shape to check.</param>
    public static bool IsOpaque(in CompiledVectorShape shape) => shape.Color.A == 255;

    /// <summary>Local, unrotated bounding-box area of a bandable fill; zero for kinds that are never banded.</summary>
    /// <param name="shape">Shape to measure.</param>
    public static float BoundingArea(in CompiledVectorShape shape)
    {
        if (shape.Kind == VectorShapeKind.Ellipse)
        {
            return 4f * MathF.Abs(shape.P1.X * shape.P1.Y);
        }

        if (shape.Kind == VectorShapeKind.Rect)
        {
            return MathF.Abs(shape.P1.X * shape.P1.Y);
        }

        if (shape.Kind != VectorShapeKind.Polygon || shape.PolygonPoints is not { Length: >= 3 } pts)
        {
            return 0f;
        }

        Vector2 min = pts[0];
        Vector2 max = pts[0];
        for (int i = 1; i < pts.Length; i++)
        {
            min = Vector2.Min(min, pts[i]);
            max = Vector2.Max(max, pts[i]);
        }

        Vector2 size = max - min;
        return size.X * size.Y;
    }
}
