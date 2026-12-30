// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.VectorArt.Animation;

/// <summary>
/// Keeps the limbs of a profile on the body. A front view draws its limbs out to the sides, and a gesture slides them in
/// over the trunk; a limb of a profile with joints of its own already hangs near it, so it goes no further than the
/// middle. Allocates nothing.
/// </summary>
internal static class ProfileLimbs
{
    /// <summary>Gets the bones that are limbs.</summary>
    public static ReadOnlySpan<VectorBoneId> Bones =>
        [VectorBoneId.ArmFront, VectorBoneId.ArmBack, VectorBoneId.LegLeft, VectorBoneId.LegRight];

    /// <summary>Bounds the slide of each limb in <paramref name="added"/>. It has the last word: run it after the turns.</summary>
    public static void Hold(CompiledVectorRig rig, Span<BonePose> added)
    {
        foreach (VectorBoneId limb in Bones)
        {
            ref BonePose bone = ref added[(int)limb];
            if (bone.Dx != 0f && rig.HasSideJoints && SideJoints.TryFind(rig, limb, out float at))
            {
                bone.Dx = Math.Clamp(bone.Dx, MathF.Min(-at, 0f), MathF.Max(-at, 0f));
            }
        }
    }
}
