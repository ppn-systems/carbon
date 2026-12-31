// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.VectorArt.Animation;

/// <summary>
/// How far the outline of a posed and tipped shape reaches. Exact for each kind of shape, so a turned limb is not measured
/// by the corners of its box, which would hold a lying body above the ground. Allocates nothing.
/// </summary>
internal static class PosedReach
{
    /// <summary>Widens <paramref name="min"/> and <paramref name="max"/> to take in <paramref name="shape"/>.</summary>
    /// <param name="shape">The shape.</param>
    /// <param name="pivot">The pivot of its bone.</param>
    /// <param name="bone">The pose of its bone.</param>
    /// <param name="tilt">The turn of the whole body about the foot.</param>
    /// <param name="min">Upper-left corner so far, in design units.</param>
    /// <param name="max">Lower-right corner so far, in design units.</param>
    public static void Cover(
        in CompiledVectorShape shape, Vector2 pivot, in BonePose bone, float tilt, ref Vector2 min, ref Vector2 max)
    {
        switch (shape.Kind)
        {
            case VectorShapeKind.Ellipse:
            case VectorShapeKind.Ring:
                float turn = bone.RotRad + tilt;
                (float sin, float cos) = MathF.SinCos(turn);
                Vector2 radii = shape.P1 * new Vector2(bone.ScaleX, bone.ScaleY);
                Vector2 half = new(
                    MathF.Sqrt((radii.X * cos * radii.X * cos) + (radii.Y * sin * radii.Y * sin)),
                    MathF.Sqrt((radii.X * sin * radii.X * sin) + (radii.Y * cos * radii.Y * cos)));
                Take(Place(shape.P0, pivot, in bone, tilt), half, ref min, ref max);
                break;

            case VectorShapeKind.Rect:
                Take(Place(shape.P0, pivot, in bone, tilt), Vector2.Zero, ref min, ref max);
                Take(Place(shape.P0 + shape.P1, pivot, in bone, tilt), Vector2.Zero, ref min, ref max);
                Take(Place(new Vector2(shape.P0.X + shape.P1.X, shape.P0.Y), pivot, in bone, tilt), Vector2.Zero, ref min, ref max);
                Take(Place(new Vector2(shape.P0.X, shape.P0.Y + shape.P1.Y), pivot, in bone, tilt), Vector2.Zero, ref min, ref max);
                break;

            case VectorShapeKind.Capsule:
            case VectorShapeKind.Line:
                Vector2 round = new(shape.Thickness * 0.5f * MathF.Abs(bone.ScaleX));
                Take(Place(shape.P0, pivot, in bone, tilt), round, ref min, ref max);
                Take(Place(shape.P1, pivot, in bone, tilt), round, ref min, ref max);
                break;

            case VectorShapeKind.Polygon:
                foreach (Vector2 point in shape.PolygonPoints ?? [])
                {
                    Take(Place(point, pivot, in bone, tilt), Vector2.Zero, ref min, ref max);
                }

                break;

            default:
                break;
        }
    }

    private static Vector2 Place(Vector2 point, Vector2 pivot, in BonePose bone, float tilt)
    {
        Vector2 local = (point - pivot) * new Vector2(bone.ScaleX, bone.ScaleY);
        (float sin, float cos) = MathF.SinCos(bone.RotRad);
        Vector2 placed = new(pivot.X + (local.X * cos) - (local.Y * sin) + bone.Dx, pivot.Y + (local.X * sin) + (local.Y * cos) + bone.Dy);
        return RigTilt.Rotate(placed, tilt);
    }

    private static void Take(Vector2 point, Vector2 half, ref Vector2 min, ref Vector2 max)
    {
        min = Vector2.Min(min, point - half);
        max = Vector2.Max(max, point + half);
    }
}
