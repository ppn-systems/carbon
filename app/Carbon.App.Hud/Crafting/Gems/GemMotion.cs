// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Ui.Skin;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>
/// How a gem comes into its socket: it falls, and the socket lights. Combined gems run together before their light
/// (ADR-226). Reduce Motion lets the gem be there at once.
/// </summary>
internal static class GemMotion
{
    public const float FallSeconds = 0.16f;
    public const float FallUnits = 12f;
    public const float LightSeconds = 0.4f;

    /// <summary>How long three gems take to run into one: long enough to be watched.</summary>
    public const float RunSeconds = 0.5f;

    private const float LightAlpha = 140f;
    private const float FlashShare = 0.35f;

    /// <summary>Gets how far above its socket the gem is drawn.</summary>
    public static float Lift(float age, bool reduceMotion) =>
        reduceMotion || age >= FallSeconds ? 0f : MathF.Round(FallUnits * (1f - UiMotion.EaseInCubic(MathF.Max(0f, age) / FallSeconds)));

    /// <summary>Gets how far, from 0 to 1, combined gems have run into one.</summary>
    public static float Run(float age) => UiMotion.EaseInCubic(Math.Clamp(age / RunSeconds, 0f, 1f));

    /// <summary>Gets the alpha of the light on the socket, from when the gem lands.</summary>
    public static byte Light(float age, bool reduceMotion, bool reduceFlashes)
    {
        float since = age - (reduceMotion ? 0f : FallSeconds);
        if (since < 0f || since >= LightSeconds)
        {
            return 0;
        }

        return (byte)MathF.Round(LightAlpha * (reduceFlashes ? FlashShare : 1f) * (1f - UiMotion.EaseInCubic(since / LightSeconds)));
    }
}
