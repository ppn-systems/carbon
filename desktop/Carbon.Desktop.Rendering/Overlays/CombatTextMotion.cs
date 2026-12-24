// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// How a floating combat text moves, as a function of its age: it pops, then flies the path of its kind in screen pixels.
/// ReduceMotion leaves a plain rise.
/// </summary>
internal static class CombatTextMotion
{
    /// <summary>Seconds at the end of the life over which a text fades.</summary>
    public const float FadeSeconds = 0.25f;

    /// <summary>Seconds a critical hit stands still before it rises.</summary>
    public const float StillSeconds = 0.18f;

    /// <summary>Seconds the star behind a critical hit takes to grow.</summary>
    public const float StarGrowSeconds = 0.14f;

    /// <summary>Seconds after which the star is gone.</summary>
    public const float StarSeconds = 0.26f;

    // The numeric face is baked for body text; combat numbers are drawn this much larger so a plain hit reads in a fight.
    private const float BaseScale = 1.4f;
    private const float StarStartRadius = 18f;
    private const float StarEndRadius = 36f;
    private const float PopStart = 1.7f;
    private const float PopUnder = 0.95f;
    private const float PopFallSeconds = 0.09f;
    private const float PopSettleSeconds = 0.07f;
    private const float SideRate = 30f;
    private const float RiseRate = 70f;
    private const float Gravity = 160f;
    private const float FallStartRate = 10f;
    private const float CalmRiseRate = 40f;

    /// <summary>Gets the size of a kind once it has settled.</summary>
    public static float KindScale(CombatTextKind kind) => kind switch
    {
        CombatTextKind.Taken => 1.15f,
        CombatTextKind.Crit => 1.7f,
        CombatTextKind.Xp => 0.85f,
        CombatTextKind.Dealt or CombatTextKind.Heal or CombatTextKind.Label or _ => 1f,
    };

    /// <summary>Gets the drawn scale: the kind's size times the pop.</summary>
    /// <remarks>Includes the size every combat number is drawn at.</remarks>
    public static float Scale(CombatTextKind kind, float age, bool reduceMotion) =>
        BaseScale * KindScale(kind) * (reduceMotion ? 1f : Pop(age));

    /// <summary>Gets the pop: 1.7 down to 0.95, then back to 1.</summary>
    public static float Pop(float age)
    {
        if (age < PopFallSeconds)
        {
            return float.Lerp(PopStart, PopUnder, age / PopFallSeconds);
        }

        return float.Lerp(PopUnder, 1f, UiMotion.EaseOutCubic((age - PopFallSeconds) / PopSettleSeconds));
    }

    /// <summary>Gets the offset in screen pixels from the start, drifting to <paramref name="side"/> (-1 or 1).</summary>
    public static Vector2 Offset(CombatTextKind kind, float age, float side, bool reduceMotion)
    {
        if (reduceMotion)
        {
            return new Vector2(0f, -CalmRiseRate * age);
        }

        float fall = 0.5f * Gravity * age * age;
        return kind switch
        {
            CombatTextKind.Dealt => new Vector2(SideRate * side * age, fall - (RiseRate * age)),
            CombatTextKind.Taken => new Vector2(SideRate * side * age, fall + (FallStartRate * age)),
            CombatTextKind.Crit => new Vector2(0f, -RiseRate * MathF.Max(0f, age - StillSeconds)),
            CombatTextKind.Heal => new Vector2(0f, -RiseRate * age),
            CombatTextKind.Xp or CombatTextKind.Label or _ => new Vector2(0f, -CalmRiseRate * age),
        };
    }

    /// <summary>Gets the opacity: full until the last quarter second.</summary>
    public static float Alpha(float age) => Math.Clamp((CombatTextFeed.LifeSeconds - age) / FadeSeconds, 0f, 1f);

    /// <summary>Gets the radius of the star behind a critical hit in pixels; a still star has its full size at once.</summary>
    public static float StarRadius(float age, bool still) =>
        still ? StarEndRadius : float.Lerp(StarStartRadius, StarEndRadius, UiMotion.EaseOutCubic(age / StarGrowSeconds));

    /// <summary>Gets the opacity of the star: full while it grows, then gone by <see cref="StarSeconds"/>.</summary>
    public static float StarAlpha(float age) => Math.Clamp((StarSeconds - age) / (StarSeconds - StarGrowSeconds), 0f, 1f);
}
