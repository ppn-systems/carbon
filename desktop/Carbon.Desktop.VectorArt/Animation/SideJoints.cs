// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Characters;

namespace Carbon.Desktop.VectorArt.Animation;

/// <summary>
/// A rig has one pivot a bone for all its views, and the far legs of a beast seen from the side sit a body's length from
/// theirs. A walk turns them too little for it to show; a leg flung out by a blow or a fall would leave the body. So in
/// the side view a gesture turns each leg about the leg drawn there (ADR-179). Allocates nothing.
/// </summary>
internal static class SideJoints
{
    private static readonly VectorBoneId[] s_limbs =
        [VectorBoneId.ArmFront, VectorBoneId.ArmBack, VectorBoneId.LegLeft, VectorBoneId.LegRight];

    /// <summary>Makes the legs' turns in <paramref name="added"/> turn about their side view joints, and keeps the limbs of a profile on the body.</summary>
    public static void Hold(CompiledVectorRig rig, Span<BonePose> added)
    {
        if (rig.Build is not { } build)
        {
            return;
        }

        foreach (VectorBoneId limb in s_limbs)
        {
            SlideNoFurtherThanTheMiddle(rig, limb, added);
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
    /// and a head thrown far back would leave its hat behind. Seen from any side.
    /// </summary>
    public static void Crown(CompiledVectorRig rig, Span<BonePose> added)
    {
        ref BonePose gear = ref added[(int)VectorBoneId.Headgear];
        if (gear.RotRad == 0f)
        {
            return;
        }

        Vector2 between = rig.GetBonePivot(VectorBoneId.Head) - rig.GetBonePivot(VectorBoneId.Headgear);
        (float sin, float cos) = MathF.SinCos(gear.RotRad);
        gear.Dx += between.X - ((between.X * cos) - (between.Y * sin));
        gear.Dy += between.Y - ((between.X * sin) + (between.Y * cos));
    }

    // A front view draws its limbs out to the sides, and a gesture slides them in over the trunk. A limb of a profile, on
    // a joint of its own, already hangs near it: it goes no further than the middle, or it leaves the body.
    private static void SlideNoFurtherThanTheMiddle(CompiledVectorRig rig, VectorBoneId limb, Span<BonePose> added)
    {
        if (rig.GetBonePivot(limb, RigView.Side) == rig.GetBonePivot(limb) || !TryFind(rig, limb, out float at))
        {
            return;
        }

        ref BonePose bone = ref added[(int)limb];
        bone.Dx = Math.Clamp(bone.Dx, MathF.Min(-at, 0f), MathF.Max(-at, 0f));
    }

    private static bool TryFind(CompiledVectorRig rig, VectorBoneId bone, out float x)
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
