// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>
/// Pure timeline of a killed monster's death collapse: a white flash, then a cubic ease-in squash, tilt and fade.
/// The tilt is returned as a magnitude; the caller applies the sign from the monster's facing.
/// </summary>
public static class MonsterDeathPose
{
    /// <summary>End of the initial white-flash hold, in seconds.</summary>
    public const float FlashHoldSeconds = 0.08f;

    /// <summary>Height multiplier at the end of the collapse.</summary>
    public const float EndScaleY = 0.15f;

    /// <summary>Tilt at the end of the collapse (25 degrees).</summary>
    public const float EndTiltRadians = 25f * MathF.PI / 180f;

    /// <summary>Samples the pose at <paramref name="t"/> seconds since death.</summary>
    /// <returns>
    /// <c>HitFlash</c> white tint strength, <c>ScaleY</c> height multiplier, <c>TiltRadians</c> tilt magnitude,
    /// and <c>Opacity</c> alpha multiplier. Opacity 0 means the entry should be dropped.
    /// </returns>
    public static (float HitFlash, float ScaleY, float TiltRadians, float Opacity) Sample(float t)
    {
        if (t < FlashHoldSeconds)
        {
            return (1f, 1f, 0f, 1f);
        }

        if (t >= DyingMonsterView.DeathDurationSeconds)
        {
            return (0f, EndScaleY, EndTiltRadians, 0f);
        }

        float progress = (t - FlashHoldSeconds) / (DyingMonsterView.DeathDurationSeconds - FlashHoldSeconds);
        float eased = progress * progress * progress;
        return (0f, 1f + ((EndScaleY - 1f) * eased), EndTiltRadians * eased, 1f - eased);
    }
}
