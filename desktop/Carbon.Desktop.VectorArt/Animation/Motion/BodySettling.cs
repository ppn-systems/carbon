// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.VectorArt.Animation.Motion;

/// <summary>
/// Lays a falling body down (ADR-179 D9): tips it by the turn its gesture puts on <c>root</c>, then moves it so that its
/// trunk or head rests in the middle of its contact shadow (a limb may lie a little lower), centred over its place. So one gesture serves every rig of a build, whatever its legs
/// are, and no head ends under the ground. Allocates nothing.
/// </summary>
internal static class BodySettling
{
    // Design units a limb or a tail may lie below the ground line, so that the trunk comes down to it.
    private const float Sink = 3f;

    /// <summary>Settles <paramref name="bones"/>.</summary>
    /// <param name="rig">The rig.</param>
    /// <param name="view">The way it is seen.</param>
    /// <param name="mirrored">Whether it is drawn facing west.</param>
    /// <param name="bones">The fallen pose, one for each <see cref="VectorBoneId"/>.</param>
    /// <param name="progress">How far the fall is <c>[0..1]</c>: 0 leaves it where it stood.</param>
    public static void Settle(CompiledVectorRig rig, RigView view, bool mirrored, Span<BonePose> bones, float progress)
    {
        float tilt = bones[(int)VectorBoneId.Root].RotRad;
        bones[(int)VectorBoneId.Root].RotRad = 0f;
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        Vector2 trunkMin = new(float.MaxValue);
        Vector2 trunkMax = new(float.MinValue);
        float ground = 0f;
        foreach (CompiledVectorShape shape in rig.Shapes)
        {
            // The rig's own contact shadow is on the root: its middle is the ground a lying body rests on.
            if (shape.Bone == VectorBoneId.Root && shape.Kind == VectorShapeKind.Ellipse)
            {
                ground = shape.P0.Y;
            }
            else if (IsSolid(shape.Bone) && shape.IsSeenFrom(view))
            {
                Vector2 pivot = rig.GetBonePivot(shape.Bone, view);
                PosedReach.Cover(in shape, pivot, in bones[(int)shape.Bone], tilt, ref min, ref max);
                if (shape.Bone is VectorBoneId.Body or VectorBoneId.Head)
                {
                    PosedReach.Cover(in shape, pivot, in bones[(int)shape.Bone], tilt, ref trunkMin, ref trunkMax);
                }
            }
        }

        if (min.Y > max.Y)
        {
            return;
        }

        // The trunk rests on the ground line and a limb under it may sink a little; by the end of the fall nothing is in the air.
        float rests = MathF.Max(trunkMax.Y, max.Y - Sink);
        float down = rests > ground ? ground - rests : (ground - rests) * progress;
        Vector2 shift = RigTilt.Rotate(new Vector2(-(min.X + max.X) * 0.5f * progress, down), -tilt);
        for (int b = (int)VectorBoneId.Cape; b < bones.Length; b++)
        {
            bones[b].Dx += shift.X;
            bones[b].Dy += shift.Y;
            bones[b].TiltRadians = mirrored ? -tilt : tilt;
        }
    }

    // The trunk, the head, the limbs and the tail hold a body up; auras, capes and floating bits do not.
    private static bool IsSolid(VectorBoneId bone) =>
        bone is VectorBoneId.Body or VectorBoneId.Head or VectorBoneId.Headgear or VectorBoneId.Tail
        || ProfileLimbs.Bones.Contains(bone);
}
