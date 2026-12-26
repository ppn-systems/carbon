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

    /// <summary>Gets the size a text is written in.</summary>
    public static CombatNumberSize SizeOf(CombatTextKind kind, ushort statusEffectId) =>
        kind == CombatTextKind.Xp || statusEffectId != 0 ? CombatNumberSize.Small
        : kind == CombatTextKind.Crit ? CombatNumberSize.Large
        : CombatNumberSize.Medium;

    /// <summary>Gets the size <paramref name="text"/> is written in.</summary>
    public static CombatNumberSize SizeOf(in FloatingCombatText text) => SizeOf(text.Kind, text.StatusEffectId);

    /// <summary>Gets the units one line of a column of numbers takes at a size.</summary>
    public static float LineOf(CombatNumberSize size) => size switch
    {
        CombatNumberSize.Small => 26f,
        CombatNumberSize.Large => 48f,
        CombatNumberSize.Medium or _ => 30f,
    };

    /// <summary>Gets the drawn scale: the pop, and 1 once settled, so that a number is drawn at the size it was baked.</summary>
    public static float Scale(float age, bool reduceMotion) => reduceMotion ? 1f : Pop(age);

    /// <summary>Gets the pop: 1.7 down to 0.95, then back to 1.</summary>
    public static float Pop(float age)
    {
        if (age < PopFallSeconds)
        {
            return float.Lerp(PopStart, PopUnder, age / PopFallSeconds);
        }

        return float.Lerp(PopUnder, 1f, UiMotion.EaseOutCubic((age - PopFallSeconds) / PopSettleSeconds));
    }

    /// <summary>Gets the offset in layout units from the start, drifting to <paramref name="side"/> (-1 or 1).</summary>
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

    /// <summary>Gets the radius of the star behind a critical hit in units; a still star has its full size at once.</summary>
    public static float StarRadius(float age, bool still) =>
        still ? StarEndRadius : float.Lerp(StarStartRadius, StarEndRadius, UiMotion.EaseOutCubic(age / StarGrowSeconds));

    /// <summary>Gets the opacity of the star: full while it grows, then gone by <see cref="StarSeconds"/>.</summary>
    public static float StarAlpha(float age) => Math.Clamp((StarSeconds - age) / (StarSeconds - StarGrowSeconds), 0f, 1f);
}
