// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// The box of a boat's mast and sail as they are drawn in one view, read from the boat's own art: the shapes on its head,
/// headgear and aura bones, which the sail boat hangs its rig on.
/// </summary>
internal static class SailOutline
{
    /// <summary>
    /// Gets the box in world units of the mast and sail of <paramref name="boat"/> lying at <paramref name="position"/> and
    /// facing <paramref name="direction"/>; empty for a boat that carries none.
    /// </summary>
    public static RectangleF World(CompiledRideArt boat, Vector2 position, Direction8 direction)
    {
        ArgumentNullException.ThrowIfNull(boat);
        if (boat.Drive != RideDrive.Sail)
        {
            return default;
        }

        RigView view = RigPoser.ViewOf(direction);
        Vector2 min = new(float.MaxValue, float.MaxValue);
        Vector2 max = new(float.MinValue, float.MinValue);
        Grow(boat.Behind, view, ref min, ref max);
        Grow(boat.Front, view, ref min, ref max);
        if (min.X > max.X)
        {
            return default;
        }

        float scale = boat.Behind.WorldHeight / boat.Behind.DesignHeight;
        if (VectorRigRenderer.IsMirrored(direction))
        {
            (min.X, max.X) = (-max.X, -min.X);
        }

        return new RectangleF(position.X + (min.X * scale), position.Y + (min.Y * scale), (max.X - min.X) * scale, (max.Y - min.Y) * scale);
    }

    private static void Grow(CompiledVectorRig rig, RigView view, ref Vector2 min, ref Vector2 max)
    {
        foreach (ref readonly CompiledVectorShape shape in rig.Shapes.AsSpan())
        {
            if (shape.Bone is not (VectorBoneId.Head or VectorBoneId.Headgear or VectorBoneId.Aura) || !IsSeen(shape.Facing, view))
            {
                continue;
            }

            if (shape.PolygonPoints is { } points)
            {
                foreach (Vector2 point in points)
                {
                    min = Vector2.Min(min, point);
                    max = Vector2.Max(max, point);
                }
            }
            else if (shape.Kind is VectorShapeKind.Ellipse)
            {
                min = Vector2.Min(min, shape.P0 - shape.P1);
                max = Vector2.Max(max, shape.P0 + shape.P1);
            }
            else
            {
                Vector2 half = new(shape.Thickness * 0.5f);
                Vector2 end = shape.Kind is VectorShapeKind.Rect ? shape.P0 + shape.P1 : shape.P1;
                min = Vector2.Min(min, Vector2.Min(shape.P0, end) - half);
                max = Vector2.Max(max, Vector2.Max(shape.P0, end) + half);
            }
        }
    }

    private static bool IsSeen(VectorFacingFilter facing, RigView view) => facing switch
    {
        VectorFacingFilter.South => view == RigView.Front,
        VectorFacingFilter.Side => view == RigView.Side,
        VectorFacingFilter.North => view == RigView.Back,
        VectorFacingFilter.NotNorth => view != RigView.Back,
        VectorFacingFilter.Any or _ => true,
    };
}
