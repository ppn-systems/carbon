// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>Draws one pass over the shapes of a posed rig.</summary>
internal static class RigShapePainter
{
    internal static void DrawPassShapes(
        GeometryBatch batch,
        CompiledVectorRig rig,
        ReadOnlySpan<CompiledVectorShape> shapes,
        in Span<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        bool isSouth,
        bool isSide,
        bool isNorth,
        bool capePass,
        float hitFlash,
        CharacterPalette palette,
        bool supportsModularHuman,
        byte alpha,
        RigOverlay overlays,
        ArmLayer layer = default,
        bool? headgear = null)
    {
        ShapeColouring colouring = new(hitFlash, alpha) { Palette = palette, SupportsModularHuman = supportsModularHuman, Rank = overlays };
        for (int i = 0; i < shapes.Length; i++)
        {
            ref readonly CompiledVectorShape shape = ref shapes[i];
            if (isNorth)
            {
                bool isCapeShape = shape.Bone == VectorBoneId.Cape;
                if (isCapeShape != capePass)
                {
                    continue;
                }
            }

            // A face goes between a figure and what it wears on its head: null takes both.
            if (!layer.Draws(shape.Bone) || (headgear is bool only && shape.Bone == VectorBoneId.Headgear != only))
            {
                continue;
            }

            bool visible = shape.Facing switch
            {
                VectorFacingFilter.South => isSouth,
                VectorFacingFilter.Side => isSide,
                VectorFacingFilter.North => isNorth,
                VectorFacingFilter.NotNorth => !isNorth,
                VectorFacingFilter.Any or _ => true,
            };
            if (!visible)
            {
                continue;
            }

            BonePose bonePose = bones[(int)shape.Bone];
            if (bonePose.ScaleX == 0f)
            {
                continue; // a bone scaled away draws nothing: a feathered oar, another picture of a sail
            }

            ShapePlacement at = new(rig.GetBonePivot(shape.Bone), in bonePose, origin, sx, sy);
            bool far = isSide && supportsModularHuman && shape.Bone is VectorBoneId.ArmBack or VectorBoneId.LegLeft;
            bool jaw = isSide && shape.Bone == VectorBoneId.Head && shape.Role == VectorPaletteRole.Skin;
            ShapeInk ink = colouring.Of(in shape, far);
            ShapePainter.Paint(batch, in shape, in at, in ink, jaw);
        }
    }
}
