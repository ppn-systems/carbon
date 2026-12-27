// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Characters;

namespace Carbon.Desktop.VectorArt.Animation;

/// <summary>
/// Composes the bones of one draw from their sources, in this order: the clip, the clip before it fading out, the legs
/// walking apart, Reduce Motion's upright trunk, the hurt recoil, the springs, the run lean and tilt, and the jump.
/// Draws nothing and allocates nothing (ADR-063).
/// </summary>
internal static class PoseComposer
{
    private const float MaxRunLeanRadians = 0.14f;

    /// <summary>Writes the pose of <paramref name="rig"/> at <paramref name="moment"/> into <paramref name="bones"/>.</summary>
    /// <param name="rig">The rig.</param>
    /// <param name="moment">What it is posed from.</param>
    /// <param name="bones">One pose for each <see cref="VectorBoneId"/>.</param>
    public static void Compose(CompiledVectorRig rig, in PoseMoment moment, Span<BonePose> bones)
    {
        RigPoseLayers layers = moment.Layers;
        rig.EvaluatePose(moment.Clip, "idle", moment.Time, moment.IsNormalized, bones);
        if (layers.HasCrossFade)
        {
            Span<BonePose> from = stackalloc BonePose[(int)VectorBoneId.Count];
            layers.FromClip!.Sample(layers.FromTime, layers.FromIsNormalized, from);
            BonePose.BlendFrom(bones, from, layers.FromWeight);
        }

        if (layers.LegsClip is { } legs)
        {
            Span<BonePose> walking = stackalloc BonePose[(int)VectorBoneId.Count];
            legs.Sample(layers.LegsTime, isNormalized: false, walking);
            bones[(int)VectorBoneId.LegLeft] = walking[(int)VectorBoneId.LegLeft];
            bones[(int)VectorBoneId.LegRight] = walking[(int)VectorBoneId.LegRight];
        }

        if (layers.LegSwing > 1f && rig.Build is { } walker)
        {
            foreach (VectorBoneId leg in walker.Legs)
            {
                bones[(int)leg].RotRad *= layers.LegSwing;
                bones[(int)leg].Dx *= layers.LegSwing;
            }
        }

        if (layers.Gesture is { } gesture && layers.GestureWeight > 0f)
        {
            Span<BonePose> added = stackalloc BonePose[(int)VectorBoneId.Count];
            gesture.Sample(layers.GestureTime, isNormalized: true, added);
            BonePose.ApplyAdditive(bones, added, layers.GestureWeight);
        }

        if (layers.SinkPixels > 0f && rig.Build is { } stander)
        {
            Sink(rig, stander.Legs, bones, layers.SinkPixels * moment.PixelDesignUnits);
        }

        if (layers.Upright)
        {
            StandUpright(bones);
        }

        if (layers.HurtWeight > 0f)
        {
            Recoil(rig, bones, layers.HurtWeight);
        }

        bones[(int)VectorBoneId.Cape].RotRad += layers.CapeRadians;
        bones[(int)VectorBoneId.Tail].RotRad += layers.TailRadians;

        // A fast rig without a run clip leans into the motion about its feet, side views only. A positive tilt puts the head
        // to the right and turns after mirroring: art faces east, so a mirrored rig, which runs west, takes a negative one.
        bool side = moment.View == RigView.Side;
        float lean = side && layers.RunLean > 0f ? layers.RunLean * MaxRunLeanRadians * (moment.Mirrored ? -1f : 1f) : 0f;
        lean += side ? layers.LeanRadians : 0f;
        if (moment.Tilt + lean != 0f)
        {
            for (int b = 0; b < bones.Length; b++)
            {
                bones[b].TiltRadians = moment.Tilt + lean;
            }
        }

        JumpVisualState jump = moment.Jump;
        if (jump.IsActive)
        {
            JumpPoseCompositor.ApplyPoseOverlay(bones, in jump, side, moment.View == RigView.Back);
        }
    }

    // Everything but the ground shadow goes down, and the legs shorten so the feet stay where they stood.
    private static void Sink(CompiledVectorRig rig, VectorBoneId[] legs, Span<BonePose> bones, float depth)
    {
        for (int b = (int)VectorBoneId.Cape; b < bones.Length; b++)
        {
            bones[b].Dy += depth;
        }

        foreach (VectorBoneId leg in legs)
        {
            float reach = -rig.GetBonePivot(leg).Y;
            if (reach > depth)
            {
                bones[(int)leg].ScaleY *= (reach - depth) / reach;
            }
        }
    }

    private static void StandUpright(Span<BonePose> bones)
    {
        for (int b = (int)VectorBoneId.Body; b <= (int)VectorBoneId.Headgear; b++)
        {
            if (b != (int)VectorBoneId.ArmBack)
            {
                bones[b].RotRad = 0f;
                bones[b].Dx = 0f;
            }
        }
    }

    // The rig's own hurt clip when it has one, otherwise the procedural recoil, added over the pose.
    private static void Recoil(CompiledVectorRig rig, Span<BonePose> bones, float weight)
    {
        Span<BonePose> hurt = stackalloc BonePose[(int)VectorBoneId.Count];
        if (rig.TryGetAnimation(MonsterHurtPose.ClipName, out CompiledVectorAnimation? hurtClip))
        {
            hurtClip.Sample(0f, isNormalized: true, hurt);
        }
        else
        {
            MonsterHurtPose.WriteProceduralPose(hurt);
        }

        BonePose.ApplyAdditive(bones, hurt, weight);
    }
}
