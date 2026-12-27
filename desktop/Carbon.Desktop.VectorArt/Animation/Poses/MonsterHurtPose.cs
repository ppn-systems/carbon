// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.VectorArt.Animation.Poses;

/// <summary>
/// The course of a hit (ADR-179 D8): a shove and a squash that spring back (monsters), and the weight of the build's hurt
/// gesture (every rig). Pure and allocation-free; the caller decides the side and the amplitude.
/// </summary>
internal static class MonsterHurtPose
{
    /// <summary>Total recoil duration in seconds.</summary>
    public const float Duration = 0.28f;

    /// <summary>Time of peak displacement in seconds after the hit.</summary>
    public const float PeakTime = 0.04f;

    /// <summary>Seconds after the hit until which the body stays given way.</summary>
    public const float HeldUntil = 0.11f;

    /// <summary>Peak knock-back distance in world units at amplitude 1.</summary>
    public const float PeakOffset = 4f;

    /// <summary>Peak squash/stretch fraction at amplitude 1 (X grows, Y shrinks).</summary>
    public const float PeakSquash = 0.12f;

    /// <summary>Gets the hurt layer amplitude while a monster's attack phase runs (the strike keeps its timing).</summary>
    public const float MidSwingAmplitude = 0.3f;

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
    /// <see cref="PeakTime"/>, holds there until <see cref="HeldUntil"/>, then eases back to 0 at <see cref="Duration"/>,
    /// so that most of the way back is seen after the white of the hit.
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

        float back = Math.Clamp((hitAge - HeldUntil) / (Duration - HeldUntil), 0f, 1f);
        return 1f - (back * back * (3f - (2f * back)));
    }
}
