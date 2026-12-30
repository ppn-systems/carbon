// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Environment;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>The server's sky as the client last heard it. Offline, a night event is <c>None</c> and every other value <see langword="null"/>.</summary>
public interface ISkyView
{
    /// <summary>Gets the server's time in seconds.</summary>
    double? ServerSeconds { get; }

    /// <summary>Gets the in-game time-of-day hour (<c>0..24</c>).</summary>
    float? TimeHour { get; }

    /// <summary>Gets whether it is in the night window (monsters empowered).</summary>
    bool? IsNight { get; }

    /// <summary>Gets the weather preset (ADR-065).</summary>
    WeatherKind? Weather { get; }

    /// <summary>Gets the normalized rain intensity (<c>0..1</c>, ADR-065).</summary>
    float? RainIntensity { get; }

    /// <summary>Gets the 1-based calendar day number (ADR-068).</summary>
    int? DayNumber { get; }

    /// <summary>Gets the lunar phase (ADR-068).</summary>
    MoonPhase? MoonPhase { get; }

    /// <summary>Gets the active or warning special nocturnal world event (ADR-068).</summary>
    NightEventKind NightEvent { get; }

    /// <summary>Gets the lifecycle stage of <see cref="NightEvent"/> (ADR-068).</summary>
    NightEventPhase NightEventPhase { get; }
}
