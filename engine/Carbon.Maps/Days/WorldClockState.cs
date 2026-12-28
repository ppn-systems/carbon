// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Environment;

namespace Carbon.Maps.Days;

/// <summary>Where the day and the sky of one world stand: what is kept when the world is left (ADR-200).</summary>
/// <param name="TimeMilliseconds">
/// The real time the world's clock has run since day 1 at the start hour, which gives the hour and the day. Negative when
/// an operator set the first day back.
/// </param>
/// <param name="IsTimeFrozen">Whether the hour stands still.</param>
/// <param name="FrozenHour">The hour it stands at while frozen.</param>
/// <param name="BloodMoon">What is remembered of the blood moons.</param>
/// <param name="Weather">The weather of this moment.</param>
/// <param name="WeatherSecondsLeft">The real time that weather still had, or 0 where no timetable runs.</param>
public readonly record struct WorldClockState(
    long TimeMilliseconds,
    bool IsTimeFrozen,
    float FrozenHour,
    BloodMoonMemory BloodMoon,
    WeatherKind Weather,
    int WeatherSecondsLeft);
