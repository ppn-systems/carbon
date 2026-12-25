// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.VectorArt.Animation.Poses;

/// <summary>
/// Pure pose of a killed monster over its <see cref="MonsterDeathTimeline"/>: struck white and thrown back, falling into a
/// body shaped by the rig's <see cref="MonsterDeathStyle"/>, lying, then leaving in steps of alpha.
/// </summary>
public static class MonsterDeathPose
{
    /// <summary>World units the killing blow moves the body.</summary>
    public const float PushUnits = 3f;

    /// <summary>World units a body springs up after landing.</summary>
    public const float BounceUnits = 1.5f;

    /// <summary>Height multiplier of a collapsed body.</summary>
    public const float CollapseScaleY = 0.35f;

    /// <summary>Tilt of a toppled body (80 degrees, on its side).</summary>
    public const float ToppleRadians = 80f * MathF.PI / 180f;

    /// <summary>Steps of alpha a body leaves in.</summary>
    public const int FadeSteps = 4;

    private const float SplatSeconds = 0.07f;
    private const float DissolveSeconds = 0.5f;
    private const float TrembleBeatSeconds = 0.06f;
    private const float LightFadeSeconds = 0.5f;
    private const float StillFadeSeconds = 0.2f;

    /// <summary>Samples the death at <paramref name="t"/> seconds after it started.</summary>
    /// <param name="t">Seconds since the death started.</param>
    /// <param name="style">How the body ends up.</param>
    /// <param name="timeline">The moments of this death.</param>
    /// <param name="reduceMotion">Keeps the body where and as it was struck, and fades it at the end.</param>
    public static MonsterDeathFrame Sample(float t, MonsterDeathStyle style, in MonsterDeathTimeline timeline, bool reduceMotion)
    {
        float flash = t < timeline.FlashSeconds ? 1f : 0f;
        float light = LightAt(t, in timeline);
        if (reduceMotion)
        {
            float stillFrom = timeline.EndSeconds - StillFadeSeconds;
            return new MonsterDeathFrame(flash, Vector2.One, 0f, 0f, 0f, 0, Steps(t, stillFrom, timeline.EndSeconds), light);
        }

        float fall = KeyframeEasing.Apply(KeyframeEase.In, Progress(t, timeline.StaggerEndSeconds, timeline.LandSeconds));
        Vector2 scale = Vector2.One;
        float tilt = 0f;
        switch (style)
        {
            case MonsterDeathStyle.Splat:
                float flat = Progress(t, timeline.StaggerEndSeconds, timeline.StaggerEndSeconds + SplatSeconds);
                scale = new Vector2(1f + (0.6f * flat), 1f - (0.7f * flat));
                break;
            case MonsterDeathStyle.Topple:
                scale = new Vector2(1f, 1f - (0.05f * fall));
                tilt = ToppleRadians * fall;
                break;
            case MonsterDeathStyle.Dissolve:
                break;
            case MonsterDeathStyle.Collapse:
            default:
                scale = new Vector2(1f + (0.15f * fall), 1f - ((1f - CollapseScaleY) * fall));
                break;
        }

        float lift = 0f;
        if (style is MonsterDeathStyle.Collapse or MonsterDeathStyle.Topple && t >= timeline.LandSeconds && t < timeline.BounceEndSeconds)
        {
            lift = BounceUnits * MathF.Sin(MathF.PI * Progress(t, timeline.LandSeconds, timeline.BounceEndSeconds));
        }

        int tremble = 0;
        if (t >= timeline.FlashSeconds && t < timeline.StaggerEndSeconds)
        {
            tremble = ((int)(t / TrembleBeatSeconds) & 1) == 0 ? 1 : -1;
        }

        float leaveFrom = style == MonsterDeathStyle.Dissolve
            ? MathF.Max(timeline.FlashSeconds, timeline.EndSeconds - DissolveSeconds)
            : timeline.FadeSeconds;
        return new MonsterDeathFrame(flash, scale, tilt, PushUnits, lift, tremble, Steps(t, leaveFrom, timeline.EndSeconds), light);
    }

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

    private static float Progress(float t, float from, float to) =>
        to <= from ? (t >= to ? 1f : 0f) : Math.Clamp((t - from) / (to - from), 0f, 1f);

    // Opaque before `from`, then FadeSteps equal steps down, gone at `end`.
    private static float Steps(float t, float from, float end)
    {
        if (t >= end)
        {
            return 0f;
        }

        return t <= from ? 1f : 1f - (MathF.Floor(Progress(t, from, end) * FadeSteps) / FadeSteps);
    }

    // The light goes out with the landing; a boss's sinks away while it lies.
    private static float LightAt(float t, in MonsterDeathTimeline timeline)
    {
        if (t < timeline.LandSeconds)
        {
            return 1f;
        }

        return timeline.IsBoss ? 1f - Progress(t, timeline.LandSeconds, timeline.LandSeconds + LightFadeSeconds) : 0f;
    }
}
