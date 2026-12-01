// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Audio.Mixing;

/// <summary>
/// Volume conversions between UI slider percentages, decibels and linear gain (ADR-057). Sliders are perceptual: the
/// percentage maps linearly onto a decibel range, so 50 % sounds roughly half as loud rather than barely quieter.
/// </summary>
public static class VolumeMath
{
    /// <summary>Attenuation at slider value 1 %; 0 % is silence.</summary>
    public const float MinDecibels = -48f;

    /// <summary>Converts decibels to linear gain (<c>0 dB = 1</c>).</summary>
    /// <param name="decibels">Level in dB.</param>
    /// <returns>Linear gain.</returns>
    public static float DecibelsToLinear(float decibels) => MathF.Pow(10f, decibels / 20f);

    /// <summary>Converts linear gain to decibels; non-positive gain returns <see cref="float.NegativeInfinity"/>.</summary>
    /// <param name="linear">Linear gain.</param>
    /// <returns>Level in dB.</returns>
    public static float LinearToDecibels(float linear) => linear <= 0f ? float.NegativeInfinity : 20f * MathF.Log10(linear);

    /// <summary>Maps a slider percentage (clamped to <c>0..100</c>) to linear gain: 0 is silent, 100 is unity.</summary>
    /// <param name="percent">Slider value.</param>
    /// <returns>Linear gain in <c>0..1</c>.</returns>
    public static float SliderToGain(int percent)
    {
        int p = Math.Clamp(percent, 0, 100);
        if (p == 0)
        {
            return 0f;
        }

        float decibels = MinDecibels * (1f - ((p - 1) / 99f));
        return DecibelsToLinear(decibels);
    }
}
