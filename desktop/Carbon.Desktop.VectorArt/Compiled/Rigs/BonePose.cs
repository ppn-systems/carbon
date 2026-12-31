// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.VectorArt.Compiled.Rigs;

/// <summary>Evaluated per-bone runtime transform.</summary>
public struct BonePose
{
    /// <summary>Local X offset.</summary>
    public float Dx { get; set; }

    /// <summary>Local Y offset.</summary>
    public float Dy { get; set; }

    /// <summary>Local rotation in radians.</summary>
    public float RotRad { get; set; }

    /// <summary>Whole-rig tilt about the foot point in radians (0 for none); set per draw by the rig renderer.</summary>
    public float TiltRadians { get; set; }

    /// <summary>Local X scale factor.</summary>
    public float ScaleX { get; set; }

    /// <summary>Local Y scale factor.</summary>
    public float ScaleY { get; set; }

    /// <summary>Returns an identity zero-offset pose.</summary>
    public static BonePose Identity => new() { ScaleX = 1f, ScaleY = 1f };

    /// <summary>
    /// Cross-fades <paramref name="from"/> into <paramref name="bones"/> in place: weight 1 gives <paramref name="from"/>,
    /// weight 0 leaves <paramref name="bones"/> unchanged.
    /// </summary>
    /// <param name="bones">Current pose, overwritten with the blend.</param>
    /// <param name="from">Previous pose.</param>
    /// <param name="fromWeight">Weight of the previous pose <c>[0..1]</c>.</param>
    public static void BlendFrom(Span<BonePose> bones, ReadOnlySpan<BonePose> from, float fromWeight)
    {
        float w = Math.Clamp(fromWeight, 0f, 1f);
        int count = Math.Min(bones.Length, from.Length);
        for (int i = 0; i < count; i++)
        {
            float tilt = bones[i].TiltRadians;
            bones[i] = Lerp(bones[i], from[i], w);
            bones[i].TiltRadians = tilt;
        }
    }

    /// <summary>
    /// Adds <paramref name="additive"/> (a delta pose: offsets and rotation add, scales multiply around 1) to
    /// <paramref name="bones"/> at <paramref name="weight"/>; weight 0 leaves the pose unchanged.
    /// </summary>
    /// <param name="bones">Pose, changed in place.</param>
    /// <param name="additive">Delta pose.</param>
    /// <param name="weight">Layer weight.</param>
    public static void ApplyAdditive(Span<BonePose> bones, ReadOnlySpan<BonePose> additive, float weight)
    {
        if (weight == 0f)
        {
            return;
        }

        int count = Math.Min(bones.Length, additive.Length);
        for (int i = 0; i < count; i++)
        {
            ref BonePose b = ref bones[i];
            BonePose a = additive[i];
            b.Dx += a.Dx * weight;
            b.Dy += a.Dy * weight;
            b.RotRad += a.RotRad * weight;
            b.ScaleX *= 1f + ((a.ScaleX - 1f) * weight);
            b.ScaleY *= 1f + ((a.ScaleY - 1f) * weight);
        }
    }

    /// <summary>Mixes two poses: 0 gives <paramref name="a"/>, 1 gives <paramref name="b"/>; the tilt of neither is kept.</summary>
    public static BonePose Lerp(in BonePose a, in BonePose b, float t) => new()
    {
        Dx = a.Dx + ((b.Dx - a.Dx) * t),
        Dy = a.Dy + ((b.Dy - a.Dy) * t),
        RotRad = a.RotRad + ((b.RotRad - a.RotRad) * t),
        ScaleX = a.ScaleX + ((b.ScaleX - a.ScaleX) * t),
        ScaleY = a.ScaleY + ((b.ScaleY - a.ScaleY) * t),
    };
}
