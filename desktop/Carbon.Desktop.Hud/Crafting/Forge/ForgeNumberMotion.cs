// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>How the new level comes into sight after the last blow. Reduce Motion shows it at once; a fade stays.</summary>
internal static class ForgeNumberMotion
{
    public const float SwellSeconds = 0.26f;
    public const float SinkSeconds = 0.3f;
    public const float FadeSeconds = 0.4f;
    public const float SinkUnits = 6f;

    private const float Swell = 0.5f;

    /// <summary>Gets the share of its size a gained level is written at.</summary>
    public static float Scale(float age, bool reduceMotion) =>
        reduceMotion || age >= SwellSeconds ? 1f : 1f + (Swell * (1f - UiMotion.EaseOutBack(MathF.Max(0f, age) / SwellSeconds)));

    /// <summary>Gets how far above its place a lost level is written.</summary>
    public static float Lift(float age, bool reduceMotion) =>
        reduceMotion || age >= SinkSeconds ? 0f : SinkUnits * (1f - UiMotion.EaseOutCubic(MathF.Max(0f, age) / SinkSeconds));

    /// <summary>Gets how much of a broken piece's notes have come.</summary>
    public static float Fade(float age) => Math.Clamp(age / FadeSeconds, 0f, 1f);
}
