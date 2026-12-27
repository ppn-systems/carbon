// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Environment;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// What the server said last about weather, moon and night event (ADR-065, ADR-068): a lost connection does not change
/// the sky over the player's head.
/// </summary>
/// <param name="forcedRain">Force rain on (true) or off (false), or follow the server's weather (null).</param>
internal sealed class SkyReport(bool? forcedRain)
{
    private const float ForcedRainIntensity = 0.7f;

    private float _rainIntensity;

    /// <summary>Gets the weather.</summary>
    public WeatherKind Weather { get; private set; } = WeatherKind.Clear;

    /// <summary>Gets the lunar phase.</summary>
    public MoonPhase Moon { get; private set; } = MoonPhase.FullMoon;

    /// <summary>Gets the active or warning special nocturnal world event.</summary>
    public NightEventKind NightEvent { get; private set; }

    /// <summary>Gets the lifecycle phase of <see cref="NightEvent"/>.</summary>
    public NightEventPhase NightEventPhase { get; private set; }

    /// <summary>Gets how hard it rains, 0..1.</summary>
    public float Rain => forcedRain is bool forced
        ? (forced ? ForcedRainIntensity : 0f)
        : Math.Clamp(_rainIntensity, 0f, 1f);

    /// <summary>Takes what the session says.</summary>
    public void Hear(in ServerSky said)
    {
        this.Weather = said.Weather ?? this.Weather;
        _rainIntensity = said.RainIntensity ?? _rainIntensity;
        if (said.Moon is MoonPhase moon)
        {
            this.Moon = moon;
            this.NightEvent = said.NightEvent;
            this.NightEventPhase = said.NightEventPhase;
        }
    }
}
