// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Characters.Armor;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Rendering.Rigs;

/// <summary>
/// One pass over the shapes of a posed figure: which of them it takes (view, cape, raised arms, headgear), each placed on
/// its bone and handed to the painter.
/// </summary>
internal static class RigPass
{
    /// <summary>Draws the shapes of <paramref name="shapes"/> this pass takes.</summary>
    /// <param name="batch">The frame's batch.</param>
    /// <param name="figure">The figure.</param>
    /// <param name="shapes">The shapes to choose from.</param>
    /// <param name="layer">Which arms are taken; the default takes everything.</param>
    /// <param name="headgear">Only the headgear, or everything but it; <see langword="null"/> takes both.</param>
    /// <param name="cape">From behind, the cape alone; otherwise all but the cape. It means nothing in another view.</param>
    public static void Draw(
        GeometryBatch batch,
        in RigFigure figure,
        ReadOnlySpan<CompiledVectorShape> shapes,
        ArmLayer layer = default,
        bool? headgear = null,
        bool cape = false)
    {
        CompiledVectorRig rig = figure.Rig;
        ReadOnlySpan<BonePose> bones = figure.Bones;
        ShapeColouring colouring = figure.Colouring;
        bool side = figure.View == RigView.Side;
        bool behind = figure.View == RigView.Back;
        for (int i = 0; i < shapes.Length; i++)
        {
            ref readonly CompiledVectorShape shape = ref shapes[i];
            if (behind && shape.Bone == VectorBoneId.Cape != cape)
            {
                continue;
            }

            // A face goes between a figure and what it wears on its head: null takes both.
            if (!layer.Draws(shape.Bone) || (headgear is bool only && shape.Bone == VectorBoneId.Headgear != only))
            {
                continue;
            }

            if (!shape.IsSeenFrom(figure.View))
            {
                continue;
            }

            BonePose bonePose = bones[(int)shape.Bone];
            if (bonePose.ScaleX == 0f)
            {
                continue; // a bone scaled away draws nothing: a feathered oar, another picture of a sail
            }

            ShapePlacement at = new(rig.GetBonePivot(shape.Bone, figure.View), in bonePose, figure.Origin, figure.Scale.X, figure.Scale.Y);
            bool far = side && colouring.SupportsModularHuman && shape.Bone is VectorBoneId.ArmBack or VectorBoneId.LegLeft;
            bool jaw = side && shape.Bone == VectorBoneId.Head && shape.Role == VectorPaletteRole.Skin;
            ShapeInk ink = colouring.Of(in shape, far);
            ShapePainter.Paint(batch, in shape, in at, in ink, jaw);
        }
    }

    /// <summary>Draws the head and headgear of <paramref name="shapes"/> again, over what has covered them.</summary>
    public static void DrawHead(GeometryBatch batch, in RigFigure figure, ReadOnlySpan<CompiledVectorShape> shapes)
    {
        for (int i = 0; i < shapes.Length; i++)
        {
            if (shapes[i].Bone is VectorBoneId.Head or VectorBoneId.Headgear)
            {
                Draw(batch, in figure, shapes.Slice(i, 1));
            }
        }
    }
}
