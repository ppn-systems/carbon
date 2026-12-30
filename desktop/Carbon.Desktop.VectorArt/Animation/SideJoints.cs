// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.VectorArt.Animation;

/// <summary>
/// A rig turns its legs about one pivot a bone in every view unless it names joints for its profile, and the far legs of
/// a beast seen from the side sit a body's length from theirs. A walk turns them too little for it to show; a leg flung
/// out by a blow or a fall would leave the body. So in the side view a gesture turns each leg about the leg drawn there
/// (ADR-179). Allocates nothing.
/// </summary>
internal static class SideJoints
{
    /// <summary>Makes the legs' turns in <paramref name="added"/> turn about their side view joints.</summary>
    public static void Hold(CompiledVectorRig rig, Span<BonePose> added)
    {
        if (rig.Build is not { } build)
        {
            return;
        }

        foreach (VectorBoneId leg in build.Legs)
        {
            ref BonePose bone = ref added[(int)leg];
            if (bone.RotRad == 0f || !TryFind(rig, leg, out float x))
            {
                continue;
            }

            // Turning about the joint is turning about the pivot and then moving by what lies between them, less its turn.
            float between = x - rig.GetBonePivot(leg, RigView.Side).X;
            (float sin, float cos) = MathF.SinCos(bone.RotRad);
            bone.Dx += between * (1f - cos);
            bone.Dy -= between * sin;
        }
    }

    /// <summary>
    /// Makes the headgear's turn in <paramref name="added"/> turn with the head: it has a pivot of its own a few units above,
    /// and a head thrown far back would leave its hat behind. For a profile: it reads the side view's joints.
    /// </summary>
    public static void Crown(CompiledVectorRig rig, Span<BonePose> added)
    {
        ref BonePose gear = ref added[(int)VectorBoneId.Headgear];
        if (gear.RotRad == 0f)
        {
            return;
        }

        Vector2 between = rig.GetBonePivot(VectorBoneId.Head, RigView.Side) - rig.GetBonePivot(VectorBoneId.Headgear, RigView.Side);
        (float sin, float cos) = MathF.SinCos(gear.RotRad);
        gear.Dx += between.X - ((between.X * cos) - (between.Y * sin));
        gear.Dy += between.Y - ((between.X * sin) + (between.Y * cos));
    }

    /// <summary>Finds the x of the middle of what <paramref name="bone"/> draws in profile; false when it draws nothing there.</summary>
    internal static bool TryFind(CompiledVectorRig rig, VectorBoneId bone, out float x)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        foreach (CompiledVectorShape shape in rig.Shapes)
        {
            if (shape.Bone == bone && shape.IsSeenFrom(RigView.Side))
            {
                shape.Grow(ref min, ref max);
            }
        }

        x = (min.X + max.X) * 0.5f;
        return min.X <= max.X;
    }
}
