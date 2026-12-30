// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Maps.Environment.S2C;

namespace Carbon.Abstractions.World.Snapshots.Environment;

/// <summary>
/// Immutable snapshot of a world's authoritative time-of-day offset, freeze state, atmospheric weather, and lunar event state (ADR-065, ADR-068).
/// </summary>
public readonly record struct WorldEnvironmentSnapshot(
    long TimeOffsetTicks,
    bool IsTimeFrozen,
    float FrozenHour,
    WeatherKind Weather,
    float RainIntensity,
    ulong ServerTick,
    NightEventKind ActiveNightEvent = NightEventKind.None,
    NightEventPhase NightEventPhase = NightEventPhase.None,
    byte MoonPhaseOverride = WorldEnvironmentChangedEvent.AutoMoonPhase,
    bool ScheduleRains = false,
    bool IsBloodMoon = false);
