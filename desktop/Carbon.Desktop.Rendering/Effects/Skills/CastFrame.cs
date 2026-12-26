// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>
/// One moment of a cast, as the painters read it. Effects move at <see cref="StepsPerSecond"/> steps a second over the time
/// the action lasts, and fade in three steps at its end. With reduced motion they hold one pose and only fade.
/// </summary>
/// <param name="Origin">The caster's position.</param>
/// <param name="Aim">Unit direction of the cast.</param>
/// <param name="Seconds">Time into the cast, snapped to a step.</param>
/// <param name="Duration">How long the action lasts.</param>
/// <param name="Opacity">Fade of the whole effect.</param>
/// <param name="ImpactDistance">How far along the aim a ground skill lands; 0 when the cast has no such point.</param>
internal readonly record struct CastFrame(Vector2 Origin, Vector2 Aim, float Seconds, float Duration, float Opacity, float ImpactDistance = 0f)
{
    /// <summary>Steps a second every effect moves at.</summary>
    public const float StepsPerSecond = 15f;

    private const float FadeFrom = 0.72f;
    private const float ReducedMotionPose = 0.45f;

    /// <summary>Gets the aim angle.</summary>
    public float Angle => MathF.Atan2(this.Aim.Y, this.Aim.X);

    /// <summary>Gets how far through the action the current step is, from 0 to 1.</summary>
    public float Progress => Math.Clamp(this.Seconds / this.Duration, 0f, 1f);

    /// <summary>Gets the number of the current step, from 0.</summary>
    public int Step => (int)MathF.Round(this.Seconds * StepsPerSecond);

    /// <summary>Gets the frame at <paramref name="progress"/> of an action of <paramref name="kind"/>.</summary>
    public static CastFrame At(Vector2 origin, Vector2 aim, ActionAnimationKind kind, float progress, bool reduceMotion, float impactDistance = 0f) =>
        Lasting(origin, aim, DurationOf(kind), progress, reduceMotion, impactDistance);

    /// <summary>Gets the frame at <paramref name="progress"/> of an effect that lasts <paramref name="duration"/> seconds.</summary>
    public static CastFrame Lasting(Vector2 origin, Vector2 aim, float duration, float progress, bool reduceMotion, float impactDistance = 0f)
    {
        float p = Math.Clamp(progress, 0f, 1f);
        float shown = reduceMotion ? ReducedMotionPose : p;
        float seconds = MathF.Floor((shown * duration * StepsPerSecond) + 1e-3f) / StepsPerSecond;
        float opacity = p < FadeFrom ? 1f : MathF.Ceiling((1f - p) / (1f - FadeFrom) * 3f) / 3f;
        Vector2 unit = aim.LengthSquared() > 1e-4f ? Vector2.Normalize(aim) : Vector2.UnitY;
        return new CastFrame(origin, unit, seconds, duration, opacity, impactDistance);
    }

    /// <summary>
    /// Gets the time on an effect's own timeline of <paramref name="length"/> seconds. An effect longer than its action
    /// plays faster, so that it ends with it.
    /// </summary>
    public float Timeline(float length) => this.Seconds * MathF.Max(1f, length / this.Duration);

    private static float DurationOf(ActionAnimationKind kind)
    {
        // A bow or staff shows its release, which starts at contact; every other effect lasts the action.
        HeroAttackTiming timing = HeroAttackTiming.For(HeroAttackTiming.StyleOf(kind, 0));
        return timing.Total > 0f ? timing.Total - timing.Anticipation : ActionDurations.Seconds(kind);
    }
}
