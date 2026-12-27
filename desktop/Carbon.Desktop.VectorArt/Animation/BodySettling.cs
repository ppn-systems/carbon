// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Characters;

namespace Carbon.Desktop.VectorArt.Animation;

/// <summary>
/// Lays a falling body down (ADR-179 D9): tips it by the turn its gesture puts on <c>root</c>, then moves it so that what
/// is lowest rests on the ground, centred over its place. So one gesture serves every rig of a build, whatever its legs
/// are, and no head ends under the ground. Allocates nothing.
/// </summary>
internal static class BodySettling
{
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
        foreach (CompiledVectorShape shape in rig.Shapes)
        {
            if (shape.Bone != VectorBoneId.Root && shape.IsSeenFrom(view))
            {
                Span<BonePose> posed = bones.Slice((int)shape.Bone, 1);
                Cover(rig, in shape, in posed[0], tilt, ref min, ref max);
            }
        }

        if (min.Y > max.Y)
        {
            return;
        }

        // Nothing goes under the ground, and by the end of the fall nothing is left in the air.
        float down = max.Y > 0f ? -max.Y : -max.Y * progress;
        Vector2 shift = RigTilt.Rotate(new Vector2(-(min.X + max.X) * 0.5f * progress, down), -tilt);
        for (int b = (int)VectorBoneId.Cape; b < bones.Length; b++)
        {
            bones[b].Dx += shift.X;
            bones[b].Dy += shift.Y;
            bones[b].TiltRadians = mirrored ? -tilt : tilt;
        }
    }

    private static void Cover(
        CompiledVectorRig rig, in CompiledVectorShape shape, in BonePose bone, float tilt, ref Vector2 min, ref Vector2 max)
    {
        Vector2 low = new(float.MaxValue);
        Vector2 high = new(float.MinValue);
        shape.Grow(ref low, ref high);
        if (low.X > high.X)
        {
            return;
        }

        Vector2 pivot = rig.GetBonePivot(shape.Bone);
        (float sin, float cos) = MathF.SinCos(bone.RotRad);
        for (int corner = 0; corner < 4; corner++)
        {
            float x = (((corner & 1) == 0 ? low.X : high.X) - pivot.X) * bone.ScaleX;
            float y = (((corner & 2) == 0 ? low.Y : high.Y) - pivot.Y) * bone.ScaleY;
            Vector2 placed = new(pivot.X + (x * cos) - (y * sin) + bone.Dx, pivot.Y + (x * sin) + (y * cos) + bone.Dy);
            Vector2 turned = RigTilt.Rotate(placed, tilt);
            min = Vector2.Min(min, turned);
            max = Vector2.Max(max, turned);
        }
    }
}
