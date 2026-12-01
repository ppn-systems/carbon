// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>
/// Procedural hurt recoil for monsters: a short knock-back along the facing axis plus a squash that springs back.
/// Pure and allocation-free; the caller decides the direction and the amplitude.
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

    /// <summary>
    /// Samples the recoil for <paramref name="hitAge"/> seconds after a hit.
    /// Returns a zero offset and identity stretch outside <c>[0, Duration)</c>.
    /// </summary>
    /// <param name="hitAge">Seconds since the hit.</param>
    /// <param name="amplitude">1 for a normal monster, 0.4 for bosses.</param>
    /// <returns>Knock-back distance along the push axis, and a width/height stretch multiplier.</returns>
    public static (float Offset, Vector2 Stretch) Sample(float hitAge, float amplitude)
    {
        if (hitAge < 0f || hitAge >= Duration)
        {
            return (0f, Vector2.One);
        }

        // Weight rises linearly to 1 at the peak, then eases out (ease-out-cubic) back to 0.
        float weight;
        if (hitAge <= PeakTime)
        {
            weight = hitAge / PeakTime;
        }
        else
        {
            float x = (hitAge - PeakTime) / (Duration - PeakTime);
            float inverse = 1f - x;
            weight = inverse * inverse * inverse;
        }

        float offset = PeakOffset * amplitude * weight;
        float squash = PeakSquash * amplitude * weight;
        return (offset, new Vector2(1f + squash, 1f - squash));
    }
}
