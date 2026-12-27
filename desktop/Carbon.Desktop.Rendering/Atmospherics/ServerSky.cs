// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Environment;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>What the session says about the sky this frame; a missing value keeps what was said before.</summary>
/// <param name="Hour">The server's hour; <see langword="null"/> offline, where the local day runs.</param>
/// <param name="Weather">The weather.</param>
/// <param name="RainIntensity">How hard it rains.</param>
/// <param name="Moon">The lunar phase; without it the night event is not taken either.</param>
/// <param name="NightEvent">The special night event.</param>
/// <param name="NightEventPhase">Its lifecycle phase.</param>
/// <param name="Night">Whether it is night there.</param>
/// <param name="Seconds">The server's time in seconds, which the wind follows; <see langword="null"/> offline.</param>
internal readonly record struct ServerSky(
    float? Hour = null,
    WeatherKind? Weather = null,
    float? RainIntensity = null,
    MoonPhase? Moon = null,
    NightEventKind NightEvent = NightEventKind.None,
    NightEventPhase NightEventPhase = NightEventPhase.None,
    bool? Night = null,
    double? Seconds = null);
