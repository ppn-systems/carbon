// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.VectorArt.Rendering.Rigs;

namespace Carbon.Desktop.VectorArt.Compiled;

/// <summary>
/// The copies of one item with its outer part bent, as a rod bends under a cast: clockwise when the steps are positive,
/// and what lies farther along the way from grip to tip moves farther. Each bend is made once and kept.
/// </summary>
/// <param name="straight">The item as it is drawn unbent.</param>
internal sealed class BentRod(CompiledItemVectorArt straight)
{
    /// <summary>The most steps a rod's outer part bends to either side.</summary>
    public const int Steps = 4;

    // Where along the shaft the bend begins, how far the tip goes at the last step and in how many pieces a line follows.
    private const float BendFrom = 0.35f;
    private const float BendAside = 5f;
    private const int BendPieces = 4;

    private readonly CompiledItemVectorArt?[] _bent = new CompiledItemVectorArt?[(Steps * 2) + 1];

    /// <summary>Gets the item bent <paramref name="steps"/> steps, which are held within minus and plus <see cref="Steps"/>.</summary>
    public CompiledItemVectorArt By(int steps)
    {
        steps = Math.Clamp(steps, -Steps, Steps);
        return _bent[steps + Steps] ??= this.Bend(steps);
    }

    private CompiledItemVectorArt Bend(int steps)
    {
        List<CompiledVectorShape> shapes = [];
        foreach (CompiledVectorShape shape in straight.Shapes)
        {
            switch (shape.Kind)
            {
                case VectorShapeKind.Line:
                    for (int i = 0; i < BendPieces; i++)
                    {
                        Vector2 a = Vector2.Lerp(shape.P0, shape.P1, (float)i / BendPieces);
                        Vector2 b = Vector2.Lerp(shape.P0, shape.P1, (float)(i + 1) / BendPieces);
                        shapes.Add(Moved(in shape, this.Curved(a, steps), this.Curved(b, steps), null));
                    }

                    break;
                case VectorShapeKind.Capsule:
                    shapes.Add(Moved(in shape, this.Curved(shape.P0, steps), this.Curved(shape.P1, steps), null));
                    break;
                case VectorShapeKind.Polygon when shape.PolygonPoints is { Length: > 0 } points:
                    // A ferrule keeps its shape and moves with its middle.
                    Vector2 middle = ItemShapePainter.AnchorOf(in shape);
                    Vector2 by = this.Curved(middle, steps) - middle;
                    Vector2[] moved = new Vector2[points.Length];
                    for (int i = 0; i < points.Length; i++)
                    {
                        moved[i] = points[i] + by;
                    }

                    shapes.Add(Moved(in shape, shape.P0 + by, shape.P1, moved));
                    break;
                case VectorShapeKind.Polygon:
                case VectorShapeKind.Ellipse:
                case VectorShapeKind.Rect:
                case VectorShapeKind.Ring:
                default:
                    shapes.Add(Moved(in shape, this.Curved(shape.P0, steps), shape.P1, shape.PolygonPoints));
                    break;
            }
        }

        return new CompiledItemVectorArt(straight.GripPoint, [.. shapes])
        {
            ItemId = straight.ItemId,
            Key = straight.Key,
            DisplayName = straight.DisplayName,
            Tier = straight.Tier,
            CategoryLabel = straight.CategoryLabel,
            AccentColor = straight.AccentColor,
            RestAngleRad = straight.RestAngleRad,
            WorldScale = straight.WorldScale,
            IsHeldVisible = straight.IsHeldVisible,
            HeldRest = straight.HeldRest,
            // The end is the same end as before, wherever it went.
            TipPoint = this.Curved(straight.TipPoint, steps),
        };
    }

    private Vector2 Curved(Vector2 point, int steps)
    {
        Vector2 shaft = straight.TipPoint - straight.GripPoint;
        float length = shaft.Length();
        float along = Vector2.Dot(point - straight.GripPoint, shaft) / (length * length);
        if (along <= BendFrom)
        {
            return point;
        }

        float share = MathF.Min(1f, (along - BendFrom) / (1f - BendFrom));
        Vector2 aside = new(-shaft.Y / length, shaft.X / length);
        return point + (aside * BendAside * share * share * steps / Steps);
    }

    private static CompiledVectorShape Moved(in CompiledVectorShape s, Vector2 p0, Vector2 p1, Vector2[]? points) =>
        new(s.Kind, s.Bone, s.Facing, p0, p1, s.RotRad, s.Thickness, s.Color, s.HasOutline, s.OutlineColor, s.OutlineThickness, points, s.Role, s.Shade);
}
