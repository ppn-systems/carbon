// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Characters;

namespace Carbon.Desktop.VectorArt.Animation.Motion;

/// <summary>
/// Composes the bones of one draw from their sources, in this order: the clip, the clip before it fading out, the legs
/// walking apart, the small act, the stance, the feeling, the sink of a step, Reduce Motion's upright trunk, the hit, the
/// springs, the run lean and tilt, the jump and the fall. Draws nothing and allocates nothing (ADR-063, ADR-179).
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

        CompiledVectorRig? sideways = moment.View == RigView.Side ? rig : null;
        Add(layers.Act, bones);
        Add(layers.Bearing, bones, sideways);
        Add(layers.Mood, bones, sideways);

        if (layers.SinkPixels > 0f && rig.Build is { } stander)
        {
            Sink(rig, stander.Legs, bones, layers.SinkPixels * moment.PixelDesignUnits);
        }

        if (layers.Upright)
        {
            StandUpright(bones);
        }

        Add(layers.Hurt, bones, sideways);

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

        if (layers.Fall.IsActive)
        {
            Add(layers.Fall, bones, sideways, crowned: true);
            BodySettling.Settle(rig, moment.View, moment.Mirrored, bones, layers.Fall.Time);
        }
    }

    private static void Add(in PoseGesture gesture, Span<BonePose> bones, CompiledVectorRig? sideways = null, bool crowned = false)
    {
        if (gesture.IsActive)
        {
            Span<BonePose> added = stackalloc BonePose[(int)VectorBoneId.Count];
            gesture.Clip!.Sample(gesture.Time, isNormalized: true, added);
            if (sideways is not null)
            {
                SideJoints.Hold(sideways, added);
                ProfileLimbs.Hold(sideways, added);
                if (crowned)
                {
                    SideJoints.Crown(sideways, added);
                }
            }

            BonePose.ApplyAdditive(bones, added, gesture.Weight);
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
}
