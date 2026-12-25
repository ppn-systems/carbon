// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>The one beat of low health: the edge of the screen and the hero's health bar rise and fall by it together.</summary>
internal static class LowHealthBeat
{
    /// <summary>Seconds from one beat to the next.</summary>
    internal const float PeriodSeconds = 1.1f;

    /// <summary>The alpha between two beats.</summary>
    internal const float RestAlpha = 90f;

    /// <summary>The alpha at the top of a beat.</summary>
    internal const float PeakAlpha = 170f;

    /// <summary>The alpha held still for players who turned flashes or motion down.</summary>
    internal const float SteadyAlpha = 130f;

    /// <summary>Gets the alpha at <paramref name="time"/>; a <paramref name="steady"/> one never moves.</summary>
    internal static float Alpha(float time, bool steady)
    {
        if (steady)
        {
            return SteadyAlpha;
        }

        float wave = 0.5f - (0.5f * MathF.Cos(MathF.Tau * time / PeriodSeconds));
        return RestAlpha + ((PeakAlpha - RestAlpha) * wave);
    }

    /// <summary>Gets how far <paramref name="alpha"/> is up the beat, 0 to 1.</summary>
    internal static float Rise(float alpha) => Math.Clamp((alpha - RestAlpha) / (PeakAlpha - RestAlpha), 0f, 1f);
}
