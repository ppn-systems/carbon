// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.ItemCells;

/// <summary>
/// One moment of a window: what a result the server told looks like while it is being seen. From its start, its length,
/// the time and the settings it says how large, how lit and how opaque what it marks is, and draws nothing. Reduce Motion
/// leaves only the fade, Reduce Flashes 35 % of the light, Low quality no light.
/// </summary>
/// <param name="Scale">The share of its size the marked thing is drawn at; it swells past 1 and settles.</param>
/// <param name="Light">How far above its rest the light is, from 1 down to 0.</param>
/// <param name="Opacity">How much of what the moment adds is seen, in and out.</param>
/// <param name="Progress">How far the moment is, from 0 to 1.</param>
/// <param name="Running">Whether the moment is on.</param>
internal readonly record struct StageMoment(float Scale, float Light, float Opacity, float Progress, bool Running)
{
    /// <summary>How long a swell takes to settle.</summary>
    public const float SettleSeconds = 0.22f;

    private const float FadeInSeconds = 0.12f;
    private const float FadeOutSeconds = 0.2f;

    /// <summary>Gets what there is outside a moment: the thing at its own size, nothing added.</summary>
    public static StageMoment None { get; } = new(1f, 0f, 0f, 0f, false);

    /// <summary>The moment as it is at <paramref name="time"/>.</summary>
    /// <param name="start">When it started, in the seconds of <paramref name="time"/>.</param>
    /// <param name="length">How long it lasts.</param>
    /// <param name="time">Now.</param>
    /// <param name="style">The player's settings.</param>
    /// <param name="from">The size the thing swells from.</param>
    public static StageMoment At(float start, float length, float time, in ThingStageStyle style, float from = 1.12f)
    {
        float age = time - start;
        if (!(age >= 0f && age < length))
        {
            return None;
        }

        float scale = style.ReduceMotion || age >= SettleSeconds
            ? 1f
            : 1f + ((from - 1f) * (1f - UiMotion.EaseOutBack(age / SettleSeconds)));
        float light = style.Light == GraphicsQuality.Low ? 0f : ThingStageMotion.Flare(age, style.ReduceFlashes);
        float opacity = Math.Clamp(MathF.Min(age / FadeInSeconds, (length - age) / FadeOutSeconds), 0f, 1f);
        return new StageMoment(scale, light, opacity, age / length, true);
    }
}
