// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Paints one rig of a ride, an animal or a boat, in a pose that is already decided.</summary>
internal static class RidePainter
{
    /// <summary>Draws <paramref name="rig"/> with its feet, or waterline, at <paramref name="origin"/>.</summary>
    public static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        ReadOnlySpan<BonePose> bones,
        Vector2 origin,
        RigView view,
        bool mirrored,
        float heightScale,
        byte alpha)
    {
        if (alpha == 0)
        {
            return;
        }

        Span<BonePose> pose = stackalloc BonePose[(int)VectorBoneId.Count];
        bones.CopyTo(pose);
        float scale = rig.WorldHeight / rig.DesignHeight;
        RigShapePainter.DrawPassShapes(
            batch,
            rig,
            rig.Shapes,
            in pose,
            origin,
            mirrored ? -scale : scale,
            scale * heightScale,
            isSouth: view == RigView.Front,
            isSide: view == RigView.Side,
            isNorth: view == RigView.Back,
            capePass: false,
            hitFlash: 0f,
            default,
            supportsModularHuman: false,
            alpha,
            RigOverlay.None);
    }
}
