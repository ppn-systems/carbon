// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>Evaluates <see cref="KeyframeEase"/> curves.</summary>
public static class KeyframeEasing
{
    /// <summary>Maps linear segment progress <paramref name="t"/> (0..1) through <paramref name="ease"/>.</summary>
    /// <param name="ease">Easing.</param>
    /// <param name="t">Linear progress.</param>
    /// <returns>Eased progress (0..1).</returns>
    public static float Apply(KeyframeEase ease, float t)
    {
        float k = Math.Clamp(t, 0f, 1f);
        return ease switch
        {
            KeyframeEase.Linear => k,
            KeyframeEase.In => k * k * k,
            KeyframeEase.Out => 1f - ((1f - k) * (1f - k) * (1f - k)),
            KeyframeEase.InOut or _ => k * k * (3f - (2f * k)),
        };
    }

    /// <summary>Parses a <c>.cvg.json</c> ease name (case-insensitive; unknown or missing is <see cref="KeyframeEase.InOut"/>).</summary>
    /// <param name="name">Ease name.</param>
    /// <returns>The ease.</returns>
    public static KeyframeEase Parse(string? name) => name?.ToUpperInvariant() switch
    {
        "LINEAR" => KeyframeEase.Linear,
        "IN" => KeyframeEase.In,
        "OUT" => KeyframeEase.Out,
        _ => KeyframeEase.InOut,
    };
}
