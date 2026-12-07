// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>
/// Procedural hurt recoil: a short knock-back along the facing axis plus a squash that springs back (monsters), and the
/// bone-level hurt pose added over the clip by the additive hurt layer (every rig, ADR-063). Pure and allocation-free;
/// the caller decides the direction and the amplitude.
/// </summary>
internal static class MonsterHurtPose
{
    /// <summary>Total recoil duration in seconds.</summary>
    public const float Duration = 0.18f;

    /// <summary>Time of peak displacement in seconds after the hit.</summary>
    public const float PeakTime = 0.04f;

    /// <summary>Peak knock-back distance in world units at amplitude 1.</summary>
    public const float PeakOffset = 4f;

    /// <summary>Peak squash/stretch fraction at amplitude 1 (X grows, Y shrinks).</summary>
    public const float PeakSquash = 0.12f;

    /// <summary>Gets the hurt layer amplitude while a monster's attack phase runs (the strike keeps its timing).</summary>
    public const float MidAttackAmplitude = 0.3f;

    /// <summary>Optional rig clip whose first key is the peak hurt pose, used instead of <see cref="WriteProceduralPose"/>.</summary>
    public const string ClipName = "hurt";

    /// <summary>Gets the hit flash window, in seconds, that the session counts down after a hit.</summary>
    public const float HitWindowSeconds = 0.16f;

    /// <summary>
    /// Samples the recoil for <paramref name="hitAge"/> seconds after a hit.
    /// Returns a zero offset and identity stretch outside <c>[0, Duration)</c>.
    /// </summary>
    /// <param name="hitAge">Seconds since the hit.</param>
    /// <param name="amplitude">1 for a normal monster, 0.4 for bosses.</param>
    /// <returns>Knock-back distance along the push axis, and a width/height stretch multiplier.</returns>
    public static (float Offset, Vector2 Stretch) Sample(float hitAge, float amplitude)
    {
        float weight = Weight(hitAge);
        if (weight <= 0f)
        {
            return (0f, Vector2.One);
        }

        float offset = PeakOffset * amplitude * weight;
        float squash = PeakSquash * amplitude * weight;
        return (offset, new Vector2(1f + squash, 1f - squash));
    }

    /// <summary>
    /// Gets the recoil weight <paramref name="hitAge"/> seconds after a hit: it rises linearly to 1 at
    /// <see cref="PeakTime"/>, then eases out (ease-out-cubic) back to 0 at <see cref="Duration"/>.
    /// </summary>
    /// <param name="hitAge">Seconds since the hit.</param>
    /// <returns>Weight <c>[0..1]</c>; 0 outside <c>[0, Duration)</c>.</returns>
    public static float Weight(float hitAge)
    {
        if (hitAge < 0f || hitAge >= Duration)
        {
            return 0f;
        }

        if (hitAge <= PeakTime)
        {
            return hitAge / PeakTime;
        }

        float inverse = 1f - ((hitAge - PeakTime) / (Duration - PeakTime));
        return inverse * inverse * inverse;
    }

    /// <summary>
    /// Writes the peak procedural hurt pose as an additive delta (rig space, the side view facing east): the head and
    /// torso snap back away from the attacker in front and the arms fly up. Scale stays 1.
    /// </summary>
    /// <param name="additive">Delta per bone, indexed by <see cref="VectorBoneId"/>.</param>
    public static void WriteProceduralPose(Span<BonePose> additive)
    {
        for (int i = 0; i < additive.Length; i++)
        {
            additive[i] = BonePose.Identity;
        }

        Set(additive, VectorBoneId.Body, -1.0f, 0f, 0.22f);
        Set(additive, VectorBoneId.Head, -1.8f, -0.3f, 0.32f);
        Set(additive, VectorBoneId.Headgear, -1.8f, -0.3f, 0.32f);
        Set(additive, VectorBoneId.ArmFront, -1.0f, 0f, 0.45f);
        Set(additive, VectorBoneId.ArmBack, -1.0f, 0f, 0.35f);
        Set(additive, VectorBoneId.Cape, -0.6f, 0f, -0.2f);
        Set(additive, VectorBoneId.Tail, 0f, 0f, 0.3f);
    }

    private static void Set(Span<BonePose> pose, VectorBoneId bone, float dx, float dy, float rotRad)
    {
        int i = (int)bone;
        if ((uint)i < (uint)pose.Length)
        {
            pose[i] = new BonePose { Dx = dx, Dy = dy, RotRad = rotRad, ScaleX = 1f, ScaleY = 1f };
        }
    }
}
