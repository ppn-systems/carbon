// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>
/// What the weather has left on the land of one world: how wet the ground and the sand are, how full the puddles and how
/// deep the fresh snow, each from 0 to 1. Rain fills them in proportion to how hard it falls, and a clear sky takes them
/// away, half as fast at night. It is stepped with real seconds, and one long step gives what many short ones give.
/// </summary>
/// <param name="Wet">How wet the ground and what lies on it is.</param>
/// <param name="Sand">How wet the sand is; it dries twice as fast.</param>
/// <param name="Puddles">How full the puddles are.</param>
/// <param name="Snow">How much fresh snow lies.</param>
/// <param name="SinceRain">Seconds since it last rained, infinite where it never has.</param>
/// <param name="SunOnWet">Seconds the sun has stood on the wet ground since the rain.</param>
internal readonly record struct GroundWeather(
    float Wet, float Sand, float Puddles, float Snow, float SinceRain, float SunOnWet)
{
    /// <summary>The intensity of ordinary rain, which the times below are for.</summary>
    public const float OrdinaryRain = 0.7f;

    private const float WetSeconds = 40f;
    private const float PuddleSeconds = 150f;
    private const float SnowSeconds = 240f;
    private const float WetDrySeconds = 120f;
    private const float SandDrySeconds = 60f;
    private const float PuddleDrySeconds = 240f;
    private const float SnowSettleSeconds = 300f;
    private const float NightPace = 0.5f;

    // The sun stands high enough to lift steam off the ground.
    private const float SunFrom = 7f;
    private const float SunUntil = 17f;

    // Past the sun's last hour, what it had begun on wet ground is over for good: no steam rises through the night.
    private static float SunAfter(float sunOnWet, float wetFor, float hour)
    {
        if (hour is >= SunFrom and < SunUntil)
        {
            return sunOnWet + wetFor;
        }

        return sunOnWet > 0f ? float.PositiveInfinity : 0f;
    }

    /// <summary>Gets the land of a long rain: wet through, every puddle full and the snow deep.</summary>
    public static GroundWeather Soaked => new(1f, 1f, 1f, 1f, 0f, 0f);

    /// <summary>Gets the land of a dry week.</summary>
    public static GroundWeather Dry => new(0f, 0f, 0f, 0f, float.PositiveInfinity, 0f);

    /// <summary>
    /// Gets the land <paramref name="seconds"/> later, under rain of <paramref name="rain"/> at the hour
    /// <paramref name="hour"/>. At night the ground gives its water up half as fast.
    /// </summary>
    public GroundWeather After(float seconds, float rain, float hour, bool night)
    {
        if (seconds <= 0f)
        {
            return this;
        }

        if (rain > 0f)
        {
            float fill = seconds * rain / OrdinaryRain;
            return new GroundWeather(
                MathF.Min(1f, this.Wet + (fill / WetSeconds)),
                MathF.Min(1f, this.Sand + (fill / WetSeconds)),
                MathF.Min(1f, this.Puddles + (fill / PuddleSeconds)),
                MathF.Min(1f, this.Snow + (fill / SnowSeconds)),
                0f,
                0f);
        }

        float dried = seconds * (night ? NightPace : 1f);
        // Only while the ground is still wet does the sun lift anything off it.
        float wetFor = MathF.Min(seconds, this.Wet * WetDrySeconds * (seconds / dried));
        return new GroundWeather(
            MathF.Max(0f, this.Wet - (dried / WetDrySeconds)),
            MathF.Max(0f, this.Sand - (dried / SandDrySeconds)),
            MathF.Max(0f, this.Puddles - (dried / PuddleDrySeconds)),
            MathF.Max(0f, this.Snow - (dried / SnowSettleSeconds)),
            this.SinceRain + seconds,
            SunAfter(this.SunOnWet, wetFor, hour));
    }
}
