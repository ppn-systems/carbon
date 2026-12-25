// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Paints the animal of a <see cref="MountScene"/>: <see cref="DrawBehind"/> what the rider sits in front of and
/// <see cref="DrawFront"/> what lies over them.
/// </summary>
internal static class MountPresenter
{
    /// <summary>Draws the dust and the rig behind the rider; call before the figure.</summary>
    public static void DrawBehind(GeometryBatch batch, in MountScene scene)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (scene.Mount is not { } mount)
        {
            return;
        }

        float sign = scene.Mirrored ? -1f : 1f;
        bool side = scene.View == RigView.Side;
        if (scene.Departing)
        {
            ActorFeedbackRenderer.DrawContactShadow(batch, scene.Origin, mount.ShadowRadius, 1f, scene.Alpha / 255f);
        }

        MountDust.Draw(batch, scene.Origin + new Vector2(side ? -sign * 11f : -7f, 0f), side ? -sign : -1f, scene.HindDust);
        MountDust.Draw(batch, scene.Origin + new Vector2(side ? sign * 8f : 7f, 0f), side ? -sign : 1f, scene.FrontDust);
        MountDust.Draw(batch, scene.Origin + new Vector2(-10f, 0f), -1f, scene.ChangeDust);
        MountDust.Draw(batch, scene.Origin + new Vector2(10f, 0f), 1f, scene.ChangeDust);
        DrawRig(batch, mount.Behind, in scene);
    }

    /// <summary>Draws the rig in front of the rider; call after the figure.</summary>
    public static void DrawFront(GeometryBatch batch, in MountScene scene)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (scene.Mount is { } mount)
        {
            DrawRig(batch, mount.Front, in scene);
        }
    }

    private static void DrawRig(GeometryBatch batch, CompiledVectorRig rig, in MountScene scene)
    {
        if (scene.Alpha == 0)
        {
            return;
        }

        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        scene.Bones.CopyTo(bones);
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i].TiltRadians = scene.Tilt;
        }

        float scale = rig.WorldHeight / rig.DesignHeight;
        RigShapePainter.DrawPassShapes(
            batch,
            rig,
            rig.Shapes,
            in bones,
            scene.Origin,
            scene.Mirrored ? -scale : scale,
            scale * scene.HeightScale,
            isSouth: scene.View == RigView.Front,
            isSide: scene.View == RigView.Side,
            isNorth: scene.View == RigView.Back,
            capePass: false,
            hitFlash: 0f,
            default,
            supportsModularHuman: false,
            scene.Alpha,
            RigOverlay.None);
    }
}
