// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>
/// Pure timeline of a killed monster's death: a white flash, then a cubic ease-in change of shape, tilt and fade picked by
/// the rig's <see cref="MonsterDeathStyle"/>. The tilt is returned as a magnitude; the caller applies the sign from the
/// monster's facing.
/// </summary>
public static class MonsterDeathPose
{
    /// <summary>End of the initial white-flash hold, in seconds.</summary>
    public const float FlashHoldSeconds = 0.08f;

    /// <summary>Height multiplier at the end of the collapse.</summary>
    public const float EndScaleY = 0.15f;

    /// <summary>Tilt at the end of the collapse (25 degrees).</summary>
    public const float EndTiltRadians = 25f * MathF.PI / 180f;

    /// <summary>Samples the <see cref="MonsterDeathStyle.Collapse"/> pose at <paramref name="t"/> seconds since death.</summary>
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

    /// <summary>Samples <paramref name="style"/> at <paramref name="t"/> seconds since death.</summary>
    /// <param name="t">Seconds since death.</param>
    /// <param name="style">Death style.</param>
    /// <returns>
    /// <c>HitFlash</c> white tint, <c>Scale</c> width/height multipliers, <c>TiltRadians</c> tilt magnitude, <c>Rise</c>
    /// upward drift as a share of the rig height, and <c>Opacity</c> (0 means the entry should be dropped).
    /// </returns>
    public static (float HitFlash, Vector2 Scale, float TiltRadians, float Rise, float Opacity) Sample(float t, MonsterDeathStyle style)
    {
        (float flash, float scaleY, float tilt, float opacity) = Sample(t);
        if (style == MonsterDeathStyle.Collapse)
        {
            return (flash, new Vector2(1f, scaleY), tilt, 0f, opacity);
        }

        float eased = t < FlashHoldSeconds ? 0f : 1f - opacity;
        return style switch
        {
            MonsterDeathStyle.Splat => (flash, new Vector2(1f + (0.6f * eased), 1f - (0.9f * eased)), 0f, 0f, opacity),
            MonsterDeathStyle.Dissolve => (flash, new Vector2(1f - (0.45f * eased), 1f + (0.15f * eased)), 0f, 0.5f * eased, opacity),
            MonsterDeathStyle.Topple or MonsterDeathStyle.Collapse or _ => (flash, new Vector2(1f, 1f - (0.1f * eased)), ToppleRadians * eased, 0f, opacity),
        };
    }

    /// <summary>Tilt at the end of a <see cref="MonsterDeathStyle.Topple"/> (80 degrees, on its side).</summary>
    public const float ToppleRadians = 80f * MathF.PI / 180f;

    /// <summary>Parses a <c>deathStyle</c> value (case-insensitive; missing is <see cref="MonsterDeathStyle.Collapse"/>).</summary>
    /// <param name="name">Style name.</param>
    /// <param name="style">The style.</param>
    /// <returns><see langword="false"/> for an unknown name.</returns>
    public static bool TryParseStyle(string? name, out MonsterDeathStyle style)
    {
        style = MonsterDeathStyle.Collapse;
        if (string.IsNullOrEmpty(name))
        {
            return true;
        }

        return Enum.TryParse(name, ignoreCase: true, out style) && Enum.IsDefined(style);
    }
}
