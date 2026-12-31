// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Crafting.Gems;

/// <summary>How a gem comes into its socket: it falls, and the socket lights. Reduce Motion lets it be there at once.</summary>
internal static class GemMotion
{
    public const float FallSeconds = 0.16f;
    public const float FallUnits = 12f;
    public const float LightSeconds = 0.4f;

    private const float LightAlpha = 140f;
    private const float FlashShare = 0.35f;

    /// <summary>Gets how far above its socket the gem is drawn.</summary>
    public static float Lift(float age, bool reduceMotion) =>
        reduceMotion || age >= FallSeconds ? 0f : MathF.Round(FallUnits * (1f - UiMotion.EaseInCubic(MathF.Max(0f, age) / FallSeconds)));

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
